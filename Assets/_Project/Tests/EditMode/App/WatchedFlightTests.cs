using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.App;
using Spatium.Company.Commands;
using Spatium.Company.Flight;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Core.Bodies;
using Spatium.Core.Headless;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Propulsion;
using Spatium.Core.Proving;
using Spatium.Core.Sheets;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Proving;
using Spatium.Gameplay.Company.Session;
using Spatium.Gameplay.Company.Watch;
using Spatium.Services.Diagnostics;
using Spatium.Tests.EditMode.Guards;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace Spatium.Tests.EditMode.App
{
    /// <summary>
    /// A company flight watched (S8 T6): the determinism and honesty checks, on the company scene's real scope (its entry points held
    /// back) with the starting rocket proven by flying. The "watched" flight is the scene's own machinery — <see cref="WatchDirector"/>
    /// over <see cref="WatchSimulation"/> — driven frame by frame through a world of its own at the playback rates a spectator sees
    /// (so warp is under test too); the "headless resolution" is the plan's flight of record.
    /// <list type="bullet">
    /// <item>The watched flight ends as its record does — the same verdict, and when both reach orbit the same orbit within
    /// <see cref="WatchSettings.OrbitApsisTolerance"/> (5 km on each apsis) and <see cref="WatchSettings.OrbitInclinationTolerance"/>
    /// (0.002 rad) — for a nominal draw and for a draw that falls short; and the record is the company's resolution: delivered with
    /// the Δv to spare it books within <see cref="WatchSettings.ReserveTolerance"/>, or short.</item>
    /// <item>"Skip to the result" at any point takes the same record.</item>
    /// <item>The year after a first flight was watched is, bit for bit, the year after the same go resolved unwatched; what it left
    /// in orbit is in the registry.</item>
    /// </list>
    /// </summary>
    public sealed class WatchedFlightTests
    {
        const double ProofLimitSeconds = 480, PlanLimitSeconds = 240;

        /// <summary>A watched flight's Δv to spare against its record's, m/s (frames slice the steps differently; warp takes larger ones).</summary>
        const double WatchedSpareTolerance = 10.0;

        static IEnumerator Until(Func<bool> done, double seconds, string what)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!done() && clock.Elapsed.TotalSeconds < seconds)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, what + " within " + seconds + " s");
        }

        sealed class NoFlow : ICompanyFlow
        {
            public readonly List<CompanyScreen> Moves = new List<CompanyScreen>();

            public void Go(CompanyScreen screen) => Moves.Add(screen);
        }

        /// <summary>A desk that holds one planned flight (the scene's side reads only this).</summary>
        sealed class HeldDesk : IWatchDesk
        {
            public HeldDesk(WatchTicket ticket, WatchVehicle vehicle, WatchPlan plan)
            {
                Ticket = ticket;
                Vehicle = vehicle;
                Plan = plan;
            }

            public WatchStage Stage => WatchStage.Ready;
            public WatchTicket Ticket { get; }
            public WatchVehicle Vehicle { get; }
            public WatchPlan Plan { get; }
            public string Problem => string.Empty;
            public int Concluded { get; private set; }
            public IReadOnlyList<string> Go(string manifestEntryId) => Array.Empty<string>();
            public bool Show(WatchTicket ticket) => false;
            public bool OfferOpening() => false;
            public void Conclude() => Concluded++;
        }

        /// <summary>The flight as a spectator sees it: the director flying a world of its own, 60 frames a second, to the result (or to a skip).</summary>
        static WatchDirector Watch(IObjectResolver scope, HeldDesk desk, double skipAt)
        {
            WatchPlan plan = desk.Plan;
            var world = (HeadlessWorld)scope.Resolve<IHeadlessWorldFactory>().Create(plan.Vehicle.Parts, NullStepProbe.Instance, new NullSimulationEventSink());
            VehicleBlueprint blueprint = plan.Vehicle.Blueprint;
            world.Factory.Create(blueprint, world.Pads.OnPad(blueprint, scope.Resolve<ILaunchSite>(), world.Universe.Time));
            var services = new WatchFlightServices(world.UniverseReader, world.Inputs, world.Guidance, new EngineShutdown(world.Parts, world.EventSink), world.Separation,
                world.Stages, world.Orbits, world.Parts);
            var sim = new WatchSimulation(world.Universe, world.Coordinator, world.Clock, services, world.Settings);
            var director = new WatchDirector(desk, sim, scope.Resolve<WatchSettings>(), scope.Resolve<ILogService>());
            director.Launch();
            const float frame = 1f / 60f;
            for (int i = 0; i < 600000 && director.Phase != WatchPhase.Result; i++)
            {
                world.Coordinator.Advance(frame);
                director.Present(frame);
                if (director.Phase == WatchPhase.Ascent && director.MissionTime >= skipAt)
                {
                    director.SkipToResult();
                }
            }

            Assert.That(director.Phase, Is.EqualTo(WatchPhase.Result), "the watched flight came to its result");
            return director;
        }

        static WatchTicket Ticket(FlightRecord record, string key) => new WatchTicket(string.Empty, record, "test flight", "a payload", "low orbit", key);

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator A_watched_flight_is_its_record_and_the_year_after_it_is_the_year_after_the_same_go_unwatched()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SPATIUM_SAVE_ROOT")))
            {
                Assert.Ignore("Writes company saves: runs only with SPATIUM_SAVE_ROOT set (the gauntlet's own save folder), never into the player's.");
            }

            using (var harness = new SandboxScopeResolveTests.ScopeHarness<CompanyLifetimeScope>(SandboxScopeResolveTests.CompanyScene))
            {
                IObjectResolver scope = harness.Scope;
                var session = scope.Resolve<ICompanySession>();
                var source = scope.Resolve<ICompanyStateSource>();
                var commands = scope.Resolve<ICompanyCommands>();
                var hasher = scope.Resolve<ICompanyStateHasher>();
                var copier = scope.Resolve<ICompanyStateCopier>();
                var settings = scope.Resolve<WatchSettings>();
                var planner = scope.Resolve<IWatchPlanner>();
                session.Start("watched-flight", new CompanyIdentity());
                scope.Resolve<IYearRun>().Begin(0);
                UniTask proving = scope.Resolve<IProofService>().ProvePending(CancellationToken.None);
                yield return Until(() => proving.Status != UniTaskStatus.Pending, ProofLimitSeconds, "the starting proofs are flown");
                Assert.That(proving.Status, Is.EqualTo(UniTaskStatus.Succeeded));

                // ---- The opening flight (seeded to succeed), planned from the company's own record of it.
                FlightRecord opening = copier.CopyOf(source.Current.Flights)[0];
                Assert.That(opening.Succeeded, Is.True, "the opening flight is seeded to succeed");
                FlightSheet sheet = scope.Resolve<ISheetMapper>().ToFlight(opening.Sheet);
                Assert.That(scope.Resolve<ISheetDesigns>().TryDraw(sheet, out SheetVehicle drawn, out string problem), Is.True, problem);
                var vehicle = new WatchVehicle(drawn, drawn.At(opening.PayloadKg), new Dictionary<string, string>());
                DesignProof proof = source.Current.Proof(scope.Resolve<IProofFingerprint>().Of(sheet, opening.DestinationId), opening.DestinationId);
                Assert.That(proof.Status, Is.EqualTo(ProofStatus.Proven));

                WatchTicket nominalTicket = Ticket(opening, "test-nominal");
                Task<WatchPlan> nominalPlanning = planner.Plan(nominalTicket, vehicle, proof.Program, CancellationToken.None);
                yield return Until(() => nominalPlanning.IsCompleted, PlanLimitSeconds, "the nominal day's flight is planned");
                WatchPlan nominal = nominalPlanning.Result;
                NUnit.Framework.TestContext.WriteLine($"nominal: company {opening.ActualSpeedToSpareMs:F1} m/s to spare; engines ×{nominal.EngineFactor:F5} after {nominal.Flights} flights; record {nominal.Record}");
                Assert.That(nominal.Agrees, Is.True, "the flight of record ends as the company's resolution says");
                Assert.That(nominal.Record.ReachedOrbit, Is.True);
                Assert.That(WatchPlanner.Spare(nominal.Record), Is.EqualTo(opening.ActualSpeedToSpareMs).Within(settings.ReserveTolerance),
                    "the flight of record has the Δv to spare the company books");

                // Watched to the end: the scene's flight is its record.
                var nominalDesk = new HeldDesk(nominalTicket, vehicle, nominal);
                WatchDirector watched = Watch(scope, nominalDesk, double.PositiveInfinity);
                NUnit.Framework.TestContext.WriteLine($"watched: {watched.Check.ApoapsisAltitude / 1000:F2} × {watched.Check.PeriapsisAltitude / 1000:F2} km, {watched.Check.Spare:F1} m/s left, " +
                                      $"T+{watched.Check.FlightTime:F1} s (record T+{nominal.Record.FlightTime:F1} s)");
                Assert.That(watched.Skipped, Is.False);
                Assert.That(watched.Check.ReachedOrbit, Is.True);
                Assert.That(watched.Check.SameVerdict && watched.Check.SameOrbit, Is.True, "watched and record: the same verdict and the same orbit within the stated tolerance");
                Assert.That(watched.Check.Spare, Is.EqualTo(nominal.Record.ResidualDeltaV).Within(WatchedSpareTolerance));
                Assert.That(watched.BeatsPassed, Is.EqualTo(watched.Beats.Count), "every beat passed, the release included");

                // Skipped at three points: the result is the record's, whatever the scene had got to.
                foreach (double at in new[] { 5.0, 100.0, 250.0 })
                {
                    WatchDirector skipped = Watch(scope, nominalDesk, at);
                    Assert.That(skipped.Skipped, Is.True, $"skipped at T+{at}");
                    Assert.That(skipped.Check, Is.Null, "a skipped flight has no scene result of its own: the record stands");
                    Assert.That(skipped.BeatsPassed, Is.EqualTo(skipped.Beats.Count), "the record reached orbit: the whole timeline");
                }

                // ---- A draw that falls short: the same flight, the day leaving the upper stage 35 m/s short of the orbit.
                // A flight with little to spare: the rocket carrying what its proof was flown with, the proof's own reserve its nominal.
                FlightRecord shortRecord = copier.CopyOf(source.Current.Flights)[0];
                shortRecord.PayloadKg = proof.DesignPayloadKg;
                shortRecord.NominalSpeedToSpareMs = proof.ReserveMs;
                shortRecord.NominalReserveFraction = proof.ReserveFraction;
                var heavy = new WatchVehicle(drawn, drawn.At(shortRecord.PayloadKg), new Dictionary<string, string>());
                shortRecord.Succeeded = false;
                shortRecord.FailureKind = FlightFailureKind.Shortfall;
                shortRecord.FailureBeat = FlightBeat.Orbit;
                shortRecord.ActualSpeedToSpareMs = -35;
                WatchTicket shortTicket = Ticket(shortRecord, "test-short");
                Task<WatchPlan> shortPlanning = planner.Plan(shortTicket, heavy, proof.Program, CancellationToken.None);
                yield return Until(() => shortPlanning.IsCompleted, PlanLimitSeconds, "the short day's flight is planned");
                WatchPlan shortPlan = shortPlanning.Result;
                NUnit.Framework.TestContext.WriteLine($"short: engines ×{shortPlan.EngineFactor:F5} after {shortPlan.Flights} flights; record {shortPlan.Record}");
                Assert.That(shortPlan.Agrees, Is.True);
                Assert.That(shortPlan.Record.ReachedOrbit, Is.False, "a draw that falls short is a flight that falls short");
                WatchDirector watchedShort = Watch(scope, new HeldDesk(shortTicket, heavy, shortPlan), double.PositiveInfinity);
                Assert.That(watchedShort.Check.ReachedOrbit, Is.False, "and it visibly falls short when watched");
                Assert.That(watchedShort.Check.SameVerdict, Is.True);
                Assert.That(watchedShort.LostAtBeat, Is.GreaterThanOrEqualTo((int)WatchBeatKind.Staging), "it is lost on the upper stage (the guidance's verdict comes with the staging), not on the booster");
                Assert.That(watchedShort.BeatsPassed, Is.LessThan(watchedShort.Beats.Count), "and never reaches its cut-off");

                // ---- A first flight from the Manifest: watched, the year is the year of the same go given unwatched.
                foreach (JobView job in scope.Resolve<IJobsBoardReader>().Jobs())
                {
                    if (job.Status == JobStatus.Open && (job.Fit.State == FitState.Fits || job.Fit.State == FitState.Marginal))
                    {
                        commands.Do(new SignJob(job.Id));
                    }
                }

                string entry = null;
                for (int press = 0; press < 30 && entry == null; press++)
                {
                    ManifestRowView row = scope.Resolve<IManifestReader>().Rows().FirstOrDefault(r => r.FirstFlight && r.CanFlyNow);
                    entry = row?.EntryId;
                    if (entry == null)
                    {
                        commands.Run();
                    }
                }

                Assert.That(entry, Is.Not.Null, "a first flight is offered its go within the year");
                ulong before = hasher.Hash(source.Current);
                int eventsBefore = source.Current.Events.Count;
                CommandResult unwatched = scope.Resolve<ICompanyCommandProcessor>().Apply(source.Current, new GoForLaunch(entry));
                Assert.That(unwatched.Accepted, Is.True);
                ulong unwatchedHash = hasher.Hash(unwatched.State);

                var flow = new NoFlow();
                var desk = new WatchDesk(scope.Resolve<WatchCompanySide>(), scope.Resolve<WatchFlightSide>(), scope.Resolve<IWatchAssetLog>(), flow, scope.Resolve<ILogService>());
                Assert.That(desk.Go(entry), Is.Empty);
                Assert.That(flow.Moves, Is.EqualTo(new[] { CompanyScreen.Watch }), "a first flight's go goes to the pad");
                Assert.That(hasher.Hash(source.Current), Is.EqualTo(before), "nothing is booked while it is watched");
                yield return Until(() =>
                {
                    desk.Tick();
                    return desk.Stage == WatchStage.Ready || desk.Stage == WatchStage.Refused;
                }, PlanLimitSeconds, "the first flight's day is planned");
                Assert.That(desk.Stage, Is.EqualTo(WatchStage.Ready), desk.Problem);
                Assert.That(desk.Plan.Agrees, Is.True);
                bool delivered = desk.Ticket.Record.Succeeded;
                string key = desk.Ticket.AssetKey;
                int records = scope.Resolve<IOrbitalAssetReader>().Records.Count;
                desk.Conclude();
                Assert.That(hasher.Hash(source.Current), Is.EqualTo(unwatchedHash), "the year after the watched flight is the year after the same go unwatched");
                Assert.That(flow.Moves.Last(), Is.EqualTo(CompanyScreen.Board));
                Assert.That(desk.Stage, Is.EqualTo(WatchStage.None));
                IReadOnlyList<OrbitalAssetRecord> registry = scope.Resolve<IOrbitalAssetReader>().Records;
                if (delivered)
                {
                    Assert.That(registry.Count, Is.EqualTo(records + 2), "the payload and the upper stage are in the registry");
                    Assert.That(registry.Select(r => r.Kind), Has.Member(WatchAssetLog.Kind(WatchAssetLog.SatelliteKind, key)));
                    Assert.That(registry.Select(r => r.Kind), Has.Member(WatchAssetLog.Kind(WatchAssetLog.UpperStageKind, key)));
                }
                else
                {
                    Assert.That(registry.Count, Is.EqualTo(records), "a lost flight leaves nothing in orbit");
                }

                // The result is a stop of the model's own (UX §2.6 stop 9): the flight's event halts a run, delivered or lost.
                Assert.That(source.Current.Events.Any(e => e.Number > eventsBefore && e.StopsByDefault &&
                                                           (e.Type == CompanyEventType.FlightSucceeded || e.Type == CompanyEventType.FlightFailed)), Is.True,
                    "the flight's result is a stop of the model's own");
            }
        }
    }
}

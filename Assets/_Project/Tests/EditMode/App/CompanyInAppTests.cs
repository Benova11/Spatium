using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.App;
using Spatium.Company.Commands;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Simulation;
using Spatium.Gameplay.Company;
using Spatium.Gameplay.Company.Session;
using Spatium.Meta.Saves;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Guards;
using Spatium.Tests.EditMode.Meta.Saves;
using UnityEngine.TestTools;
using VContainer;

namespace Spatium.Tests.EditMode.App
{
    /// <summary>
    /// The company game inside the app (S8 T3), on the company scene's real scope (its entry points held back, as
    /// <see cref="SandboxScopeResolveTests"/> builds it): the real flight side proves the starting rocket by flying it, time runs to a
    /// stop, a job is signed, and the year saves and loads back to the same state.
    /// </summary>
    public sealed class CompanyInAppTests
    {
        /// <summary>The proofs are flown for real (two destinations, every core): tens of seconds, more on a loaded machine.</summary>
        const double ProofLimitSeconds = 480;

        const string TestSlot = "test-company-in-app";

        static IEnumerator Until(Func<bool> done, double seconds, string what)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!done() && clock.Elapsed.TotalSeconds < seconds)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, what + " within " + seconds + " s");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator A_new_company_is_proven_by_flying_runs_to_a_stop_signs_a_job_and_saves_and_loads_to_the_same_state()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SPATIUM_SAVE_ROOT")))
            {
                Assert.Ignore("Writes company saves: runs only with SPATIUM_SAVE_ROOT set (the gauntlet's own save folder), never into the player's.");
            }

            using (var harness = new SandboxScopeResolveTests.ScopeHarness<CompanyLifetimeScope>(SandboxScopeResolveTests.CompanyScene))
            {
                VContainer.IObjectResolver scope = harness.Scope;
                var session = scope.Resolve<ICompanySession>();
                var source = scope.Resolve<ICompanyStateSource>();
                var run = scope.Resolve<IYearRun>();
                var queue = scope.Resolve<IProofQueue>();
                var proofs = scope.Resolve<IProofService>();
                var commands = scope.Resolve<ICompanyCommands>();
                var hasher = scope.Resolve<ICompanyStateHasher>();
                var scenario = scope.Resolve<ScenarioDefinition>();
                Assert.That(scenario.Id, Is.EqualTo("year-one-real"));

                // A new company: the starting rocket's proofs are awaited, its numbers the instant estimate until they are in.
                session.Start("in-app", new CompanyIdentity());
                run.Begin(0);
                Assert.That(queue.Pending(source.Current).Select(t => t.DestinationId), Is.EquivalentTo(new[] { "leo", "polar" }));

                var clock = System.Diagnostics.Stopwatch.StartNew();
                UniTask proving = proofs.ProvePending(CancellationToken.None);
                int reports = 0;
                var activity = scope.Resolve<IProofActivityReader>();
                Spatium.Gameplay.Company.Proving.ProofActivity last = null;
                yield return Until(() =>
                {
                    if (!ReferenceEquals(activity.Current, last))
                    {
                        last = activity.Current;
                        reports += last.Running ? 1 : 0;
                    }

                    return proving.Status != UniTaskStatus.Pending;
                }, ProofLimitSeconds, "the starting proofs are flown");
                Assert.That(proving.Status, Is.EqualTo(UniTaskStatus.Succeeded));
                Assert.That(queue.Pending(source.Current), Is.Empty);
                Assert.That(reports, Is.GreaterThan(0), "the rehearsal stream was readable from the main thread while they flew");
                Assert.That(activity.Current.Running, Is.False);

                // Proven by flying, against the figures the scenario records for this rocket (Core FlightProof, 2026-11-29): within 3 %.
                foreach (ReferencePayload reference in scenario.StartingDesign.ReferencePayloads)
                {
                    DesignProof proof = source.Current.Proofs.First(p => p.DesignId == "d1" && p.DestinationId == reference.DestinationId);
                    Assert.That(proof.Status, Is.EqualTo(ProofStatus.Proven), reference.DestinationId + ": " + proof.Reason);
                    Assert.That(proof.PayloadKg, Is.EqualTo(reference.PayloadKg).Within(0.03 * reference.PayloadKg), reference.DestinationId);
                    Assert.That(proof.Flights, Is.GreaterThan(0));
                    NUnit.Framework.TestContext.WriteLine($"{reference.DestinationId}: proven {proof.PayloadKg / 1000:F2} t (recorded {reference.PayloadKg / 1000:F2} t, " +
                                                          $"estimate {proof.EstimatePayloadKg / 1000:F2} t), {proof.Flights} flights");
                }

                NUnit.Framework.TestContext.WriteLine($"starting proofs: {clock.Elapsed.TotalSeconds:F1} s, {reports} rehearsal reports read");

                // Enter, until time has run and stopped: the opening's halts first, then months to the first stop.
                int presses = 0, months = 0;
                while (months == 0 || !run.Current.Waits)
                {
                    Assert.That(++presses, Is.LessThan(40), "time runs to a stop");
                    RunResult result = commands.Run();
                    Assert.That(result.Reasons, Is.Empty);
                    months += result.MonthsEnded;
                }

                Assert.That(run.Current.Events.All(e => e.StopsByDefault));

                // Sign a job the rocket can fly.
                JobView job = scope.Resolve<IJobsBoardReader>().Jobs().First(j => j.Status == JobStatus.Open && j.Fit.State != FitState.CannotReach && j.Fit.State != FitState.WillNotFit);
                Assert.That(commands.Do(new SignJob(job.Id)).Accepted, Is.True);
                Assert.That(scope.Resolve<IManifestReader>().Rows().Any(r => r.JobIds.Contains(job.Id)), Is.True, "the signed job is on the Manifest");

                // Save; play on; load: the same state, bit for bit, halting where it did, its proofs still the proofs.
                var saves = scope.Resolve<ICompanySaves>();
                ulong saved = hasher.Hash(source.Current);
                int shown = run.EventsShown, proven = source.Current.Proofs.Count(p => p.Status == ProofStatus.Proven);
                UniTask<bool> written = saves.WriteAsync(TestSlot, saves.Capture("In-app test"), CancellationToken.None);
                yield return Until(() => written.Status != UniTaskStatus.Pending, 60, "the save is written");
                Assert.That(written.GetAwaiter().GetResult(), Is.True);

                for (int i = 0; i < 12 && hasher.Hash(source.Current) == saved; i++)
                {
                    if (commands.Run().Reasons.Count > 0)
                    {
                        QuestionView question = scope.Resolve<IEventsReader>().Questions().First();
                        commands.Do(new AnswerQuestion(question.Id, question.Options[0]));
                    }
                }

                Assert.That(hasher.Hash(source.Current), Is.Not.EqualTo(saved), "the year moved on");

                UniTask<LoadFailure> loaded = saves.LoadAsync(TestSlot, CancellationToken.None);
                yield return Until(() => loaded.Status != UniTaskStatus.Pending, 60, "the save is loaded");
                Assert.That(loaded.GetAwaiter().GetResult(), Is.EqualTo(LoadFailure.None));
                Assert.That(hasher.Hash(source.Current), Is.EqualTo(saved));
                Assert.That(run.EventsShown, Is.EqualTo(shown));
                Assert.That(source.Current.Proofs.Count(p => p.Status == ProofStatus.Proven), Is.EqualTo(proven));
                Assert.That(queue.Pending(source.Current), Is.Empty, "a loaded year's proofs are not flown again");
                Assert.That(queue.DesignsToRequest(source.Current), Is.Empty, "and none is stale: the flight side's data is the same");

                // The title screen's Continue finds it; a save that is not there is a typed failure that changes nothing.
                UniTask<CompanySaveEntry> newest = new CompanySaveList(scope.Resolve<IFlightSaveCodec>(), scope.Resolve<CompanySaveStore>()).NewestAsync(CancellationToken.None);
                yield return Until(() => newest.Status != UniTaskStatus.Pending, 60, "the saves are listed");
                Assert.That(newest.GetAwaiter().GetResult().Exists, Is.True);
                UniTask<LoadFailure> missing = saves.LoadAsync("no-such-save", CancellationToken.None);
                yield return Until(() => missing.Status != UniTaskStatus.Pending, 60, "the missing save is reported");
                Assert.That(missing.GetAwaiter().GetResult(), Is.EqualTo(LoadFailure.NotFound));
                Assert.That(hasher.Hash(source.Current), Is.EqualTo(saved));

                UniTask<bool> deleted = scope.Resolve<CompanySaveStore>().Storage.DeleteAsync(TestSlot, CancellationToken.None);
                yield return Until(() => deleted.Status != UniTaskStatus.Pending, 60, "the test's save is deleted");
            }
        }

        /// <summary>A flight save made before the company existed (its only section type the launch record) loads through the app's save stack as it did.</summary>
        [Test]
        public void A_flight_only_save_still_loads_with_the_company_in_the_allow_list()
        {
            using (var harness = new SandboxScopeResolveTests.ScopeHarness<CompanyLifetimeScope>(SandboxScopeResolveTests.CompanyScene))
            {
                var kit = new SaveTestKit(TestSimulation.EarthWithoutAir(), sections: new SaveSectionTypes(new[] { typeof(Spatium.Gameplay.Session.LaunchRecord) }));
                string flightSave = kit.Save();

                var codec = harness.Scope.Resolve<IFlightSaveCodec>();
                SaveDecodeResult decoded = codec.Decode(flightSave, kit.Sim.Restore.RootTypes);
                Assert.That(decoded.Succeeded, Is.True, decoded.Failure + " " + decoded.ErrorField);
                Assert.That(decoded.SchemaMatches, Is.True, "the flight's own shape is untouched");
                var hasher = new StateHasher(kit.Shape);
                Assert.That(hasher.Hash(decoded.Document.Roots), Is.EqualTo(hasher.Hash(kit.Document().Roots)));

                // And it is not a company save: the company loader refuses it without touching the year.
                Assert.That(decoded.Document.Header.FlightId, Is.Not.EqualTo(CompanySaveFormat.Flight));

                // A company year through the same codec: no simulation roots, its sections allow-listed by the app.
                var types = harness.Scope.Resolve<SaveSectionTypes>().Types;
                Assert.That(types, Has.Member(typeof(CompanySnapshot)));
                Assert.That(types, Has.Member(typeof(OrbitalAssetRegistryState)));
                Assert.That(types, Has.Member(typeof(Spatium.Gameplay.Session.LaunchRecord)));
            }
        }
    }
}

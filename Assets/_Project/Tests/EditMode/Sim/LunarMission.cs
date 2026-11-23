using System.Collections.Generic;
using System.Text;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The reference mission flown in one continuous run on one vehicle (Sprint 4 T8): the stock LV-9 with the lunar stack on the
    /// Cape pad at the game's start, warped on the pad to a launch window for the Moon, the ascent program to a 200 km parking orbit,
    /// the free-return TLI by EXEC (the pilot stages where EXEC waits), the third stage dropped, a mid-course correction by EXEC on
    /// the descent stage, a rails coast through the sphere-of-influence change, LOI by EXEC, phasing in lunar orbit to a pass over
    /// the SW Mare Tranquillitatis site with the Sun low in the east, the deorbit by EXEC and DESCENT to the ground — the Moon's LOLA
    /// field staged when the path first reaches the Moon and applied by the commit phase, as in the game. Frames of 1/60 s with the
    /// warp a player would ask for (rails between events, physics ×4 through burns; Core clamps). Each leg leaves a
    /// <see cref="LunarMissionLeg"/>; the fixture asserts and reports.
    /// </summary>
    public sealed partial class LunarMission
    {
        const double Degree = MathD.DegreesToRadians, FrameSeconds = 1.0 / 60.0;
        public static readonly BodyId Earth = TestBodies.Earth, Moon = TestBodies.Moon;

        /// <summary>The landing site (Sprint 4 producer decision; brief §E): SW Mare Tranquillitatis, 0.7° N, 23.5° E.</summary>
        public static readonly double SiteLatitude = 0.7 * Degree, SiteLongitude = 23.5 * Degree;

        /// <summary>The game's start (the universe asset's start time: the epoch 2031-03-18 14:40 UTC plus TT − UTC), s since J2000.</summary>
        public const double GameStart = TestBodies.GameEpoch + 69.184;

        /// <summary>Lighting at touchdown (brief §D): the Sun 7–15° up in the east; aimed at 11°.</summary>
        public static readonly double SunLow = 7.0 * Degree, SunAim = 11.0 * Degree, SunHigh = 15.0 * Degree;

        /// <summary>
        /// The ascent as flown (this run, kick 3.2° since S5 T2; 3.8° flew the same 404 s): orbit insertion this long after lift-off, this far downrange (orbit angle) — the
        /// idealised parking orbit the launch planning solves TLI on (the real TLI is solved again on the orbit reached).
        /// </summary>
        const double InsertionDelay = 404.0, InsertionArc = 0.201;

        /// <summary>The ascent program is engaged this long before the window: the engines spool and the clamps release at T/W 1.2.</summary>
        const double EngageLead = 2.76;

        /// <summary>The first TLI ignition no sooner than this after insertion (ORIENT of the stack with the spent second stage, then t½).</summary>
        const double MinimumCoast = 1500.0;

        /// <summary>EXEC is engaged this long before a node's ignition (ORIENT, then WAIT on rails), as a player would.</summary>
        const double OrientLead = 1200.0;

        /// <summary>The mid-course correction this long after TLI's cut-off (task: about +1 d).</summary>
        const double CorrectionAfter = 86400.0;

        /// <summary>Lunar orbit time between LOI and the landing the plan accepts (brief §D's wait, RM §1.3 phasing).</summary>
        const double MinimumStay = 3 * 3600.0, MaximumStay = 24 * 3600.0;

        readonly HeightFieldRegistry _fields = new HeightFieldRegistry();
        readonly BodyHeightField _moonField;
        readonly LaunchWindowCalculator _windows;
        readonly NextEventQuery _nextEvent;

        /// <param name="lola">Whether to stage the Moon's LOLA field when the path reaches the Moon (off: the analytic sphere; legs that never reach the Moon).</param>
        public LunarMission(bool lola = true)
        {
            Lola = lola && LolaTerrain.TryDecode(out _moonField);
            Sim = TestSimulation.EarthAndMoon(TestLv9.Catalog(), _fields);
            Sim.Universe.Restore(GameStart, 0, Sim.Settings.FixedStep);
            EarthMask = Spatium.Tests.EditMode.Core.Support.EarthMask.TryLoad(out LandSeaMask mask);
            if (EarthMask)
            {
                Sim.LandSea.Register(Earth, mask);
            }

            _windows = new LaunchWindowCalculator(Sim.Catalog, Sim.Frames, Sim.Ephemeris);
            _nextEvent = new NextEventQuery(Sim.UniverseReader, Sim.PlanReader, Sim.Predictor, Sim.BurnTiming, Sim.EngageTiming, Sim.Planning, Sim.PredictionSettings);
            Ascent = new AscentMission(TestLv9.Lv9(Sim.Parts), AscentMission.Lv9Parameters, Sim);
            Vehicle = Ascent.Vehicle;
            Sim.Universe.ActiveVehicleId = Vehicle.Id;
            ThirdStageLoaded = StagePropellant(TestLv9.S3Tank);
            DescentLoaded = StagePropellant(TestLv9.Lander);
            ReturnLoaded = StagePropellant(TestLv9.Service3);
        }

        /// <summary>Propellant loaded on the pad in the third, descent and return stages, kg.</summary>
        public double ThirdStageLoaded { get; }

        public double DescentLoaded { get; }

        public double ReturnLoaded { get; }

        /// <summary>The arrival after the mid-course correction as flown (periselene, free return, plane).</summary>
        public Arrival Corrected { get; private set; }

        public TestSimulation Sim { get; }
        public AscentMission Ascent { get; }
        public VehicleState Vehicle { get; }

        /// <summary>True when the Moon's ground is the LOLA field (the Git LFS grids checked out); else the analytic sphere.</summary>
        public bool Lola { get; }

        /// <summary>True when the Earth's land/sea mask is the shipped one (Git LFS); else all land (no splashdown possible).</summary>
        public bool EarthMask { get; }

        public List<LunarMissionLeg> Legs { get; } = new List<LunarMissionLeg>();
        public StringBuilder Log { get; } = new StringBuilder();

        // The plan.
        public LaunchWindow Window { get; private set; }
        public double SunAimTime { get; private set; } = double.NaN;
        public double LandingAim { get; private set; } = double.NaN;
        public double LiftOff { get; private set; } = double.NaN;
        public Arrival PlannedArrival { get; private set; }
        public Pass LandingPass { get; private set; }
        public int OrbitsWaited { get; private set; }

        // Seams.
        public int StagePresses { get; private set; }
        public int PresetStages { get; private set; }
        public int WarpViolations { get; private set; }
        public int CappedFrames { get; private set; }
        public double TerrainCommitted { get; private set; } = double.NaN;
        public double LowestBeforeCommit { get; private set; } = double.PositiveInfinity;
        public double OrientTime { get; private set; } = double.NaN;
        public double TliIgnitionLate { get; private set; } = double.NaN;
        public double MoonOutOfPlane { get; private set; } = double.NaN;
        public double SoiChangeMiss { get; private set; } = double.NaN;
        public double LandingCrossrange { get; private set; } = double.NaN;
        public double PlaneChange { get; private set; }
        public ProgramOutcome FinalOutcome { get; private set; }
        public TouchdownReport Touchdown { get; private set; }
        public double DistanceFromSite { get; private set; } = double.NaN;
        public double SunAtTouchdown { get; private set; } = double.NaN;
        public double ReturnStageDeltaV { get; private set; } = double.NaN;
        public double ReturnStackMass { get; private set; } = double.NaN;

        public LunarMissionLeg Leg(string name) => Legs.Find(l => l.Name == name);

        /// <summary>Flies the whole mission out to the Moon's surface, leg by leg; stops at the first leg that fails (its record says why).</summary>
        public bool Fly()
        {
            PlanLaunch();
            return FlyPad() && FlyAscent() && FlyTli() && FlyDisposal() && FlyCorrection() && FlyCoast() && FlyLoi() && FlyPhasing() && FlyDeorbit() && FlyDescent();
        }

        /// <summary>Flies the whole mission, Earth pad → the Moon's surface → splashdown (S5 T4), leg by leg; stops at the first leg that fails.</summary>
        public void FlyThereAndBack()
        {
            if (Fly())
            {
                FlyHome();
            }
        }

        /// <summary>
        /// The first legs only (the gauntlet's cheap determinism guard): warp on the pad to <paramref name="liftOff"/>, engage the ascent
        /// and fly <paramref name="seconds"/> of it in 60 Hz frames at physics warp ×4.
        /// </summary>
        public void FlyFirstSeconds(double liftOff, double seconds)
        {
            WarpTo(liftOff - EngageLead);
            Ascent.Engage();
            double end = Sim.Universe.Time + seconds;
            while (Sim.Universe.Time < end)
            {
                Frame(4.0, FrameSeconds);
            }
        }

        LunarMissionLeg Begin(string name, double budget)
        {
            var leg = new LunarMissionLeg(name, budget) { Start = Sim.Universe.Time };
            Legs.Add(leg);
            return leg;
        }

        bool End(LunarMissionLeg leg, bool ok)
        {
            leg.End = Sim.Universe.Time;
            leg.SecondStage = StagePropellant(TestLv9.FirstS2Tank);
            leg.ThirdStage = StagePropellant(TestLv9.S3Tank);
            leg.Descent = StagePropellant(TestLv9.Lander);
            leg.Return = StagePropellant(TestLv9.Service3);
            leg.Hash = StateHash.Of(Sim.Universe);
            if (Vehicle.Situation == Situation.Flying || Vehicle.Situation == Situation.Coasting)
            {
                double mu = Sim.Catalog.Get(Vehicle.ReferenceBody).GravitationalParameter, radius = Sim.Catalog.Get(Vehicle.ReferenceBody).Radius;
                leg.Periapsis = PeriapsisRadius(Vehicle.State, mu) - radius;
                leg.Apoapsis = ApoapsisRadius(Vehicle.State, mu) - radius;
            }

            Log.AppendLine($"[{leg.Name}] T+{Elapsed(leg.End)} {leg.Outcome}; {leg.Notes}");
            return ok;
        }

        /// <summary>EXEC's end in words, its remaining measure kept on the leg.</summary>
        string ExecOutcome(LunarMissionLeg leg, ProgramOutcome outcome)
        {
            ProgramReport report = Vehicle.Program.Report;
            leg.Residual = report.Value1;
            return $"{outcome}, remaining {report.Value1 * 1000:F1} mm/s ({report.CutOff} cut-off; vector residual {report.Value2 * 1000:F0} mm/s)";
        }

        /// <summary>Mission elapsed time since lift-off, words (days hh:mm:ss).</summary>
        public string Elapsed(double time)
        {
            double t = double.IsNaN(LiftOff) ? time - GameStart : time - LiftOff;
            string sign = t < 0 ? "−" : "";
            t = System.Math.Abs(t);
            int days = (int)(t / 86400);
            t -= days * 86400.0;
            return $"{sign}{days}d {(int)(t / 3600):D2}:{(int)(t % 3600 / 60):D2}:{(int)(t % 60):D2}";
        }

        /// <summary>Propellant (methalox) left in the stage that holds part <paramref name="partId"/>, kg; NaN once it has left the vehicle.</summary>
        public double StagePropellant(int partId)
        {
            int index = Vehicle.IndexOfPart(partId);
            if (index < 0)
            {
                return double.NaN;
            }

            int section = Sim.Topology.Get(Vehicle).Section[index];
            return Sim.Propellant.Available(Vehicle, section, TestParts.Lox) + Sim.Propellant.Available(Vehicle, section, TestVehicles.Ch4);
        }

        // ---------------------------------------------------------------- the legs

        /// <summary>
        /// The launch opportunity: the Sun 11° over the site (rising) fixes the landing; the windows (the Core rule) before it are
        /// tried with the TLI solved on an idealised parking orbit for each, the transit refined twice; the one whose landing comes
        /// nearest the aim with 3–24 h in lunar orbit wins.
        /// </summary>
        void PlanLaunch()
        {
            SunAimTime = SunCrossing(GameStart + 3.5 * TestBodies.Day, SunAim);
            double best = double.PositiveInfinity, after = SunAimTime - 5.5 * TestBodies.Day;
            for (int k = 0; k < 10; k++)
            {
                if (!_windows.TryFindNext(TestVehicles.Cape, Moon, after, 72 * 3600.0, out LaunchWindow window))
                {
                    break;
                }

                after = window.LaunchTime + 60.0;
                for (int i = 0; i < 3; i++)
                {
                    // The transit to the closest approach (any side) refines the window: the plane must hold the Moon when it is met.
                    StateVector parking = IdealParking(window, out double insertion);
                    if (!ClosestPass(parking, insertion, insertion + MinimumCoast, out double met) ||
                        !_windows.TryFindNext(TestVehicles.Cape, Moon, window.LaunchTime - 1800.0, met - window.LaunchTime, out LaunchWindow refined))
                    {
                        break;
                    }

                    window = refined;
                }

                StateVector orbit = IdealParking(window, out double inserted);
                if (!SolveFreeReturn(orbit, inserted, inserted + MinimumCoast, out _, out _, out Arrival arrival))
                {
                    Log.AppendLine($"  window lift-off {Elapsed(window.LaunchTime)}: no free return");
                    continue;
                }

                double landing = System.Math.Max(arrival.Time + MinimumStay, System.Math.Min(arrival.Time + MaximumStay, SunAimTime));
                double score = System.Math.Abs(landing - SunAimTime);
                Log.AppendLine($"  window lift-off {Elapsed(window.LaunchTime)} after the start (δ_Moon {window.TargetDeclination / Degree:F2}°): periselene " +
                               $"{Elapsed(arrival.Time)}, landing aim {(landing - SunAimTime) / 3600:+0.0;−0.0} h from the Sun at 11°");
                if (score < best)
                {
                    best = score;
                    Window = window;
                    LandingAim = landing;
                }

                if (arrival.Time > SunAimTime)
                {
                    break;
                }
            }
        }

        /// <summary>The parking orbit the ascent reaches from <paramref name="window"/> (circular, 200 km, the window's plane), at insertion.</summary>
        StateVector IdealParking(in LaunchWindow window, out double insertion)
        {
            double r = TestBodies.EarthRadius + AscentMission.TargetAltitude;
            insertion = window.LaunchTime + InsertionDelay;
            Vector3d site = Sim.Frames.SurfacePosition(Earth, TestVehicles.Cape.Location, window.LaunchTime).Normalized;
            Vector3d radial = QuaternionD.AxisAngle(window.PlaneNormal, InsertionArc).Rotate(site);
            return new StateVector(radial * r, Vector3d.Cross(window.PlaneNormal, radial) * System.Math.Sqrt(TestBodies.EarthMu / r));
        }

        bool FlyPad()
        {
            LunarMissionLeg leg = Begin("pad", double.NaN);
            WarpTo(Window.LaunchTime - EngageLead);
            GeodeticCoordinate place = Sim.Frames.ToGeodetic(Earth, Vehicle.Position, Sim.Universe.Time);
            leg.Outcome = Vehicle.Situation.ToString();
            leg.Notes = $"warped {(Sim.Universe.Time - leg.Start) / 86400:F3} d on the pad to the window; still at {place.Latitude / Degree:F4}° N {place.Longitude / Degree:F4}° E";
            return End(leg, Vehicle.Situation == Situation.Prelaunch);
        }

        bool FlyAscent()
        {
            LunarMissionLeg leg = Begin("ascent", 9450.0);
            bool reached = Ascent.FlyFrames(1500, FrameSeconds, 4);
            LiftOff = Sim.Universe.Time - Ascent.OrbitTime;
            Sim.Observer.OnStep = (_, __) => { };
            Sim.Orbits.TryGet(Vehicle.Id, out OrbitReadout orbit);
            leg.Planned = double.NaN;
            leg.Used = Ascent.DeltaVExpended;
            leg.Stage = "S1 + S2";
            leg.Outcome = reached ? Vehicle.Program.Outcome.ToString() : "not reached";
            Vector3d normal = Vector3d.Cross(Vehicle.Position, Vehicle.Velocity).Normalized;
            leg.Notes = $"lift-off {LiftOff - Window.LaunchTime:+0.00;−0.00} s from the window; {orbit.Orbit.ApoapsisAltitude / 1000:F1} × {orbit.Orbit.PeriapsisAltitude / 1000:F1} km, " +
                        $"i {orbit.Orbit.Inclination / Degree:F3}°, plane {Vector3d.Angle(normal, Window.PlaneNormal) / Degree:F3}° from the window's; " +
                        $"T+{Ascent.OrbitTime:F0} s, max-Q {Vehicle.MaxDynamicPressure.DynamicPressure / 1000:F1} kPa, stage {Vehicle.CurrentStage}, " +
                        $"gravity {Ascent.GravityLoss:F0} drag {Ascent.DragLoss:F0} steering {Ascent.SteeringLoss:F0} m/s; peak utilisation {Ascent.Structure.MaxUtilisation:P0}; " +
                        $"insertion arc {Vector3d.Angle(Vehicle.Position, Sim.Frames.SurfacePosition(Earth, TestVehicles.Cape.Location, LiftOff)) :F3} rad";
            return End(leg, reached);
        }

        bool FlyTli()
        {
            LunarMissionLeg leg = Begin("TLI", BudgetOf("tli"));
            Sim.Targets.SetTarget(Vehicle.Id, PlanTarget.ForBody(Moon));
            double now = Sim.Universe.Time;
            if (!SolveFreeReturn(Vehicle.State, now, now + MinimumCoast, out double nodeTime, out double deltaV, out Arrival arrival))
            {
                leg.Outcome = "no free return found";
                return End(leg, false);
            }

            PlannedArrival = arrival;
            Vector3d normal = Vector3d.Cross(Vehicle.Position, Vehicle.Velocity).Normalized;
            Vector3d moon = Sim.Ephemeris.StateRelativeTo(Moon, Earth, arrival.Time).Position.Normalized;
            MoonOutOfPlane = System.Math.Asin(Vector3d.Dot(normal, moon));
            int node = Sim.PlanEditor.Add(Vehicle.Id, nodeTime).NodeId;
            Sim.PlanEditor.SetComponents(Vehicle.Id, node, deltaV, 0, 0);
            leg.Planned = deltaV;
            // The game reaches the Moon's ground as soon as a patch of the plan does (TerrainStreamingPresenter): staged now.
            StageMoonTerrain();

            double ignition = Sim.BurnTiming.IgnitionTime(Vehicle.Id, 0);
            ProgramOutcome outcome = RunProgram(FlightProgramId.Execute, node, out Vector3d sensed, out double opened, 3 * 3600.0);
            TliIgnitionLate = opened - ignition;
            leg.Used = sensed.Magnitude;
            leg.Stage = "S2 remainder + S3";
            leg.Outcome = ExecOutcome(leg, outcome);
            Arrival flown = Encounter(Vehicle.ReferenceBody, Vehicle.State, Sim.Universe.Time, System.Array.Empty<ManoeuvreNode>(), PredictionPrecision.Fine);
            leg.Notes = $"node at {Elapsed(nodeTime)} ({nodeTime - (LiftOff + Ascent.OrbitTime):F0} s after insertion), planned periselene {arrival.Periselene / 1000:F1} km at " +
                        $"{Elapsed(arrival.Time)}, return perigee {arrival.ReturnPerigee / 1000:F1} km, free return {arrival.FreeReturn}; Moon {MoonOutOfPlane / Degree:F2}° " +
                        $"out of the parking plane at arrival; ORIENT {OrientTime:F0} s, ignition {TliIgnitionLate:+0.00;−0.00} s from t_n − t½; stages pressed {StagePresses}; " +
                        $"flown periselene {flown.Periselene / 1000:F0} km ({flown.Kind})";
            return End(leg, outcome == ProgramOutcome.Completed);
        }

        /// <summary>The third stage's disposal (RM §2.4: S3's third ignition is disposal; D flies MCC): the pilot stages the decoupler, then the descent engine.</summary>
        bool FlyDisposal()
        {
            LunarMissionLeg leg = Begin("S3 disposal", double.NaN);
            double left = StagePropellant(TestLv9.S3Tank);
            int before = Vehicle.CurrentStage;
            // Throttle 0: one press does one thing (separate S7 TLI), then — once the lock-out is over — one lights the descent engine.
            Coast(0);
            PressStage();
            Frames(30, 1);
            while (Sim.StagingRules.Next(Vehicle.Id).Locked)
            {
                Frames(1, 1);
            }

            PressStage();
            Frames(30, 1);
            leg.Outcome = $"stage {before} → {Vehicle.CurrentStage}";
            leg.Notes = $"S3 dropped with {left / 1000:F2} t of propellant; {Vehicle.Parts.Count} parts, {Sim.Mass.Get(Vehicle).Mass / 1000:F2} t";
            return End(leg, Vehicle.IndexOfPart(TestLv9.S3Tank) < 0 && Vehicle.CurrentStage == TestLv9.AscentStageLimit + 3);
        }

        bool FlyCorrection()
        {
            LunarMissionLeg leg = Begin("MCC", 30.0);
            double at = Legs.Find(l => l.Name == "TLI").End + CorrectionAfter;
            Arrival now = Encounter(Vehicle.ReferenceBody, Vehicle.State, Sim.Universe.Time, System.Array.Empty<ManoeuvreNode>(), PredictionPrecision.Fine);
            LandingAim = System.Math.Max(PlannedArrival.Time + MinimumStay, System.Math.Min(PlannedArrival.Time + MaximumStay, SunAimTime));
            Vector3d pnr = SolveCorrection(Vehicle.State, Sim.Universe.Time, at, PlannedArrival.Time, LandingAim, out Arrival corrected);
            int node = Sim.PlanEditor.Add(Vehicle.Id, at).NodeId;
            Sim.PlanEditor.SetComponents(Vehicle.Id, node, pnr.X, pnr.Y, pnr.Z);
            leg.Planned = pnr.Magnitude;
            WarpTo(Sim.BurnTiming.IgnitionTime(Vehicle.Id, 0) - OrientLead);
            ProgramOutcome outcome = RunProgram(FlightProgramId.Execute, node, out Vector3d sensed, out _, 3 * 3600.0);
            leg.Used = sensed.Magnitude;
            leg.Stage = "D";
            leg.Outcome = ExecOutcome(leg, outcome);
            Arrival flown = Encounter(Vehicle.ReferenceBody, Vehicle.State, Sim.Universe.Time, System.Array.Empty<ManoeuvreNode>(), PredictionPrecision.Fine);
            PlannedArrival = flown;
            Corrected = flown;
            leg.Notes = $"before: periselene {now.Periselene / 1000:F0} km ({now.Kind}); node P {pnr.X:F2} N {pnr.Y:F2} R {pnr.Z:F2} m/s at {Elapsed(at)} → " +
                        $"{corrected.Periselene / 1000:F1} km, plane over the site at {Elapsed(LandingAim)} (crossrange {Crossrange(corrected.PlaneNormal, LandingAim) / 1000:F2} km); " +
                        $"flown: periselene {flown.Periselene / 1000:F1} km at {Elapsed(flown.Time)}, crossrange {Crossrange(flown.PlaneNormal, LandingAim) / 1000:F2} km, " +
                        $"retrograde {flown.Retrograde}, free return {flown.FreeReturn} (return perigee {flown.ReturnPerigee / 1000:F0} km)";
            return End(leg, outcome == ProgramOutcome.Completed);
        }

        /// <summary>The coast to the Moon: LOI planned first (a node beyond the SOI change), then warp to the next event — the SOI change.</summary>
        bool FlyCoast()
        {
            LunarMissionLeg leg = Begin("coast", double.NaN);
            Arrival arrival = PlannedArrival;
            double rp = TestBodies.MoonRadius + arrival.Periselene;
            double loi = -(arrival.Speed - System.Math.Sqrt(TestBodies.MoonMu / rp));
            int node = Sim.PlanEditor.Add(Vehicle.Id, arrival.Time).NodeId;
            Sim.PlanEditor.SetComponents(Vehicle.Id, node, loi, 0, 0);
            _loiNode = node;
            _loiPlanned = -loi;
            bool found = _nextEvent.TryGetNext(Vehicle.Id, out NextEvent next);
            if (found && next.Kind == NextEventKind.ReferenceChange)
            {
                WarpTo(next.ArrivalTime + 1.0, () => Vehicle.ReferenceBody == Moon);
            }

            ReferenceBodyChanged change = Sim.Events.ReferenceChanges.FindLast(e => e.Vehicle == Vehicle.Id);
            double crossing = change.To == Moon ? change.Time : double.NaN;
            SoiChangeMiss = crossing - next.EventTime;
            leg.Outcome = $"{Vehicle.ReferenceBody} at {Elapsed(crossing)}";
            leg.Notes = $"next event {next.Kind} predicted at {Elapsed(next.EventTime)}, crossed {SoiChangeMiss:+0.000;−0.000} s from it; LOI node {loi:F1} m/s at periselene";
            return End(leg, found && next.Kind == NextEventKind.ReferenceChange && Vehicle.ReferenceBody == Moon);
        }
    }
}

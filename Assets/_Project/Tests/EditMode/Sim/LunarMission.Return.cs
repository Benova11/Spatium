using System.Collections.Generic;
using Spatium.Core.Assembly;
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
    /// The way home (Sprint 5 T4): a stay on the surface, ASCENT from the surface (lift-off from the descent stage, the plane rule, 15 × 100 km),
    /// the circularisation it proposes flown by EXEC, TEI planned by Core's return planner (a revolution that lands in the ocean) and flown by
    /// EXEC, the return corrections Core proposes (TEI + 15 h, EI − 15 h, EI − 3 h; skipped under <see cref="SmallestCorrection"/>), ENTRY
    /// engaged at EI − 20 min with the return stage jettisoned by the pilot at EI − 15 min, the guided entry, the parachutes and the
    /// splashdown. The record of each leg is a <see cref="LunarMissionLeg"/>; the entry's numbers are kept on the mission.
    /// </summary>
    public sealed partial class LunarMission
    {
        /// <summary>The stay on the surface before lift-off, s (a short one: the window is always open under the plane rule, brief §A).</summary>
        const double SurfaceStay = 2 * 3600.0;

        /// <summary>A proposed correction smaller than this is not flown, m/s (≈ 1 km of perigee a day out; EXEC's cut-off is 0.02 m/s).</summary>
        const double SmallestCorrection = 0.05;

        /// <summary>ENTRY is engaged this long before the interface, and the return stage jettisoned this long before it (brief §C), s.</summary>
        const double EntryEngageLead = 1200.0, JettisonLead = 900.0;

        /// <summary>The budget lines (the one home: the catalogue's lunar landing and return, M5 brief §J).</summary>
        static readonly MissionTargetDefinition Budget = MissionTargetCatalog.For(TestBodies.CreateCatalog().Get(TestBodies.Earth), TestVehicles.Cape,
            90.0 * MathD.DegreesToRadians, AscentMission.TargetAltitude).LunarLandingAndReturn;

        readonly EntryPrediction _entryRead = new EntryPrediction();

        public static double BudgetOf(string legId)
        {
            foreach (MissionLegDefinition leg in Budget.Legs)
            {
                if (leg.Id == legId)
                {
                    return leg.DeltaV;
                }
            }

            return double.NaN;
        }

        // The lunar ascent's measures.
        public double LunarLiftOff { get; private set; } = double.NaN;
        public double SeparationAt3s { get; private set; } = double.NaN;
        public double ClosestAfterRelease { get; private set; } = double.PositiveInfinity;
        public double InsertionPeriapsis { get; private set; } = double.NaN;
        public double InsertionApoapsis { get; private set; } = double.NaN;
        public double InsertionGamma { get; private set; } = double.NaN;
        public double PlaneError { get; private set; } = double.NaN;
        public double PlaneRuleError { get; private set; } = double.NaN;
        public double AscentDeltaV { get; private set; } = double.NaN;
        public double CircularisationPlanned { get; private set; } = double.NaN;
        public double MassAfterCircularisation { get; private set; } = double.NaN;
        public Situation DescentStageSituation { get; private set; }

        // The return's measures.
        public ReturnProposal TeiProposal { get; private set; }
        public int TeiRevolutionsWaited { get; private set; }
        public double TeiReturnTime { get; private set; } = double.NaN;

        /// <summary>The return times tried for TEI: the planning default (2.7 d) first, then longer (cheaper, brief §B table), d.</summary>
        static readonly double[] ReturnTimes = { 2.7 * TestBodies.Day, 2.8 * TestBodies.Day, 2.9 * TestBodies.Day, 3.0 * TestBodies.Day, 3.1 * TestBodies.Day, 3.2 * TestBodies.Day };
        public double PlannedGamma { get; private set; } = double.NaN;
        public double FlownGammaAfterTei { get; private set; } = double.NaN;
        public double GammaBeforeEntry { get; private set; } = double.NaN;
        public double InterfaceTime { get; private set; } = double.NaN;
        public double MeasuredInterfaceGamma { get; private set; } = double.NaN;
        public double CorrectionsTotal { get; private set; }
        public GeodeticCoordinate PredictedLanding { get; private set; }
        public SurfaceKind PredictedKind { get; private set; }
        public double ReturnRemaining { get; private set; } = double.NaN;
        public double ReturnUsed { get; private set; } = double.NaN;

        // The entry's measures.
        public ProgramOutcome EntryOutcome { get; private set; }
        public double EntryMiss { get; private set; } = double.NaN;
        public GeodeticCoordinate EntryTarget { get; private set; }
        public double PeakG { get; private set; } = double.NaN;
        public double PeakFlux { get; private set; } = double.NaN;
        public double HeatLoad { get; private set; } = double.NaN;
        public double PeakConvectiveFlux { get; private set; } = double.NaN;
        public double PeakRadiativeFlux { get; private set; } = double.NaN;
        public double RadiativeHeatLoad { get; private set; } = double.NaN;
        public double AblatorUsed { get; private set; } = double.NaN;
        public int Reversals { get; private set; }
        public int EntryPredictions { get; private set; }
        public double EntrySolveSeconds { get; private set; }
        public TouchdownReport Splash { get; private set; }

        /// <summary>The whole way home, leg by leg, after the landing; stops at the first that fails.</summary>
        void FlyHome()
        {
            if (FlyLunarAscent() && DeployedForCoast() && FlyCircularisation() && FlyTei() && FlyCorrection("MCC-1", 15 * 3600.0, false) && FlyCorrection("MCC-2", 15 * 3600.0, true)
                && FlyCorrection("MCC-3", 3 * 3600.0, true))
            {
                FlyEntry();
            }
        }

        bool DeployedForCoast()
        {
            DeployForCoast();
            return true;
        }

        bool FlyLunarAscent()
        {
            LunarMissionLeg leg = Begin("lunar ascent", BudgetOf("lunar_ascent"));
            double liftOff = Sim.Universe.Time + SurfaceStay;
            WarpTo(liftOff - 120.0);
            StowAll();
            WarpTo(liftOff);
            LunarLiftOff = Sim.Universe.Time;
            Vector3d site = Vehicle.Position;
            Vector3d asymptote = Sim.PlaneRule.Asymptote(Moon, LunarLiftOff);
            Vector3d planned = Vector3d.Zero;
            double release = double.NaN;
            VehicleState descent = null;
            void Watch()
            {
                SurfaceAscentMemory memory = Vehicle.Program.SurfaceAscent;
                if (Vehicle.Program.Active == FlightProgramId.SurfaceAscent && memory.PlaneNormal.SqrMagnitude > 0)
                {
                    planned = memory.PlaneNormal;
                }

                descent = descent ?? Sim.Universe.Vehicles.Find(v => v.Id != Vehicle.Id && v.IndexOfPart(TestLv9.Lander) >= 0);
                if (descent != null)
                {
                    release = double.IsNaN(release) ? Sim.Universe.Time : release;
                    double gap = (Vehicle.Position - descent.Position).Magnitude;
                    ClosestAfterRelease = System.Math.Min(ClosestAfterRelease, gap);
                    if (double.IsNaN(SeparationAt3s) && Sim.Universe.Time - release >= 3.0)
                    {
                        SeparationAt3s = gap;
                    }
                }
            }

            ProgramOutcome outcome = RunProgram(FlightProgramId.SurfaceAscent, 0, out _, out _, 1800.0, Watch);
            ProgramReport report = Vehicle.Program.Report;
            AscentDeltaV = report.Value1;
            CircularisationPlanned = report.Value2;
            _circularisationNode = report.NodeId;
            leg.Planned = double.NaN;
            leg.Used = report.Value1;
            leg.Stage = "R";
            DescentStageSituation = descent?.Situation ?? Situation.Destroyed;
            double mu = TestBodies.MoonMu;
            InsertionPeriapsis = PeriapsisRadius(Vehicle.State, mu) - TestBodies.MoonRadius;
            InsertionApoapsis = ApoapsisRadius(Vehicle.State, mu) - TestBodies.MoonRadius;
            Vector3d normal = Vector3d.Cross(Vehicle.Position, Vehicle.Velocity).Normalized;
            PlaneError = Vector3d.Angle(normal, planned);
            Vector3d rule = Vector3d.Cross(site.Normalized, asymptote).Normalized;
            PlaneRuleError = System.Math.Min(Vector3d.Angle(planned, rule), Vector3d.Angle(planned, -rule));
            leg.Outcome = outcome.ToString();
            leg.Notes = $"lift-off {Elapsed(LunarLiftOff)}; release {release - LunarLiftOff:F2} s after engage, D {DescentStageSituation}, separation " +
                        $"{SeparationAt3s:F1} m at T+3 s (closest {ClosestAfterRelease:F2} m); orbit {InsertionApoapsis / 1000:F2} × {InsertionPeriapsis / 1000:F2} km, " +
                        $"plane {PlaneError / Degree:F3}° from the program's, the program's {PlaneRuleError / Degree:F3}° from r̂_site × v̂∞; Δv {AscentDeltaV:F1} m/s; " +
                        $"circularisation proposed {CircularisationPlanned:F2} m/s (node {_circularisationNode}); {Sim.Mass.Get(Vehicle).Mass / 1000:F3} t";
            return End(leg, outcome == ProgramOutcome.Completed && _circularisationNode > 0);
        }

        int _circularisationNode;
        double _nextEntryLog = double.NegativeInfinity;

        bool FlyCircularisation()
        {
            LunarMissionLeg leg = Begin("circularise", double.NaN);
            leg.Planned = CircularisationPlanned;
            ProgramOutcome outcome = FlyNode(_circularisationNode, out Vector3d sensed);
            leg.Used = sensed.Magnitude;
            leg.Stage = "R";
            leg.Outcome = ExecOutcome(leg, outcome);
            MassAfterCircularisation = Sim.Mass.Get(Vehicle).Mass;
            double mu = TestBodies.MoonMu;
            leg.Notes = $"orbit {(ApoapsisRadius(Vehicle.State, mu) - TestBodies.MoonRadius) / 1000:F2} × {(PeriapsisRadius(Vehicle.State, mu) - TestBodies.MoonRadius) / 1000:F2} km; " +
                        $"{MassAfterCircularisation / 1000:F3} t; ascent + circularisation {AscentDeltaV + leg.Used:F1} m/s";
            return End(leg, outcome == ProgramOutcome.Completed);
        }

        /// <summary>
        /// TEI as the game's planner proposes it (<see cref="ITransEarthPlanner"/>, 2.7 d, γ −6.5°), the first revolution whose predicted
        /// landing is in the ocean (UX §7.3: "+1 orbit" moves the splash ≈ 30° west), flown by EXEC.
        /// </summary>
        bool FlyTei()
        {
            LunarMissionLeg leg = Begin("TEI", BudgetOf("tei"));
            Sim.Targets.SetTarget(Vehicle.Id, PlanTarget.None);
            double now = Sim.Universe.Time, mu = TestBodies.MoonMu, r = Vehicle.Position.Magnitude;
            double period = MathD.TwoPi * System.Math.Sqrt(r * r * r / mu);
            ReturnProposal proposal = default;
            double budget = BudgetOf("tei");
            bool chosen = false;
            Log.AppendLine($"    the Moon {Sim.Ephemeris.StateRelativeTo(Moon, Earth, now).Position.Magnitude / 1000:F0} km from the Earth");
            // The player's search (UX §7.1/§7.3): the planning default return time first, longer ones while TEI is over its budget line;
            // revolutions later while the landing is on land.
            for (int t = 0; t < ReturnTimes.Length && !chosen; t++)
            {
                for (int k = 0; k < 4 && !chosen; k++)
                {
                    ReturnProposal trial = Sim.ReturnPlanner.Propose(Moon, Vehicle.State, now, now + Sim.ReturnSettings.ProposalLead + k * period, ReturnTimes[t]);
                    Log.AppendLine($"    TEI proposal {ReturnTimes[t] / TestBodies.Day:F1} d +{k} rev: {trial}");
                    if (!trial.Found || trial.DeltaV > budget || !LandingOf(Moon, Vehicle.State, now, trial, out GeodeticCoordinate landing, out SurfaceKind kind))
                    {
                        continue;
                    }

                    Log.AppendLine($"      landing {landing.Latitude / Degree:F2}, {landing.Longitude / Degree:F2}: {kind}");
                    proposal = trial;
                    PredictedLanding = landing;
                    PredictedKind = kind;
                    TeiRevolutionsWaited = k;
                    TeiReturnTime = ReturnTimes[t];
                    chosen = kind == SurfaceKind.Water;
                }
            }

            TeiProposal = proposal;
            PlannedGamma = proposal.FlightPathAngle;
            int node = Sim.PlanEditor.Add(Vehicle.Id, proposal.NodeTime).NodeId;
            Sim.PlanEditor.SetComponents(Vehicle.Id, node, proposal.Prograde, proposal.Normal, proposal.Radial);
            leg.Planned = proposal.DeltaV;
            double before = StagePropellant(TestLv9.Service3);
            ProgramOutcome outcome = FlyNode(node, out Vector3d sensed);
            leg.Used = sensed.Magnitude;
            leg.Stage = "R";
            leg.Outcome = ExecOutcome(leg, outcome);
            ReadEntry(out double gamma, out double ei);
            FlownGammaAfterTei = gamma;
            InterfaceTime = ei;
            if (Procedure.ReturnDeadBand > 0)
            {
                DeadBand(Procedure.ReturnDeadBand);
            }

            leg.Notes = $"proposal {proposal}; {TeiRevolutionsWaited} revolutions waited for an ocean landing ({PredictedKind} at {PredictedLanding.Latitude / Degree:F2}, " +
                        $"{PredictedLanding.Longitude / Degree:F2}); flown: γ_EI {gamma / Degree:F3}° at {Elapsed(ei)} ({(ei - Sim.Universe.Time) / 86400:F3} d); " +
                        $"R used {(before - StagePropellant(TestLv9.Service3)) / 1000:F3} t";
            return End(leg, outcome == ProgramOutcome.Completed && chosen);
        }

        /// <summary>A return correction at <paramref name="offset"/> after TEI (or before the interface, <paramref name="beforeInterface"/>), as Core proposes it.</summary>
        bool FlyCorrection(string name, double offset, bool beforeInterface)
        {
            LunarMissionLeg leg = Begin(name, double.NaN);
            ReadEntry(out double gammaBefore, out double ei);
            double at = beforeInterface ? ei - offset : Leg("TEI").End + offset;
            if (beforeInterface && Procedure.JettisonLead > offset)
            {
                // Failure case 2: the return stage is to be gone before this correction — nothing left to fly it with.
                leg.Outcome = "not flown (the return stage is jettisoned first)";
                return End(leg, true);
            }

            ReturnProposal proposal = Sim.ReturnPlanner.Correct(Vehicle.ReferenceBody, Vehicle.State, Sim.Universe.Time, at);
            leg.Planned = proposal.DeltaV;
            leg.Stage = "R";
            if (!proposal.Found || proposal.DeltaV < SmallestCorrection)
            {
                WarpTo(at);
                ReadEntry(out double gammaNow, out _);
                leg.Used = 0;
                leg.Outcome = proposal.Found ? "not flown (below the smallest correction)" : "no proposal";
                leg.Notes = $"{proposal}; γ_EI {gammaBefore / Degree:F3}° → {gammaNow / Degree:F3}°";
                return End(leg, true);
            }

            int node = Sim.PlanEditor.Add(Vehicle.Id, at).NodeId;
            Sim.PlanEditor.SetComponents(Vehicle.Id, node, proposal.Prograde, proposal.Normal, proposal.Radial);
            ProgramOutcome outcome = FlyNode(node, out Vector3d sensed);
            leg.Used = sensed.Magnitude;
            CorrectionsTotal += sensed.Magnitude;
            leg.Outcome = ExecOutcome(leg, outcome);
            ReadEntry(out double gammaAfter, out double eiAfter);
            InterfaceTime = eiAfter;
            leg.Notes = $"{proposal}; γ_EI {gammaBefore / Degree:F3}° → {gammaAfter / Degree:F3}° (EI at {Elapsed(eiAfter)})";
            return End(leg, outcome == ProgramOutcome.Completed);
        }

        /// <summary>
        /// ENTRY at EI − 20 min; SPACE at EI − 15 min (the return stage's jettison, the pilot's); then the program to splashdown.
        /// </summary>
        void FlyEntry()
        {
            LunarMissionLeg leg = Begin("entry", BudgetOf("entry"));
            ReadEntry(out double gamma, out double ei);
            GammaBeforeEntry = gamma;
            InterfaceTime = ei;
            ReturnRemaining = StagePropellant(TestLv9.Service3);
            ReturnUsed = ReturnLoaded - ReturnRemaining;
            bool jettisoned = false, crossed = false;
            double jettisonLead = Procedure.JettisonLead;
            if (jettisonLead > EntryEngageLead)
            {
                // Separating early (failure case 2): the pilot drops the return stage long before ENTRY is engaged.
                WarpTo(ei - jettisonLead);
                Amounts(AtJettison);
                PressToDrop();
                jettisoned = true;
                Frames(30, 1);
            }

            WarpTo(ei - EntryEngageLead);
            double interfaceRadius = TestBodies.EarthRadius + EntryMission.InterfaceAltitude;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            void Watch()
            {
                if (!jettisoned && Sim.Universe.Time >= ei - jettisonLead)
                {
                    Amounts(AtJettison);
                    // The return stage still holds its reserve: the first press arms, the second drops it (gate B1).
                    PressToDrop();
                    jettisoned = true;
                }

                if (!crossed && Vehicle.ReferenceBody == Earth && Vehicle.Position.Magnitude <= interfaceRadius)
                {
                    crossed = true;
                    MeasuredInterfaceGamma = System.Math.Asin(Vector3d.Dot(Vehicle.Position.Normalized, Vehicle.Velocity.Normalized));
                }

                if (Vehicle.Program.Active == FlightProgramId.Entry)
                {
                    EntryMemory memory = Vehicle.Program.Entry;
                    EntryTarget = new GeodeticCoordinate(memory.TargetLatitude, memory.TargetLongitude, 0);
                    Reversals = memory.Reversals;
                    EntryPredictions = memory.Predictions;
                    if (memory.Phase >= ProgramPhase.EntryCapture && memory.Phase <= ProgramPhase.EntryFinal && Sim.Universe.Time >= _nextEntryLog)
                    {
                        _nextEntryLog = Sim.Universe.Time + 10.0;
                        Sim.EntryReadouts.TryGet(Vehicle.Id, out EntryReadout readout);
                        double altitude = Vehicle.Position.Magnitude - TestBodies.EarthRadius;
                        Log.AppendLine($"      EI {Sim.Universe.Time - ei:+0;−0} s {memory.Phase} h {altitude / 1000:F1} km v {Vehicle.Velocity.Magnitude:F0} " +
                                       $"g {readout.SensedAcceleration / PhysicalConstants.StandardGravity:F2} σ0 {memory.BankMagnitude / Degree:F1} cmd {memory.BankCommand / Degree:F1} " +
                                       $"bank {readout.Bank / Degree:F1} α {readout.AngleOfAttack / Degree:F1} L/D {memory.LiftToDrag:F3} β {memory.BallisticCoefficient:F0} " +
                                       $"go {memory.RangeToGo / 1000:F1} pred {memory.PredictedRange / 1000:F1} xr {memory.Crossrange / 1000:F2} km peak {memory.PredictedPeakAcceleration / PhysicalConstants.StandardGravity:F2} g; RCS {Rcs(TestLv9.Capsule1):F1} kg, w {Vehicle.AngularVelocity.Magnitude / Degree:F2}°/s");
                    }
                }
            }

            EntryOutcome = RunProgram(FlightProgramId.Entry, 0, out _, out _, 3 * 3600.0, Watch);
            EntrySolveSeconds = watch.Elapsed.TotalSeconds;
            EntryMiss = Vehicle.Program.Report.Value1;
            EntryRecord record = Vehicle.Entry;
            PeakG = record.PeakAcceleration / PhysicalConstants.StandardGravity;
            PeakFlux = record.PeakFlux;
            HeatLoad = record.HeatLoad;
            PeakConvectiveFlux = record.PeakConvectiveFlux;
            PeakRadiativeFlux = record.PeakRadiativeFlux;
            RadiativeHeatLoad = record.RadiativeHeatLoad;
            AblatorUsed = Shield()?.AblatorUsed ?? double.NaN;
            Sim.Touchdowns.TryGetLastTouchdown(Vehicle.Id, out TouchdownReport splash);
            Splash = splash;
            if (Vehicle.Situation == Situation.Splashed || Vehicle.Situation == Situation.Landed)
            {
                Recover();
            }

            leg.Used = 0;
            leg.Stage = "capsule";
            leg.Outcome = EntryOutcome.ToString();
            leg.Notes = $"γ_EI planned {GammaBeforeEntry / Degree:F3}°, measured {MeasuredInterfaceGamma / Degree:F3}°; peak {PeakG:F2} g, flux {PeakFlux / 1e6:F3} MW/m², " +
                        $"(convective {PeakConvectiveFlux / 1e6:F3}, radiative {PeakRadiativeFlux / 1e6:F3}), load {HeatLoad / 1e7:F2} kJ/cm² (radiative {RadiativeHeatLoad / 1e7:F2}), ablator {AblatorUsed:F1} kg; target {EntryTarget.Latitude / Degree:F2}, {EntryTarget.Longitude / Degree:F2}, miss " +
                        $"{EntryMiss / 1000:F2} km; reversals {Reversals}; {EntryPredictions} predictions; splash " +
                        (splash == null ? "none" : $"{splash.Surface} {splash.Outcome} {splash.SinkRate:F2} m/s at {splash.Location.Latitude / Degree:F2}, {splash.Location.Longitude / Degree:F2}") +
                        $"; {Vehicle.Situation}";
            End(leg, EntryOutcome == ProgramOutcome.Completed);
        }

        /// <summary>
        /// EXEC on plan node <paramref name="node"/>: engaged <see cref="OrientLead"/> before its ignition, flown to its end; the node then
        /// leaves the plan if EXEC left it there (a residual over the done limit — the pilot deletes a flown node).
        /// </summary>
        ProgramOutcome FlyNode(int node, out Vector3d sensed)
        {
            WarpTo(Sim.BurnTiming.IgnitionTime(Vehicle.Id, Vehicle.FlightPlan.IndexOf(node)) - OrientLead);
            // The return stage's burns peak at 1.3–1.4 g: the wings (0.5 g) and the antenna (1 g) stowed for each (brief §8), out again after.
            StowAll();
            ProgramOutcome outcome = RunProgram(FlightProgramId.Execute, node, out sensed, out _, 3 * 3600.0);
            DeployForCoast();
            if (Vehicle.FlightPlan.IndexOf(node) >= 0)
            {
                Sim.PlanEditor.Delete(Vehicle.Id, node);
            }

            return outcome;
        }

        /// <summary>The landing point and its surface for the coast through <paramref name="proposal"/>'s burn (the entry read-out's nominal range).</summary>
        bool LandingOf(BodyId body, StateVector state, double time, in ReturnProposal proposal, out GeodeticCoordinate landing, out SurfaceKind kind)
        {
            var node = new ManoeuvreNode(1, proposal.NodeTime, proposal.FrameBody, proposal.Prograde, proposal.Normal, proposal.Radial);
            Sim.Predictor.Predict(new PredictionRequest(body, state, time, 5, 6 * TestBodies.Day, Earth, PredictionPrecision.Fine), new[] { node }, _prediction);
            Sim.EntryPredictor.Predict(_prediction, _entryRead);
            landing = _entryRead.LandingPoint;
            kind = _entryRead.LandingKind;
            return _entryRead.HasEntry && _entryRead.HasLandingPoint;
        }

        /// <summary>The entry on the current path (no plan): γ_EI and the interface time.</summary>
        void ReadEntry(out double gamma, out double interfaceTime)
        {
            Sim.Predictor.Predict(new PredictionRequest(Vehicle.ReferenceBody, Vehicle.State, Sim.Universe.Time, 5, 6 * TestBodies.Day, Earth, PredictionPrecision.Fine),
                System.Array.Empty<ManoeuvreNode>(), _prediction);
            Sim.EntryPredictor.Predict(_prediction, _entryRead);
            gamma = _entryRead.HasEntry ? _entryRead.FlightPathAngle : double.NaN;
            interfaceTime = _entryRead.HasEntry ? _entryRead.InterfaceTime : double.NaN;
            if (_entryRead.HasLandingPoint)
            {
                PredictedLanding = _entryRead.LandingPoint;
                PredictedKind = _entryRead.LandingKind;
            }
        }

        HeatShieldModuleState Shield()
        {
            int i = Vehicle.IndexOfPart(TestLv9.HeatShield);
            if (i < 0)
            {
                return null;
            }

            foreach (IPartModuleState module in Vehicle.Parts[i].Modules)
            {
                if (module is HeatShieldModuleState state)
                {
                    return state;
                }
            }

            return null;
        }
    }
}

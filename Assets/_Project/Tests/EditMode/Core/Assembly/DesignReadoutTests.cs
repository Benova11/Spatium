using System.Collections.Generic;
using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Assembly;
using Spatium.Core.Atmosphere;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;
using P = Spatium.Tests.EditMode.Core.AssemblyModel.AssemblyTestParts;
using V = Spatium.Tests.EditMode.Core.Support.TestVehicles;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>
    /// The engineering read-outs: the same numbers the flight computes, conditions, centres against hand calculations and
    /// slender-body theory, predicted loads against the structural model run on a flown vehicle, the Δv budget.
    /// </summary>
    public sealed class DesignReadoutTests
    {
        const double Relative = 1e-9;
        const double G0 = PhysicalConstants.StandardGravity;

        [Test]
        public void Lv1_StageFigures_EqualTheFlightStageStackAndTelemetry()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            rig.Editor.SetAllStageConditions(StageCondition.Vacuum(TestBodies.Earth));
            StagePerformance design = rig.Performance.Evaluate(rig.Editor.Design);

            TestSimulation sim = TestSimulation.Earth();
            VehicleState flown = sim.SpawnOnPad(V.Lv1(), V.Cape);
            var flight = new StageSummary[8];
            int count = sim.Stages.Compute(flown.Id, flight);

            Assert.That(count, Is.EqualTo(2));
            for (int k = 0; k < count; k++)
            {
                StageReadout stage = design.Stages[flight[k].Activation];
                Assert.That(stage.IsPropulsive, Is.True);
                Assert.That(stage.DeltaV, Is.EqualTo(flight[k].DeltaV).Within(Relative).Percent);
                Assert.That(stage.BurnTime, Is.EqualTo(flight[k].BurnTime).Within(Relative).Percent);
                Assert.That(stage.MassAtIgnition, Is.EqualTo(flight[k].MassAtIgnition).Within(Relative).Percent);
                double g = TestBodies.EarthMu / (TestBodies.EarthRadius * TestBodies.EarthRadius);
                Assert.That(stage.TwrIgnition, Is.EqualTo(flight[k].Thrust / (flight[k].MassAtIgnition * g)).Within(Relative).Percent);
            }

            // The flight's telemetry once S1 lights on the pad (nothing burned yet): stage Δv and full thrust.
            sim.Staging.ActivateNextStage(sim.Universe, flown);
            sim.Telemetry.TryGet(flown.Id, out VehicleTelemetrySnapshot telemetry);
            Assert.That(design.Stages[0].DeltaV, Is.EqualTo(telemetry.StageDeltaV).Within(Relative).Percent);
            Assert.That(design.Stages[0].Thrust, Is.EqualTo(telemetry.MaxThrust).Within(Relative).Percent);
            Assert.That(design.Stages[0].BurnTime, Is.EqualTo(telemetry.BurnTimeRemaining).Within(Relative).Percent);
        }

        [Test]
        public void SeaLevelCondition_ScalesDeltaVAndTwr_ByTheIspRatio()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            rig.Editor.SetAllStageConditions(StageCondition.Vacuum(TestBodies.Earth));
            StageReadout vacuum = rig.Performance.Evaluate(rig.Editor.Design).Stages[0];
            rig.Editor.SetAllStageConditions(StageCondition.Surface(TestBodies.Earth));
            StageReadout seaLevel = rig.Performance.Evaluate(rig.Editor.Design).Stages[0];

            Assert.That(seaLevel.Condition.AmbientPressure, Is.EqualTo(PhysicalConstants.StandardSeaLevelPressure).Within(1e-6));
            double ratio = V.Lv1BoosterIspSl / V.Lv1BoosterIspVac;
            Assert.That(seaLevel.DeltaV / vacuum.DeltaV, Is.EqualTo(ratio).Within(1e-12));
            Assert.That(seaLevel.TwrIgnition / vacuum.TwrIgnition, Is.EqualTo(ratio).Within(1e-12));
            Assert.That(seaLevel.BurnTime, Is.EqualTo(vacuum.BurnTime).Within(1e-9), "mass flow does not depend on pressure");
        }

        [Test]
        public void ThrustLimit_StretchesTheBurn_AndKeepsVacuumDeltaV()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            rig.Editor.SetAllStageConditions(StageCondition.Vacuum(TestBodies.Earth));
            StageReadout full = rig.Performance.Evaluate(rig.Editor.Design).Stages[3];
            rig.Editor.SetThrustLimit(V.Lv1UpperEngine, 0.5, EditScope.ThisPart);
            StageReadout limited = rig.Performance.Evaluate(rig.Editor.Design).Stages[3];

            Assert.That(limited.BurnTime, Is.EqualTo(2 * full.BurnTime).Within(1e-9).Percent);
            Assert.That(limited.Thrust, Is.EqualTo(0.5 * full.Thrust).Within(1e-9).Percent);
            Assert.That(limited.DeltaV, Is.EqualTo(full.DeltaV).Within(1e-9).Percent);
        }

        [Test]
        public void CentreOfMass_OfATwoPartStack_IsTheHandCalculation()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.CylinderA);
            rig.Editor.AddPart(P.CylinderB, "stack_top", new AttachTarget(0, "stack_bottom"), 1);

            CentresReadout centres = rig.Analysis.Analyse(rig.Editor.Design, MissionTargetDefinition.None).Centres;

            // A: CoM offset +0.3 m at its origin (0). B: top node 2 m above its centre on A's bottom node (−1 m): centre −3 m.
            double expected = (P.CylinderAMass * 0.3 + P.CylinderBMass * -3.0) / (P.CylinderAMass + P.CylinderBMass);
            Assert.That(centres.ComWet.Z, Is.EqualTo(expected).Within(1e-12));
            Assert.That(centres.ComDry.Z, Is.EqualTo(expected).Within(1e-12));
        }

        [Test]
        public void CentreOfPressure_OfAConeCylinder_IsTheSlenderBodyValue()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Nose);
            rig.Editor.AddPart(P.Body, "stack_top", new AttachTarget(0, "stack_bottom"), 1);

            CentresReadout centres = rig.Analysis.Analyse(rig.Editor.Design, MissionTargetDefinition.None).Centres;

            // Slender-body theory: a cone's normal force acts at its area centroid, 2/3 of the nose length behind the tip;
            // the cylinder behind it (no area growth) adds none. Tip at +1 m, nose length 2 calibres × 1 m.
            double tip = 0.5 * P.NoseLength, noseLength = P.NoseCalibres * 2 * P.NoseRadius;
            Assert.That(centres.HasCentreOfPressure, Is.True);
            Assert.That(centres.CentreOfPressure.Z, Is.EqualTo(tip - 2.0 / 3.0 * noseLength).Within(1e-9));
            Assert.That(centres.CopMargin, Is.LessThan(0), "a bare rocket's CoP is ahead of its CoM");
        }

        [Test]
        public void Lv1_MaxQBending_EqualsTheStructuralModelOnAFlownVehicle()
        {
            var rig = new AssemblyRig();
            VehicleDesign design = rig.Lv1();
            DesignReadout readout = rig.Analysis.Analyse(design, MissionTargetDefinition.None);
            int maxQ = IndexOf(readout.LoadCases, LoadCaseKind.MaxQ);
            ConnectionPrediction predicted = Connection(readout, V.Lv1Interstage);
            MaxQState trim = rig.MaxQ.Solve(rig.Builder.Instantiate(rig.Builder.Build(design)), rig.Builder.Build(design).GeometryVersion, 0);

            // The flown vehicle: built by the factory, flying, S1 lit at full throttle with that gimbal, the flight's own
            // propulsion and aerodynamics phases at the max-Q air (another speed of sound: only q, M and α matter).
            TestSimulation sim = TestSimulation.FreeSpace();
            VehicleState flown = sim.SpawnFlying(V.Lv1());
            flown.Commands.Throttle = 1;
            foreach (PartState part in flown.Parts)
            {
                foreach (IPartModuleState module in part.Modules)
                {
                    if (module is EngineModuleState engine && part.DefinitionId == "engine_booster")
                    {
                        engine.Ignited = true;
                        engine.Ignitions = 1;
                        engine.Throttle = 1;
                        engine.GimbalY = trim.Trim;
                    }
                }
            }

            ReferenceLoadCases cases = ReferenceLoadCases.Default;
            AeroCase flow = cases.MaxQ;
            const double soundSpeed = 300.0;
            double speed = flow.Mach * soundSpeed;
            var conditions = new ReferenceFlightConditions();
            conditions.Set(new FlightConditions(0, new AtmosphereSample(2 * flow.DynamicPressure / (speed * speed), cases.PressureOf(flow), 224, soundSpeed),
                new Vector3d(speed * System.Math.Sin(flow.AngleOfAttack), 0, speed * System.Math.Cos(flow.AngleOfAttack)), speed, flow.Mach, flow.DynamicPressure, flow.AngleOfAttack));
            var step = new StepContext(0, 1e-12, sim.Universe.StepCount);
            new PropulsionPhase(sim.Parts, sim.Mass, sim.Topology, sim.Propellant, new ConstantAmbient(cases.PressureOf(flow)), sim.Events, sim.Recentring).Step(sim.Universe, step);
            new AerodynamicsPhase(sim.Parts, sim.Mass, sim.Shadowing, conditions, new HeatShieldWake(sim.Parts)).Step(sim.Universe, step);
            var loads = new StructuralLoads();
            sim.StructuralModel.Evaluate(flown, step, loads);

            ConnectionLoad flownLoad = default;
            foreach (ConnectionLoad load in loads)
            {
                if (load.ChildPartInstanceId == V.Lv1Interstage)
                {
                    flownLoad = load;
                }
            }

            ConnectionLoad predictedLoad = predicted.PerCase[maxQ];
            Assert.That(flownLoad.Bending, Is.GreaterThan(1e5), "max-Q bends the interstage");
            Assert.That(predictedLoad.Bending, Is.EqualTo(flownLoad.Bending).Within(1e-6).Percent);
            Assert.That(predictedLoad.Axial, Is.EqualTo(flownLoad.Axial).Within(1e-6).Percent);
            Assert.That(predictedLoad.Shear, Is.EqualTo(flownLoad.Shear).Within(1e-6).Percent);
        }

        [Test]
        public void Lv1_PadCase_CarriesTheWeightAboveEachJoint()
        {
            var rig = new AssemblyRig();
            DesignReadout readout = rig.Analysis.Analyse(rig.Lv1(), MissionTargetDefinition.None);
            ConnectionLoad interstage = Connection(readout, V.Lv1Interstage).PerCase[IndexOf(readout.LoadCases, LoadCaseKind.Pad)];

            // The clamps on the mount hold LV-1: the interstage (child of the upper tank) carries everything above it in
            // compression at 1 g — adapter, payload, fairing, upper tank and propellant, vacuum engine.
            double above = V.Lv1AdapterDry + V.Lv1Payload + V.Lv1FairingDry + 4000 + V.Lv1UpperPropellant + 550 + TestSystems.S3Rcs; // M6: + the upper tank's 150 kg MMH/NTO
            Assert.That(interstage.Axial, Is.EqualTo(above * PhysicalConstants.StandardGravity).Within(1e-9).Percent);
        }

        /// <summary>
        /// S1's burnout at full thrust would be 7.6 g; the ascent program holds 4 g, so the case is evaluated there: the
        /// interstage carries everything above it at 4 g0. Full thrust would take it over its design limit; with no tank
        /// pressure on that joint the load is proportional to the acceleration, so the design limit is reached at
        /// 4 g / (design utilisation at 4 g).
        /// </summary>
        [Test]
        public void Lv1_S1Burnout_IsEvaluatedAtTheAscentProgramsAccelerationLimit()
        {
            var rig = new AssemblyRig();
            DesignReadout readout = rig.Analysis.Analyse(rig.Lv1(), MissionTargetDefinition.None);
            int burnout = -1;
            for (int c = 0; c < readout.LoadCases.Count && burnout < 0; c++)
            {
                burnout = readout.LoadCases[c].Kind == LoadCaseKind.StageBurnout && readout.LoadCases[c].StageIndex == 0 ? c : -1;
            }

            LoadCase loadCase = readout.LoadCases[burnout];
            Assert.That(loadCase.IsAccelerationLimited, Is.True);
            Assert.That(loadCase.Acceleration, Is.EqualTo(4 * G0).Within(1e-9).Percent);

            ConnectionPrediction interstage = Connection(readout, V.Lv1Interstage);
            double above = V.Lv1AdapterDry + V.Lv1Payload + V.Lv1FairingDry + 4000 + V.Lv1UpperPropellant + 550 + TestSystems.S3Rcs; // M6: + the upper tank's 150 kg MMH/NTO
            Assert.That(interstage.PerCase[burnout].Axial, Is.EqualTo(above * 4 * G0).Within(1e-6).Percent);

            AccelerationHeadroom headroom = interstage.Headroom;
            Assert.That(headroom.IsSet, Is.True, "full thrust would exceed the design limit");
            Assert.That(headroom.StageIndex, Is.EqualTo(0));
            Assert.That(headroom.FullThrustAcceleration, Is.GreaterThan(7 * G0));
            Assert.That(headroom.AccelerationAtDesignLimit, Is.EqualTo(4 * G0 / interstage.PerCase[burnout].DesignLimitUtilisation).Within(1e-6).Percent);
        }

        // Flown to 200 × 200 km on their programs, LongRun telemetry (tools/sim/core-test.sh --filter "TestCategory=LongRun"):
        // MissionRunTests.LV1_flies_through_max_Q… and Lv9MissionTests.LV9_flies_its_program_to_a_200_km_parking_orbit.
        const double Lv1FlownBackPressure = 69, Lv1FlownMassInOrbit = 22230;   // 1.18 t of upper-stage propellant left (S4 T10)
        const double Lv9FlownBackPressure = 55, Lv9FlownMassInOrbit = 373200;  // second stage finishes the insertion (kick 3.8°, 106 m/s left), third full

        /// <summary>
        /// The ascent leg: √(μ/(R+h)) − ω·R·cos φ·sin A, with the test Earth (Cape 28.5° N, due east, 200 km): 7,784.3 − 408.7 m/s,
        /// plus the loss 2,300/ψ₀ − 120 m/s, which passes through the two stock vehicles as flown (LV-1 ψ₀ 1.44 → 1,478; LV-9
        /// 1.32 → 1,623 m/s; T10 astrodynamics review) and gives no number below ψ₀ 1.1.
        /// </summary>
        [Test]
        public void Ascent_requirement_is_circular_speed_less_the_rotation_credit_plus_the_lift_off_loss()
        {
            var rig = new AssemblyRig();
            double circular = System.Math.Sqrt(TestBodies.EarthMu / (TestBodies.EarthRadius + 200000));
            double rotation = 2 * System.Math.PI * TestBodies.EarthRadius / rig.Bodies.Get(TestBodies.Earth).SiderealRotationPeriod
                              * System.Math.Cos(V.Cape.Location.Latitude);
            Assert.That(circular, Is.EqualTo(7784.3).Within(0.1));
            Assert.That(rotation, Is.EqualTo(408.7).Within(0.2));
            Assert.That(rig.Targets.AscentToOrbit, Is.EqualTo(circular - rotation).Within(1e-6));
            AscentLossModel loss = rig.Targets.AscentLoss;
            Assert.That(loss.Loss(1.44), Is.EqualTo(1478).Within(5), "LV-1 as flown");
            Assert.That(loss.Loss(1.32), Is.EqualTo(1623).Within(5), "LV-9 as flown");
            Assert.That(loss.Covers(1.05), Is.False, "below ψ₀ 1.1 the estimate gives no number");
        }

        /// <summary>
        /// What the hall estimates against what flies: the stages fired on the pad lose their back-pressure along the reference
        /// ascent (flown: LV-1 69, LV-9 54 m/s; within 10 m/s), the fairing and the shroud go early in the upper burn, and the
        /// margin over the ascent leg left in the stages that fly it matches the propellant left in orbit (LV-1 ≈ 194 m/s, LV-9
        /// ≈ 106 m/s, the third stage untouched) within 100 m/s — the spread of the loss allowance between the two vehicles.
        /// </summary>
        [Test]
        public void Ascent_estimate_agrees_with_the_flown_LV1_and_LV9()
        {
            var lv1 = new AssemblyRig();
            AssertAgainstFlight("LV-1", lv1, lv1.Lv1(), Lv1FlownBackPressure, Lv1FlownMassInOrbit);
            var lv9 = new AssemblyRig(TestLv9.Catalog());
            AssertAgainstFlight("LV-9", lv9, lv9.Converter.FromBlueprint(TestLv9.Lv9(TestLv9.Catalog())), Lv9FlownBackPressure, Lv9FlownMassInOrbit);
        }

        static void AssertAgainstFlight(string name, AssemblyRig rig, VehicleDesign design, double flownBackPressure, double flownMassInOrbit)
        {
            DesignReadout readout = rig.Analysis.Analyse(design, rig.Targets.LowOrbit);
            StageReadout first = readout.Performance.Stages[0];
            Assert.That(first.Condition.EffectiveKind, Is.EqualTo(StageConditionKind.Ascent), name + ": S1 auto on the pad flies the ascent");
            double backPressure = first.DeltaVVacuum - first.DeltaV;
            LegCoverage ascent = readout.Budget.Legs[0];
            Assert.That(ascent.Shortfall, Is.EqualTo(0), name + " reaches the orbit");
            StageShare last = ascent.CoveredBy[ascent.CoveredBy.Count - 1];
            StageReadout insertion = readout.Performance.Stages[last.StageIndex];
            double estimated = insertion.DeltaV - last.DeltaV;
            double exhaust = insertion.DeltaVVacuum / System.Math.Log(insertion.MassAtIgnition / insertion.MassAtBurnout);
            double flown = exhaust * System.Math.Log(flownMassInOrbit / insertion.MassAtBurnout);
            TestContext.WriteLine($"{name}: lift-off TWR {readout.Performance.LiftOffTwr:F3}, ascent leg {ascent.DeltaV:F0} m/s; back-pressure {backPressure:F0} (flown {flownBackPressure:F0}) m/s; ascent covered by " +
                                  $"{ascent.CoveredBy.Count} stages, margin left in S{last.StageIndex + 1} {estimated:F0} m/s (flown {flown:F0})");
            Assert.That(backPressure, Is.EqualTo(flownBackPressure).Within(10), name + " back-pressure loss");
            Assert.That(ascent.CoveredBy.Count, Is.EqualTo(2), name + ": the first two propulsive stages fly the ascent");
            Assert.That(estimated, Is.EqualTo(flown).Within(100), name + " margin over the ascent");
        }

        /// <summary>
        /// The burnout states the CoM track and the load cases use are the stage stack's own burn: each one's mass is the
        /// stack's mass at burnout — for LV-1, and with the upper engine moved into the first stage (one stage burning from two
        /// sections at once).
        /// </summary>
        [Test]
        public void BurnoutStates_WeighWhatTheStageStackSays()
        {
            var rig = new AssemblyRig();
            rig.Editor.Load(rig.Lv1());
            AssertBurnoutParity(rig, rig.Editor.Design, 2);

            Assert.That(rig.Editor.MoveToStage(TestVehicles.Lv1UpperEngine, 0, EditScope.ThisPart).IsApplied, Is.True);
            AssertBurnoutParity(rig, rig.Editor.Design, 1);
        }

        static void AssertBurnoutParity(AssemblyRig rig, VehicleDesign design, int propulsiveStages)
        {
            StagePerformance performance = rig.Performance.Evaluate(design);
            DesignVehicle vehicle = rig.Builder.Build(design);
            int checkedStages = 0;
            for (int s = 0; s < performance.Stages.Count; s++)
            {
                if (!performance.Stages[s].IsPropulsive)
                {
                    continue;
                }

                double burnout = rig.Mass.Get(rig.Burnouts.AtBurnout(vehicle, s)).Mass;
                Assert.That(burnout, Is.EqualTo(performance.Stages[s].MassAtBurnout).Within(1e-9).Percent, "stage " + s);
                Assert.That(performance.Stages[s].MassAtBurnout, Is.LessThan(performance.Stages[s].MassAtIgnition), "stage " + s + " burns something");
                checkedStages++;
            }

            Assert.That(checkedStages, Is.EqualTo(propulsiveStages));
        }

        [Test]
        public void Preview_GivesTheMassAndTheAffectedStagesFiguresWithoutEditing()
        {
            var rig = new AssemblyRig();
            rig.Editor.AddRoot(P.Pod);
            rig.Editor.AddPart(P.Tank, "stack_top", new AttachTarget(0, "stack_bottom"), 1);
            rig.Editor.AddPart(P.Engine, "stack_top", new AttachTarget(1, "stack_bottom"), 1);
            // At sea level throughout (the ascent's back-pressure integral has no closed form to check against).
            rig.Editor.SetAllStageConditions(StageCondition.Surface(TestBodies.Earth));
            VehicleDesign before = rig.Editor.Design;

            PlacementPreview preview = rig.Preview.Preview(before, DesignPlacement.Part(P.Leg, "radial_0", new AttachTarget(1, "radial_0"), 2, 0));

            Assert.That(rig.Editor.Design, Is.SameAs(before));
            Assert.That(preview.Check.IsOk, Is.True);
            Assert.That(preview.DeltaMass, Is.EqualTo(2 * 50).Within(1e-9));
            Assert.That(preview.AffectedStage, Is.EqualTo(0));
            // Rocket equation at the same propellant, 100 kg heavier: Δv = v_e ln((m0 + 100)/(m1 + 100)).
            double m0 = P.PodMass + P.TankDry + P.TankLox + P.TankRp1 + P.EngineMass, m1 = m0 - P.TankLox - P.TankRp1;
            double ve = P.EngineIspSl * G0;
            Assert.That(preview.DeltaVBefore, Is.EqualTo(ve * System.Math.Log(m0 / m1)).Within(1e-9).Percent);
            Assert.That(preview.DeltaVAfter, Is.EqualTo(ve * System.Math.Log((m0 + 100) / (m1 + 100))).Within(1e-9).Percent);
            Assert.That(preview.TwrAfter / preview.TwrBefore, Is.EqualTo(m0 / (m0 + 100)).Within(1e-12));
        }

        /// <summary>
        /// The cost of the read-outs on a vehicle at the part limit, warm (JIT and caches primed by one analysis first): a geometry
        /// change (geometry, aerodynamics, loads redone), a tweakable change, and the stage figures alone. The budgets are
        /// generous ceilings (about 5× a 2024 laptop in a Debug build) that catch an accidental quadratic, not a tuning target;
        /// UX §13 asks for ≤ 100 ms or a "computing" dim.
        /// </summary>
        [Test]
        public void Analysis_Of300Parts_StaysWithinItsBudget()
        {
            var rig = new AssemblyRig();
            VehicleDesignEditor editor = rig.Editor;
            editor.AddRoot(P.Pod);
            int last = 0, leg = -1;
            for (int i = 0; i < 148; i++)
            {
                last = editor.AddPart(P.Tank, "stack_top", new AttachTarget(last, "stack_bottom"), 1).AffectedInstanceIds[0];
                leg = editor.AddPart(P.Leg, "radial_0", new AttachTarget(last, "radial_0"), 1).AffectedInstanceIds[0];
            }

            last = editor.AddPart(P.Strut, "stack_top", new AttachTarget(last, "stack_bottom"), 1).AffectedInstanceIds[0];
            last = editor.AddPart(P.Strut, "stack_top", new AttachTarget(last, "stack_bottom"), 1).AffectedInstanceIds[0];
            editor.AddPart(P.Engine, "stack_top", new AttachTarget(last, "stack_bottom"), 1);
            Assert.That(editor.Design.ConnectedPartCount, Is.EqualTo(rig.Settings.PartLimit));
            rig.Analysis.Analyse(editor.Design, rig.Targets.LowOrbit);

            const int runs = 5;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < runs; i++)
            {
                editor.Rotate(leg, 1, EditScope.ThisPart);
                rig.Analysis.Analyse(editor.Design, rig.Targets.LowOrbit);
            }

            double geometryChange = clock.Elapsed.TotalMilliseconds / runs;
            clock.Restart();
            for (int i = 0; i < runs; i++)
            {
                editor.SetFill(1, TestParts.Lox, 0.5 + 0.01 * i, EditScope.ThisPart);
                rig.Analysis.Analyse(editor.Design, rig.Targets.LowOrbit);
            }

            double tweak = clock.Elapsed.TotalMilliseconds / runs;
            clock.Restart();
            for (int i = 0; i < runs; i++)
            {
                editor.SetFill(1, TestParts.Lox, 0.4 + 0.01 * i, EditScope.ThisPart);
                rig.Performance.Evaluate(editor.Design);
            }

            double stagesOnly = clock.Elapsed.TotalMilliseconds / runs;
            TestContext.Progress.WriteLine($"[assembly] 300-part analysis, warm: after a geometry change {geometryChange:F1} ms; " +
                                           $"after a tweakable change {tweak:F1} ms; stage figures alone {stagesOnly:F1} ms.");
            Assert.That(geometryChange, Is.LessThan(500), "a geometry change re-analyses a 300-part vehicle in well under half a second");
            Assert.That(tweak, Is.LessThan(150), "a tweakable change stays near UX §13's 100 ms");
            Assert.That(stagesOnly, Is.LessThan(50), "the ghost's stage figures stay cheap");
        }

        static int IndexOf(IReadOnlyList<LoadCase> cases, LoadCaseKind kind)
        {
            for (int i = 0; i < cases.Count; i++)
            {
                if (cases[i].Kind == kind)
                {
                    return i;
                }
            }

            Assert.Fail("No " + kind + " case.");
            return -1;
        }

        static ConnectionPrediction Connection(DesignReadout readout, int child)
        {
            foreach (ConnectionPrediction connection in readout.Connections)
            {
                if (connection.ChildInstanceId == child)
                {
                    return connection;
                }
            }

            Assert.Fail("No connection " + child);
            return null;
        }
    }
}

using NUnit.Framework;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Atmosphere;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.AssemblyModel;
using Spatium.Tests.EditMode.Core.Support;
using Spatium.Tests.EditMode.Core.Vehicles;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The fast loop flies a hand copy of LV-1 (<see cref="TestVehicles.Lv1"/>); this catches the copy drifting from the
    /// shipping assets: same total mass, stage count and centre of mass; part by part the same dry mass, size, propellant
    /// and engine figures, aerodynamic data (face and base drag tables, skin friction, normal force, nose lengths,
    /// normal-force slope) and joint limits; and the shipping blueprint's parts meet node to node
    /// (<see cref="BlueprintNodeTests.AssertNodesMeet"/>). Unity only.
    /// </summary>
    public sealed class Lv1AssetMirrorTests
    {
        [Test]
        public void The_hand_copy_of_LV1_agrees_with_the_shipping_assets()
        {
            TestSimulation mirror = FreeSpace(null);
            TestSimulation shipping = FreeSpace(ShippingLv1.Parts());
            VehicleState copy = mirror.SpawnFlying(TestVehicles.Lv1());
            VehicleState real = shipping.SpawnFlying(ShippingLv1.Blueprint());

            MassProperties a = mirror.Mass.Get(copy), b = shipping.Mass.Get(real);
            TestContext.WriteLine($"copy {a.Mass:F1} kg, CoM z {a.CentreOfMass.Z:F3} m; assets {b.Mass:F1} kg, CoM z {b.CentreOfMass.Z:F3} m");
            Assert.That(a.Mass, Is.EqualTo(b.Mass).Within(1e-6).Percent, "total mass");
            Assert.That(copy.StageCount, Is.EqualTo(real.StageCount), "stage count");
            Assert.That(Vector3d.Distance(a.CentreOfMass, b.CentreOfMass), Is.LessThan(0.01), "centre of mass within 1 cm");

            foreach (PartDefinition expected in TestVehicles.Lv1Definitions())
            {
                PartDefinition actual = shipping.Parts.Get(expected.Id);
                Assert.That(actual.DryMass, Is.EqualTo(expected.DryMass), expected.Id + " dry mass");
                Assert.That(actual.Radius, Is.EqualTo(expected.Radius).Within(0.001), expected.Id + " radius");
                Assert.That(actual.Length, Is.EqualTo(expected.Length).Within(0.001), expected.Id + " length");
                Assert.That(actual.Modules.Count, Is.EqualTo(expected.Modules.Count), expected.Id + " modules");
                for (int m = 0; m < expected.Modules.Count; m++)
                {
                    AssertModule(expected.Id, expected.Modules[m], actual.Modules[m]);
                }

                AssertAero(expected.Id, expected.Aero, actual.Aero);
                AssertLimits(expected.Id, expected.Structure, actual.Structure);

                // The nodes the copy places LV-1 by (the shipping part may carry more, e.g. radial nodes).
                foreach (AttachNodeDefinition node in expected.AttachNodes)
                {
                    Assert.That(actual.TryGetAttachNode(node.Id, out AttachNodeDefinition shipped), Is.True, $"{expected.Id} node {node.Id}");
                    Assert.That(Vector3d.Distance(shipped.Position, node.Position), Is.LessThan(0.001), $"{expected.Id} node {node.Id} position");
                    Assert.That(Vector3d.Dot(shipped.Direction, node.Direction), Is.GreaterThan(0.999), $"{expected.Id} node {node.Id} direction");
                }
            }
        }

        /// <summary>The fast loop's LV-1 program (<see cref="AscentMission.Lv1Parameters"/>) is the one the game ships, field by field.</summary>
        [Test]
        public void The_test_LV1_ascent_program_is_the_shipping_one()
        {
            AscentParameters expected = AscentMission.Lv1Parameters, actual = ShippingLv1.Program();
            const double Exact = 1e-12;
            Assert.That(actual.TargetAltitude, Is.EqualTo(expected.TargetAltitude).Within(Exact).Percent, "target altitude");
            Assert.That(actual.PitchOverSpeed, Is.EqualTo(expected.PitchOverSpeed).Within(Exact).Percent, "pitch-over speed");
            Assert.That(actual.PitchKick, Is.EqualTo(expected.PitchKick).Within(Exact).Percent, "pitch kick");
            Assert.That(actual.HandoverDynamicPressure, Is.EqualTo(expected.HandoverDynamicPressure).Within(Exact).Percent, "handover q");
            Assert.That(actual.HandoverAltitude, Is.EqualTo(expected.HandoverAltitude).Within(Exact).Percent, "handover altitude");
            Assert.That(actual.LaunchAzimuth, Is.EqualTo(expected.LaunchAzimuth).Within(Exact).Percent, "launch azimuth");
            Assert.That(actual.MaxAcceleration, Is.EqualTo(expected.MaxAcceleration).Within(Exact).Percent, "max acceleration");
            Assert.That(actual.MaxDynamicPressure, Is.EqualTo(expected.MaxDynamicPressure).Within(Exact).Percent, "max q");
            Assert.That(actual.JettisonAltitude, Is.EqualTo(expected.JettisonAltitude).Within(Exact).Percent, "jettison altitude");
            Assert.That(actual.JettisonDynamicPressure, Is.EqualTo(expected.JettisonDynamicPressure).Within(Exact).Percent, "jettison q");
            Assert.That(actual.OrbitTolerance, Is.EqualTo(expected.OrbitTolerance).Within(Exact).Percent, "orbit tolerance");
            Assert.That(actual.SteeringErrorLimit, Is.EqualTo(expected.SteeringErrorLimit).Within(Exact).Percent, "steering error limit");
            Assert.That(actual.ReleaseThrustToWeight, Is.EqualTo(expected.ReleaseThrustToWeight).Within(Exact).Percent, "release T/W");
            Assert.That(actual.BucketStart, Is.EqualTo(expected.BucketStart).Within(Exact).Percent, "bucket start");
            Assert.That(actual.InsertionMode, Is.EqualTo(expected.InsertionMode), "insertion mode");
            Assert.That(actual.SafeAltitude, Is.EqualTo(expected.SafeAltitude).Within(Exact).Percent, "safe altitude");
            Assert.That(actual.FreezeTime, Is.EqualTo(expected.FreezeTime).Within(Exact).Percent, "freeze time");
            Assert.That(actual.ConvergenceTolerance, Is.EqualTo(expected.ConvergenceTolerance).Within(Exact).Percent, "convergence tolerance");
            Assert.That(actual.ConvergedCycles, Is.EqualTo(expected.ConvergedCycles), "converged cycles");
            Assert.That(actual.AttitudeLimits.MaxSlewRate, Is.EqualTo(expected.AttitudeLimits.MaxSlewRate).Within(Exact).Percent, "slew-rate limit");
            Assert.That(actual.AttitudeLimits.MaxAngularAcceleration, Is.EqualTo(expected.AttitudeLimits.MaxAngularAcceleration).Within(Exact).Percent,
                "angular-acceleration limit");
        }

        /// <summary>
        /// The derived kick's reference (<c>FlightControlSettings</c>' kick reference T/W) is LV-1's lift-off thrust-to-weight as
        /// the hall's design analysis gives it for the shipping LV-1: the default kick is LV-1's, tuned at that T/W.
        /// </summary>
        [Test]
        public void The_kick_reference_thrust_to_weight_is_LV1s_analysed_lift_off_thrust_to_weight()
        {
            double analysed = Lv9MissionTests.AnalysedLiftOffTwr(new AssemblyRig(ShippingLv1.Parts()), ShippingLv1.Blueprint());
            double setting = ShippingLv1.Settings().AscentKickReferenceThrustToWeight;
            TestContext.WriteLine($"LV-1 analysed lift-off T/W {analysed:F4}, setting {setting:F4}");
            Assert.That(setting, Is.EqualTo(analysed).Within(0.005));
        }

        [Test]
        public void The_shipping_LV1_parts_meet_node_to_node()
        {
            BlueprintNodeTests.AssertNodesMeet(ShippingLv1.Parts(), ShippingLv1.Blueprint());
        }

        static void AssertAero(string part, AeroCoefficients expected, AeroCoefficients actual)
        {
            AssertTable(part + " top-face drag", expected.TopFaceDrag, actual.TopFaceDrag);
            AssertTable(part + " bottom-face drag", expected.BottomFaceDrag, actual.BottomFaceDrag);
            AssertTable(part + " base drag", expected.BaseDrag, actual.BaseDrag);
            Assert.That(actual.SkinFriction, Is.EqualTo(expected.SkinFriction).Within(1e-12), part + " skin friction");
            Assert.That(actual.NormalForce, Is.EqualTo(expected.NormalForce).Within(1e-12), part + " normal force");
            Assert.That(actual.TopNoseLength, Is.EqualTo(expected.TopNoseLength).Within(1e-9), part + " top nose length");
            Assert.That(actual.BottomNoseLength, Is.EqualTo(expected.BottomNoseLength).Within(1e-9), part + " bottom nose length");
            Assert.That(actual.Top.NoseCentreOfPressure, Is.EqualTo(expected.Top.NoseCentreOfPressure).Within(1e-9), part + " top nose centre of pressure");
            Assert.That(actual.Bottom.NoseCentreOfPressure, Is.EqualTo(expected.Bottom.NoseCentreOfPressure).Within(1e-9), part + " bottom nose centre of pressure");
            foreach ((string end, AeroEnd want, AeroEnd got) in new[] { ("top", expected.Top, actual.Top), ("bottom", expected.Bottom, actual.Bottom) })
            {
                Assert.That(got.ShieldSphereDepth, Is.EqualTo(want.ShieldSphereDepth).Within(1e-9), $"{part} {end} shield sphere depth");
                Assert.That(got.ShieldNormalRatio, Is.EqualTo(want.ShieldNormalRatio).Within(1e-12), $"{part} {end} shield normal ratio");
            }
            Assert.That(actual.NormalForceSlope, Is.EqualTo(expected.NormalForceSlope).Within(1e-12), part + " normal-force slope");
        }

        /// <summary>The same table: the same preset instance, or the same points.</summary>
        static void AssertTable(string what, MachTable expected, MachTable actual)
        {
            if (ReferenceEquals(expected, actual))
            {
                return;
            }

            Assert.That(actual.Mach, Is.EqualTo(expected.Mach).AsCollection, what + " Mach points");
            Assert.That(actual.Values, Is.EqualTo(expected.Values).AsCollection, what + " values");
        }

        /// <summary>Joint limits from the same design compression on the measured size (float-rounded in the asset: 1e-4 %).</summary>
        internal static void AssertLimits(string part, StructuralLimits expected, StructuralLimits actual)
        {
            Assert.That(actual.MaxCompression, Is.EqualTo(expected.MaxCompression).Within(1e-4).Percent, part + " compression limit");
            Assert.That(actual.MaxTension, Is.EqualTo(expected.MaxTension).Within(1e-4).Percent, part + " tension limit");
            Assert.That(actual.MaxShear, Is.EqualTo(expected.MaxShear).Within(1e-4).Percent, part + " shear limit");
            Assert.That(actual.MaxBending, Is.EqualTo(expected.MaxBending).Within(1e-4).Percent, part + " bending limit");
            Assert.That(actual.MaxTorsion, Is.EqualTo(expected.MaxTorsion).Within(1e-4).Percent, part + " torsion limit");
            Assert.That(actual.PressurePreload, Is.EqualTo(expected.PressurePreload).Within(1e-4).Percent, part + " pressure preload");
        }

        internal static void AssertModule(string part, IPartModuleDefinition expected, IPartModuleDefinition actual)
        {
            if (expected is TankModuleDefinition tank)
            {
                var other = (TankModuleDefinition)actual;
                Assert.That(other.Resource, Is.EqualTo(tank.Resource), part + " tank resource");
                Assert.That(other.Capacity, Is.EqualTo(tank.Capacity).Within(1e-6).Percent, part + " tank capacity");
                Assert.That(other.UllagePressure, Is.EqualTo(tank.UllagePressure), part + " ullage pressure");
            }
            else if (expected is EngineModuleDefinition engine)
            {
                var other = (EngineModuleDefinition)actual;
                Assert.That(other.VacuumThrust, Is.EqualTo(engine.VacuumThrust), part + " thrust");
                Assert.That(other.VacuumIsp, Is.EqualTo(engine.VacuumIsp), part + " Isp vac");
                Assert.That(other.SeaLevelIsp, Is.EqualTo(engine.SeaLevelIsp), part + " Isp sl");
                Assert.That(other.SpoolTime, Is.EqualTo(engine.SpoolTime), part + " spool");
                Assert.That(other.Propellants.Count, Is.EqualTo(engine.Propellants.Count), part + " propellants");
                for (int p = 0; p < engine.Propellants.Count; p++)
                {
                    Assert.That(other.Propellants[p].Resource, Is.EqualTo(engine.Propellants[p].Resource), part + " propellant");
                    Assert.That(other.Propellants[p].MassFraction, Is.EqualTo(engine.Propellants[p].MassFraction).Within(1e-9), part + " mixture");
                }
            }
            else if (expected is LandingLegModuleDefinition leg)
            {
                var other = (LandingLegModuleDefinition)actual;
                Assert.That(other.SpringStiffness, Is.EqualTo(leg.SpringStiffness), part + " leg k");
                Assert.That(other.Damping, Is.EqualTo(leg.Damping), part + " leg c");
                Assert.That(other.Stroke, Is.EqualTo(leg.Stroke).Within(1e-9), part + " leg stroke");
                Assert.That(Vector3d.Distance(other.FootPosition, leg.FootPosition), Is.LessThan(1e-3), part + " pad");
                Assert.That(other.DeployTime, Is.EqualTo(leg.DeployTime), part + " deploy time");
                Assert.That(other.MaxLoad, Is.EqualTo(leg.MaxLoad), part + " rated load");
            }
            else if (expected is ParachuteModuleDefinition chute)
            {
                var other = (ParachuteModuleDefinition)actual;
                Assert.That(other.Name, Is.EqualTo(chute.Name), part + " chute name");
                Assert.That(other.Order, Is.EqualTo(chute.Order), part + " chute order");
                Assert.That(other.Canopies, Is.EqualTo(chute.Canopies), part + " canopies");
                Assert.That(other.DragAreaPerCanopy, Is.EqualTo(chute.DragAreaPerCanopy).Within(1e-9).Percent, part + " canopy CdS");
                Assert.That(other.NominalDiameter, Is.EqualTo(chute.NominalDiameter), part + " canopy D0");
                Assert.That(other.FillConstant, Is.EqualTo(chute.FillConstant), part + " fill constant");
                Assert.That(other.ReefFraction, Is.EqualTo(chute.ReefFraction), part + " reef fraction");
                Assert.That(other.ReefDuration, Is.EqualTo(chute.ReefDuration), part + " reef time");
                Assert.That(other.Limits.MaxDynamicPressure, Is.EqualTo(chute.Limits.MaxDynamicPressure), part + " chute q limit");
                Assert.That(other.Limits.MaxMach, Is.EqualTo(chute.Limits.MaxMach), part + " chute Mach limit");
                Assert.That(other.Limits.MinAltitude, Is.EqualTo(chute.Limits.MinAltitude), part + " chute band low");
                Assert.That(other.Limits.MaxAltitude, Is.EqualTo(chute.Limits.MaxAltitude), part + " chute band high");
                Assert.That(other.AutoDeployAltitude, Is.EqualTo(chute.AutoDeployAltitude), part + " chute auto altitude");
                Assert.That(Vector3d.Distance(other.AttachPoint, chute.AttachPoint), Is.LessThan(1e-9), part + " riser attach");
            }
            else if (expected is HeatShieldModuleDefinition shield)
            {
                var other = (HeatShieldModuleDefinition)actual;
                Assert.That(other.Ablator, Is.EqualTo(shield.Ablator), part + " ablator");
                Assert.That(other.MaxTemperature, Is.EqualTo(shield.MaxTemperature), part + " shield limit");
                Assert.That(other.AblationHeat, Is.EqualTo(shield.AblationHeat), part + " heat of ablation");
                Assert.That(other.Emissivity, Is.EqualTo(shield.Emissivity), part + " emissivity");
                Assert.That(other.MeanToStagnation, Is.EqualTo(shield.MeanToStagnation), part + " mean/stagnation");
                Assert.That(other.WettedAreaFactor, Is.EqualTo(shield.WettedAreaFactor), part + " wetted area");
                Assert.That(other.MinimumAblator, Is.EqualTo(shield.MinimumAblator), part + " minimum ablator");
                Assert.That(other.OverLimitTolerance, Is.EqualTo(shield.OverLimitTolerance), part + " over-limit time");
            }
            else if (expected is HullImpactModuleDefinition hull)
            {
                var other = (HullImpactModuleDefinition)actual;
                foreach (Spatium.Core.Terrain.SurfaceKind kind in new[] { Spatium.Core.Terrain.SurfaceKind.Land, Spatium.Core.Terrain.SurfaceKind.Water })
                {
                    Assert.That(other.Limits.For(kind).HardSpeed, Is.EqualTo(hull.Limits.For(kind).HardSpeed), part + " hull hard " + kind);
                    Assert.That(other.Limits.For(kind).DestructionSpeed, Is.EqualTo(hull.Limits.For(kind).DestructionSpeed), part + " hull destroyed " + kind);
                }
            }
            else if (expected is CommandModuleDefinition command)
            {
                var other = (CommandModuleDefinition)actual;
                Assert.That(Vector3d.Distance(other.ReactionTorque, command.ReactionTorque), Is.LessThan(1e-9), part + " control torque");
                Assert.That(other.CrewSeats, Is.EqualTo(command.CrewSeats), part + " crew seats");
                Assert.That(other.ControlPriority, Is.EqualTo(command.ControlPriority), part + " control priority");
            }
            else if (expected is AttitudeThrusterModuleDefinition thrusters)
            {
                var other = (AttitudeThrusterModuleDefinition)actual;
                Assert.That(other.Blocks, Is.EqualTo(thrusters.Blocks), part + " thruster blocks");
                Assert.That(other.Thrust, Is.EqualTo(thrusters.Thrust), part + " thruster thrust");
                Assert.That(other.Radius, Is.EqualTo(thrusters.Radius).Within(1e-9), part + " thruster ring radius");
                Assert.That(other.Height, Is.EqualTo(thrusters.Height).Within(1e-9), part + " thruster ring height");
            }
            else
            {
                Assert.That(actual.GetType(), Is.EqualTo(expected.GetType()), part + " module kind");
            }
        }

        internal static TestSimulation FreeSpace(PartCatalog parts) =>
            new TestSimulation(new PointMassGravity(0), new VacuumAtmosphere(), new VacuumAmbient(), new NoTerrain(), parts);
    }
}

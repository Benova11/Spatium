using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// Test data: a plausible two-stage kerolox launcher (a 3.7 m class vehicle; figures in the range of published
    /// medium-lift data, not a copy of any one vehicle) and the launch site the mission run flies from. Stacks hang down
    /// the vehicle's −Z from the capsule at the origin; engines thrust along +Z.
    /// <list type="bullet">
    /// <item>Capsule 10 t with a command module (reaction wheels; crew 3).</item>
    /// <item>Stage 2: tank 4 t dry + 100 t LOX/RP-1 (70/30), one vacuum engine 930 kN, Isp 348 s vac, 1 t.</item>
    /// <item>Interstage decoupler 1 t (stays with stage 1).</item>
    /// <item>Stage 1: tank 15 t dry + 400 t LOX/RP-1, nine engines × 850 kN vac (Isp 282 s SL / 311 s vac), 1 t each,
    /// two hold-down clamps.</item>
    /// </list>
    /// Lift-off mass ≈ 540 t, vacuum TWR ≈ 1.44; Δv (vacuum) ≈ 4.1 km/s + 7.0 km/s.
    /// </summary>
    public static class TestVehicles
    {
        public const double Diameter = 3.7;
        public const double CapsuleMass = 10000;
        public const double S2TankDry = 4000, S2Lox = 70000, S2Rp1 = 30000;
        public const double S2EngineDry = 1000, S2Thrust = 930000, S2IspVac = 348, S2IspSl = 200;
        public const double InterstageDry = 1000, InterstageImpulse = 20000;
        public const double S1TankDry = 15000, S1Lox = 280000, S1Rp1 = 120000;
        public const double S1EngineDry = 1000, S1Thrust = 850000, S1IspVac = 311, S1IspSl = 282;
        public const int S1Engines = 9;
        public const double ClampDry = 50;

        // Blueprint instance ids.
        public const int Capsule = 0, S2Tank = 1, S2Engine = 2, Interstage = 3, S1Tank = 4, FirstS1Engine = 10, FirstClamp = 20;

        /// <summary>The pad the mission run launches from: 28.5° N, 80.56° W, pad surface 3 m above the reference radius.</summary>
        public static LaunchSite Cape => new LaunchSite("cape", "Cape", TestBodies.Earth,
            new GeodeticCoordinate(28.5 * MathD.DegreesToRadians, -80.56 * MathD.DegreesToRadians, 3.0));

        public static PartDefinition[] Definitions()
        {
            double r = 0.5 * Diameter;
            return new[]
            {
                new PartDefinition("lv-capsule", "Capsule", CapsuleMass, r, 3.5, Vector3d.Zero, TestParts.StackNodes(1.75),
                    new IPartModuleDefinition[] { new CommandModuleDefinition(new Vector3d(50000, 50000, 50000), 3, 10) }),
                new PartDefinition("lv-s2-tank", "Stage 2 tank", S2TankDry, r, 12.0, Vector3d.Zero, TestParts.StackNodes(6.0),
                    new IPartModuleDefinition[] { new TankModuleDefinition(TestParts.Lox, S2Lox), new TankModuleDefinition(TestParts.Rp1, S2Rp1) }),
                new PartDefinition("lv-s2-engine", "Stage 2 engine", S2EngineDry, 1.2, 3.0, Vector3d.Zero, TestParts.StackNodes(1.5),
                    new IPartModuleDefinition[] { Engine(S2Thrust, S2IspVac, S2IspSl, 3) }),
                new PartDefinition("lv-interstage", "Interstage", InterstageDry, r, 3.0, Vector3d.Zero, TestParts.StackNodes(1.5),
                    new IPartModuleDefinition[] { new DecouplerModuleDefinition(InterstageImpulse, DecouplerSide.Child) }),
                new PartDefinition("lv-s1-tank", "Stage 1 tank", S1TankDry, r, 40.0, Vector3d.Zero, TestParts.StackNodes(20.0),
                    new IPartModuleDefinition[] { new TankModuleDefinition(TestParts.Lox, S1Lox), new TankModuleDefinition(TestParts.Rp1, S1Rp1) }),
                new PartDefinition("lv-s1-engine", "Stage 1 engine", S1EngineDry, 0.5, 2.5, Vector3d.Zero, TestParts.StackNodes(1.25),
                    new IPartModuleDefinition[] { Engine(S1Thrust, S1IspVac, S1IspSl, 0) }),
                new PartDefinition("lv-clamp", "Hold-down clamp", ClampDry, 0.1, 0.5, Vector3d.Zero, TestParts.StackNodes(0.25),
                    new IPartModuleDefinition[] { new LaunchClampModuleDefinition() }),
            };
        }

        /// <summary>LOX/RP-1 70/30, 5° gimbal, 40 % minimum throttle, instant spool.</summary>
        static EngineModuleDefinition Engine(double thrust, double ispVac, double ispSl, int restarts) =>
            new EngineModuleDefinition(thrust, ispVac, ispSl, 0.4,
                new[] { new PropellantRatio(TestParts.Lox, 0.7), new PropellantRatio(TestParts.Rp1, 0.3) }, 5.0 * MathD.DegreesToRadians, restarts, 0);

        /// <summary>
        /// The launcher: stage 0 releases the clamps and lights the nine first-stage engines; stage 1 fires the interstage
        /// (it stays with stage 1) and lights the second-stage engine.
        /// </summary>
        public static VehicleBlueprint TwoStageLauncher()
        {
            var parts = new List<PartPlacement>
            {
                TestParts.Root(Capsule, "lv-capsule"),
                TestParts.Below(S2Tank, "lv-s2-tank", Capsule, -7.75),
                TestParts.Below(S2Engine, "lv-s2-engine", S2Tank, -15.25),
                TestParts.Below(Interstage, "lv-interstage", S2Engine, -18.25),
                TestParts.Below(S1Tank, "lv-s1-tank", Interstage, -39.75),
            };

            var stage0 = new List<int>();
            for (int i = 0; i < S1Engines; i++)
            {
                double angle = MathD.TwoPi * (i - 1) / (S1Engines - 1);
                Vector3d at = i == 0 ? new Vector3d(0, 0, -61.0) : new Vector3d(1.25 * System.Math.Cos(angle), 1.25 * System.Math.Sin(angle), -61.0);
                parts.Add(new PartPlacement(FirstS1Engine + i, "lv-s1-engine", S1Tank, "top", "bottom", at, QuaternionD.Identity));
                stage0.Add(FirstS1Engine + i);
            }

            for (int i = 0; i < 2; i++)
            {
                var at = new Vector3d(i == 0 ? 1.95 : -1.95, 0, -58.75);
                parts.Add(new PartPlacement(FirstClamp + i, "lv-clamp", S1Tank, "top", "bottom", at, QuaternionD.Identity));
                stage0.Add(FirstClamp + i);
            }

            return new VehicleBlueprint("Launcher", parts, new[]
            {
                new BlueprintStage(stage0),
                new BlueprintStage(new[] { Interstage, S2Engine }),
            });
        }

        // ---- LV-1, the shipping launcher ------------------------------------------------------------------------------

        /// <summary>
        /// Part definitions mirroring the shipping LV-1 parts. <b>The home of these numbers is the part assets</b> built by
        /// <c>EditorTools/Content/VehicleContentBuilder.cs</c>; this copy lets the headless mission fly the real vehicle and
        /// must change with it. Kerolox at a mixture ratio of 2.36.
        /// </summary>
        public static PartDefinition[] Lv1Definitions()
        {
            const double r = 1.85, lox = 2.36 / 3.36, rp1 = 1.0 / 3.36;
            return new[]
            {
                new PartDefinition("adapter_payload_3m7", "Payload adapter and avionics", Lv1AdapterDry, r, 1.2, Vector3d.Zero, Lv1Stack(1.2),
                    new IPartModuleDefinition[] { new CommandModuleDefinition(new Vector3d(40000, 40000, 20000), 0, 10) }),
                new PartDefinition("payload_mass_sim", "Payload mass simulator", Lv1Payload, 1.25, 4.0, Vector3d.Zero, Lv1Stack(4.0), null),
                new PartDefinition("fairing_3m7", "Payload fairing", Lv1FairingDry, r, 9.0, Vector3d.Zero, Lv1Stack(9.0),
                    new IPartModuleDefinition[] { new DecouplerModuleDefinition(3000, DecouplerSide.Child) }),
                new PartDefinition("tank_3m7_l6_upper", "Upper-stage tank", 4000, r, 6.0, Vector3d.Zero, Lv1Stack(6.0),
                    new IPartModuleDefinition[] { new TankModuleDefinition(TestParts.Lox, 100000 * lox), new TankModuleDefinition(TestParts.Rp1, 100000 * rp1) }),
                new PartDefinition("engine_vacuum", "Vacuum engine", 550, 1.3, 4.2, Vector3d.Zero, Lv1Stack(4.2),
                    new IPartModuleDefinition[] { Lv1Engine(930000, 348, 100, 4, 2.0, lox, rp1) }),
                new PartDefinition("interstage_3m7", "Interstage", 1500, r, 5.0, Vector3d.Zero, Lv1Stack(5.0),
                    new IPartModuleDefinition[] { new DecouplerModuleDefinition(60000, DecouplerSide.Child) }),
                new PartDefinition("tank_3m7_l16", "Propellant tank 16 m", 9000, r, 16.0, Vector3d.Zero, Lv1Stack(16.0),
                    new IPartModuleDefinition[] { new TankModuleDefinition(TestParts.Lox, 200000 * lox), new TankModuleDefinition(TestParts.Rp1, 200000 * rp1) }),
                new PartDefinition("mount_3m7_9", "Thrust structure, nine engines", 2500, r, 2.0, Vector3d.Zero, Lv1Stack(2.0),
                    new IPartModuleDefinition[] { new LaunchClampModuleDefinition() }),
                new PartDefinition("engine_booster", "Booster engine", 470, 0.46, 2.8, Vector3d.Zero, Lv1Stack(2.8),
                    new IPartModuleDefinition[] { Lv1Engine(850000, 311, 282, 5, 1.5, lox, rp1) }),
            };
        }

        public const double Lv1AdapterDry = 1000, Lv1Payload = 13000, Lv1FairingDry = 1900;

        // LV-1 blueprint instance ids (as the content builder assigns them).
        public const int Lv1Adapter = 1, Lv1Fairing = 2, Lv1UpperTank = 3, Lv1UpperEngine = 4, Lv1Interstage = 5, Lv1Mount = 8, Lv1FirstBooster = 9, Lv1PayloadId = 18;

        /// <summary>
        /// LV-1 assembled node to node from the adapter down, as the content builder places it without art nodes (upper engine
        /// sunk 0.3 m into the tank, boosters 0.6 m into the mount on a centre + ring-of-eight at 1.28 m). Stages: boosters
        /// ignite · clamps release · interstage separates · upper engine ignites · fairing jettisons.
        /// </summary>
        public static VehicleBlueprint Lv1()
        {
            var parts = new List<PartPlacement>
            {
                TestParts.Root(Lv1Adapter, "adapter_payload_3m7"),
                Lv1Part(Lv1Fairing, "fairing_3m7", Lv1Adapter, "stack_bottom", "stack_top", 0.6 + 4.5),
                Lv1Part(Lv1PayloadId, "payload_mass_sim", Lv1Adapter, "stack_bottom", "stack_top", 0.6 + 2.0),
                Lv1Part(Lv1UpperTank, "tank_3m7_l6_upper", Lv1Adapter, "stack_top", "stack_bottom", -0.6 - 3.0),
                Lv1Part(Lv1UpperEngine, "engine_vacuum", Lv1UpperTank, "stack_top", "stack_bottom", -6.6 - 2.1 + 0.3),
                Lv1Part(Lv1Interstage, "interstage_3m7", Lv1UpperTank, "stack_top", "stack_bottom", -6.6 - 2.5),
                Lv1Part(6, "tank_3m7_l16", Lv1Interstage, "stack_top", "stack_bottom", -11.6 - 8.0),
                Lv1Part(7, "tank_3m7_l16", 6, "stack_top", "stack_bottom", -27.6 - 8.0),
                Lv1Part(Lv1Mount, "mount_3m7_9", 7, "stack_top", "stack_bottom", -43.6 - 1.0),
            };

            var boosters = new List<int>();
            for (int i = 0; i < 9; i++)
            {
                double angle = (i - 1) * System.Math.PI / 4.0;
                double x = i == 0 ? 0 : 1.28 * System.Math.Cos(angle), y = i == 0 ? 0 : 1.28 * System.Math.Sin(angle);
                parts.Add(new PartPlacement(Lv1FirstBooster + i, "engine_booster", Lv1Mount, "stack_top", "stack_bottom",
                    new Vector3d(x, y, -45.6 - 1.4 + 0.6), QuaternionD.Identity));
                boosters.Add(Lv1FirstBooster + i);
            }

            return new VehicleBlueprint("LV-1", parts, new[]
            {
                new BlueprintStage(boosters),
                new BlueprintStage(new[] { Lv1Mount }),
                new BlueprintStage(new[] { Lv1Interstage }),
                new BlueprintStage(new[] { Lv1UpperEngine }),
                new BlueprintStage(new[] { Lv1Fairing }),
            });
        }

        static PartPlacement Lv1Part(int id, string partId, int parent, string node, string parentNode, double z) =>
            new PartPlacement(id, partId, parent, node, parentNode, new Vector3d(0, 0, z), QuaternionD.Identity);

        static AttachNodeDefinition[] Lv1Stack(double length) => new[]
        {
            new AttachNodeDefinition("stack_top", new Vector3d(0, 0, 0.5 * length), Vector3d.UnitZ, 3.7),
            new AttachNodeDefinition("stack_bottom", new Vector3d(0, 0, -0.5 * length), -Vector3d.UnitZ, 3.7),
        };

        /// <summary>LV-1 engines: 40 % minimum throttle, three restarts.</summary>
        static EngineModuleDefinition Lv1Engine(double thrust, double ispVac, double ispSl, double gimbalDegrees, double spool, double lox, double rp1) =>
            new EngineModuleDefinition(thrust, ispVac, ispSl, 0.4,
                new[] { new PropellantRatio(TestParts.Lox, lox), new PropellantRatio(TestParts.Rp1, rp1) }, gimbalDegrees * MathD.DegreesToRadians, 3, spool);
    }
}

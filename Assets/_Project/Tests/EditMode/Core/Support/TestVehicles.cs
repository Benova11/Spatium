using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Structure;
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
                    new IPartModuleDefinition[] { new CommandModuleDefinition(new Vector3d(50000, 50000, 50000), 3, 10) }, AeroCoefficients.BluntNose),
                Sized("lv-s2-tank", "Stage 2 tank", S2TankDry, r, 12.0, TestParts.StackNodes(6.0), null, S2DesignCompression,
                    new TankModuleDefinition(TestParts.Lox, S2Lox), new TankModuleDefinition(TestParts.Rp1, S2Rp1)),
                new PartDefinition("lv-s2-engine", "Stage 2 engine", S2EngineDry, 1.2, 3.0, Vector3d.Zero, TestParts.StackNodes(1.5),
                    new IPartModuleDefinition[] { Engine(S2Thrust, S2IspVac, S2IspSl, 3) }, null,
                    // This simple stack hangs the interstage from the engine (no skirt), so the engine's mount carries the
                    // first stage's thrust: it is authored as an unpressurised barrel of the stack's diameter.
                    StructuralLimitRules.ForDesignCompression(r, 3.0, System.Array.Empty<IPartModuleDefinition>(), S2DesignCompression)),
                Sized("lv-interstage", "Interstage", InterstageDry, r, 3.0, TestParts.StackNodes(1.5), null, S2DesignCompression,
                    new DecouplerModuleDefinition(InterstageImpulse, DecouplerSide.Child)),
                Sized("lv-s1-tank", "Stage 1 tank", S1TankDry, r, 40.0, TestParts.StackNodes(20.0), null, S1DesignCompression,
                    new TankModuleDefinition(TestParts.Lox, S1Lox), new TankModuleDefinition(TestParts.Rp1, S1Rp1)),
                new PartDefinition("lv-s1-engine", "Stage 1 engine", S1EngineDry, 0.5, 2.5, Vector3d.Zero, TestParts.StackNodes(1.25),
                    new IPartModuleDefinition[] { Engine(S1Thrust, S1IspVac, S1IspSl, 0) }),
                new PartDefinition("lv-clamp", "Hold-down clamp", ClampDry, 0.1, 0.5, Vector3d.Zero, TestParts.StackNodes(0.25),
                    new IPartModuleDefinition[] { new LaunchClampModuleDefinition() }),
            };
        }

        /// <summary>
        /// Design compressions (failure in compression), N: the upper stack (≈ 115 t) at 4 g × 1.4 plus a bending allowance
        /// for the stage-2 joints; the first stage's thrust (7.7 MN) × 1.4 plus the same for its tank.
        /// </summary>
        public const double S2DesignCompression = 8.0e6, S1DesignCompression = 12.0e6;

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
        /// must change with it (the Unity-side <c>Lv1AssetMirrorTests</c> catch drift). Methalox at O/F 3.6 by mass;
        /// propellant loads are what fits the tanks (<see cref="TankGeometry"/>: a 3.7 m barrel with √2:1 domes, less 3 %
        /// ullage) at the bulk density of LOX (1141 kg/m³) and liquid methane (422 kg/m³) at that ratio,
        /// <see cref="Lv1BulkDensity"/>; tanks at the default 2.5 bar. Joint limits: the parts on the load path are sized to their
        /// design compressions (<see cref="Lv1BoosterTankCompression"/> and the rest); the others take Core's fallback rule.
        /// </summary>
        public static PartDefinition[] Lv1Definitions()
        {
            // Bounding cylinders as the art import measured them (the asset values; the 3.7 m family's tanks measure 3.93 m
            // across their flanges). The propellant loads are the nominal 3.7 m x 16 m / 6 m volumes (Lv1BarrelRadius).
            const double r = 1.85, tank = 1.9631;
            return new[]
            {
                Sized("adapter_payload_3m7", "Payload adapter and avionics", Lv1AdapterDry, r, 1.2, Nodes(Top(0.6), Bottom(-0.6)), null, Lv1AdapterCompression,
                    new CommandModuleDefinition(new Vector3d(40000, 40000, 20000), 0, 10)),
                new PartDefinition("payload_mass_sim", "Payload mass simulator", Lv1Payload, 1.25, 4.0, Vector3d.Zero, Nodes(Top(2.0), Bottom(-2.0)), null),
                Sized("fairing_3m7", "Payload fairing", Lv1FairingDry, r, 9.0, Nodes(Bottom(-4.5), Top(-4.2)), AeroCoefficients.OgiveNose, Lv1FairingCompression,
                    new DecouplerModuleDefinition(3000, DecouplerSide.Child)),
                Tank("tank_3m7_l6_upper", "Upper-stage tank", 4000, 6.6, Lv1UpperPropellant, Lv1UpperTankCompression,
                    Nodes(Bottom(-2.7), Top(3.3), Engine("engine_0", 0, 0, -3.3)),
                    new AttitudeThrusterModuleDefinition(4, 220, 1.85, -2.7, TestSystems.Propulsion(SupplyOrder.Primary)),
                    TestSystems.RcsTanks(TestSystems.S3Rcs)[0], TestSystems.RcsTanks(TestSystems.S3Rcs)[1]),
                new PartDefinition("engine_vacuum", "Vacuum engine", 550, 1.32, 4.226, Vector3d.Zero, Nodes(Top(2.087)),
                    new IPartModuleDefinition[] { Lv1Engine(Lv1VacuumThrust, Lv1VacuumIsp, 100, 4, 2.0) }),
                Sized("interstage_3m7", "Interstage", 1500, tank, 5.0, Nodes(Bottom(-2.5), Top(2.5)), null, Lv1InterstageCompression,
                    new DecouplerModuleDefinition(60000, DecouplerSide.Child)),
                Tank("tank_3m7_l16", "Propellant tank 16 m", 9000, 16.0, Lv1BoosterTankPropellant, Lv1BoosterTankCompression, Nodes(Bottom(-8.0), Top(8.0))),
                new PartDefinition("mount_3m7_9", "Thrust structure, nine engines", 2500, tank, 2.6, Vector3d.Zero, MountNodes(),
                    new IPartModuleDefinition[] { new LaunchClampModuleDefinition() }),
                new PartDefinition("engine_booster", "Booster engine", 470, 0.6528, 2.8228, Vector3d.Zero, Nodes(Top(1.3886)),
                    new IPartModuleDefinition[] { Lv1Engine(Lv1BoosterThrust, Lv1BoosterIspVac, Lv1BoosterIspSl, 5, 1.5) }),
            };

            // A methalox tank of the 3.7 m family (bounding radius as measured, 3.93 m across the flanges), sized to its design compression.
            PartDefinition Tank(string id, string name, double dry, double length, double propellant, double designCompression, AttachNodeDefinition[] nodes,
                params IPartModuleDefinition[] more)
            {
                var modules = new List<IPartModuleDefinition>
                {
                    new TankModuleDefinition(TestParts.Lox, propellant * Lv1Lox), new TankModuleDefinition(Ch4, propellant * Lv1Ch4),
                };
                modules.AddRange(more);
                return Sized(id, name, dry, tank, length, nodes, null, designCompression, modules.ToArray());
            }
        }

        /// <summary>A part whose joints are sized to <paramref name="designCompression"/> (<see cref="StructuralLimitRules.ForDesignCompression"/>).</summary>
        static PartDefinition Sized(string id, string name, double dry, double radius, double length, AttachNodeDefinition[] nodes, AeroCoefficients aero,
            double designCompression, params IPartModuleDefinition[] modules) =>
            new PartDefinition(id, name, dry, radius, length, Vector3d.Zero, nodes, modules, aero,
                StructuralLimitRules.ForDesignCompression(radius, length, modules, designCompression));

        /// <summary>Liquid methane.</summary>
        public static readonly ResourceId Ch4 = new ResourceId("ch4");

        /// <summary>Methalox mixture ratio O/F = 3.6 by mass: the LOX and CH4 shares.</summary>
        public const double Lv1Lox = 3.6 / 4.6, Lv1Ch4 = 1.0 / 4.6;

        /// <summary>Bulk density of LOX/CH4 at O/F 3.6, kg/m³ (1141 and 422 kg/m³ mixed by volume).</summary>
        public const double Lv1BulkDensity = 832.6;

        /// <summary>The 3.7 m family's barrel radius (the propellant volume's; the art's bounding radius includes the flanges), m.</summary>
        public const double Lv1BarrelRadius = 1.85;

        /// <summary>Propellant per 16 m booster tank and in the 6 m upper tank, kg (<see cref="TankGeometry.Capacity"/>).</summary>
        public static readonly double Lv1BoosterTankPropellant = TankGeometry.Capacity(Lv1BarrelRadius, 16.0, Lv1BulkDensity),
            Lv1UpperPropellant = TankGeometry.Capacity(Lv1BarrelRadius, 6.0, Lv1BulkDensity);

        /// <summary>
        /// Design compressions (failure in compression), N, that LV-1's parts are sized to (<see cref="StructuralLimitRules.ForDesignCompression"/>).
        /// The upper tank is also LV-9's third-stage base and is sized to that case (<see cref="TestLv9.ThirdStage"/>).
        /// </summary>
        public const double Lv1AdapterCompression = 1.2e6, Lv1FairingCompression = 0.85e6, Lv1UpperTankCompression = TestLv9.ThirdStage,
            Lv1InterstageCompression = 4.5e6, Lv1BoosterTankCompression = 12.5e6;

        public const double Lv1BoosterThrust = 850000, Lv1BoosterIspVac = 327, Lv1BoosterIspSl = 300;
        public const double Lv1VacuumThrust = 930000, Lv1VacuumIsp = 363;

        /// <summary>
        /// Dry masses, kg. The payload is 15.35 t (15.5 t before M6 gave the upper stage 150 kg of MMH/NTO, producer decision S6 T4): what the
        /// stretched LV-1 carries to 200 × 200 km with its program
        /// (<c>AscentMission.Lv1Parameters</c>) and ≈ 180 m/s to spare (1.1 t of propellant left on a 21.05 t orbiter);
        /// 15 t leaves ≈ 250 m/s, 17 t does not reach orbit.
        /// </summary>
        public const double Lv1AdapterDry = 1000, Lv1Payload = 15350, Lv1FairingDry = 1900;

        // LV-1 blueprint instance ids (as the content builder assigns them).
        public const int Lv1Adapter = 1, Lv1Fairing = 2, Lv1UpperTank = 3, Lv1UpperEngine = 4, Lv1Interstage = 5, Lv1Mount = 8, Lv1FirstBooster = 9, Lv1PayloadId = 18, Lv1ThirdTank = 19;

        /// <summary>
        /// LV-1 as placed in the shipping blueprint asset (<c>ScriptableObjects/Vehicles/LV1.asset</c>, built by the content
        /// builder on the art's measured nodes): the fairing standing on the adapter's bottom plane and enclosing adapter
        /// and payload, the vacuum engine on the upper tank's engine node, the boosters on the mount's centre + ring of eight
        /// at 1.28 m (22.5 + k*45 degrees). Stages: boosters ignite, clamps release, interstage separates, upper engine
        /// ignites, fairing jettisons. The Unity-side <c>Lv1AssetMissionTests</c> check this copy against the asset.
        /// </summary>
        public static VehicleBlueprint Lv1()
        {
            var parts = new List<PartPlacement>
            {
                TestParts.Root(Lv1Adapter, "adapter_payload_3m7"),
                Lv1Part(Lv1Fairing, "fairing_3m7", Lv1Adapter, "stack_bottom", "stack_bottom", 3.9),
                Lv1Part(Lv1PayloadId, "payload_mass_sim", Lv1Adapter, "stack_bottom", "stack_top", 2.6),
                Lv1Part(Lv1UpperTank, "tank_3m7_l6_upper", Lv1Adapter, "stack_top", "stack_bottom", -3.9),
                Lv1Part(Lv1UpperEngine, "engine_vacuum", Lv1UpperTank, "stack_top", "engine_0", -9.287),
                Lv1Part(Lv1Interstage, "interstage_3m7", Lv1UpperTank, "stack_top", "stack_bottom", -9.1),
                Lv1Part(6, "tank_3m7_l16", Lv1Interstage, "stack_top", "stack_bottom", -19.6),
                Lv1Part(7, "tank_3m7_l16", 6, "stack_top", "stack_bottom", -35.6),
                Lv1Part(Lv1ThirdTank, "tank_3m7_l16", 7, "stack_top", "stack_bottom", -51.6),
                Lv1Part(Lv1Mount, "mount_3m7_9", Lv1ThirdTank, "stack_top", "stack_bottom", -60.9),
            };

            var boosters = new List<int>();
            for (int i = 0; i < 9; i++)
            {
                double angle = (22.5 + 45.0 * (i - 1)) * MathD.DegreesToRadians;
                double x = i == 0 ? 0 : 1.28 * System.Math.Cos(angle), y = i == 0 ? 0 : 1.28 * System.Math.Sin(angle);
                parts.Add(new PartPlacement(Lv1FirstBooster + i, "engine_booster", Lv1Mount, "stack_top", "engine_" + i,
                    new Vector3d(x, y, -61.9886), QuaternionD.Identity));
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

        // LV-1's attach nodes as the art importer measured them (part frame: from the bounding cylinder's centre), so a
        // placement's two nodes meet as they do in the shipping blueprint.
        static AttachNodeDefinition[] Nodes(params AttachNodeDefinition[] nodes) => nodes;

        static AttachNodeDefinition Top(double z) => new AttachNodeDefinition("stack_top", new Vector3d(0, 0, z), Vector3d.UnitZ, 3.7);

        static AttachNodeDefinition Bottom(double z) => new AttachNodeDefinition("stack_bottom", new Vector3d(0, 0, z), -Vector3d.UnitZ, 3.7);

        static AttachNodeDefinition Engine(string id, double x, double y, double z) => new AttachNodeDefinition(id, new Vector3d(x, y, z), -Vector3d.UnitZ, 1.0);

        /// <summary>The thrust structure: stack nodes at +/-1.3 m and the engine plane 0.3 m above its centre, centre + ring of eight at 1.28 m (22.5 + k*45 degrees).</summary>
        static AttachNodeDefinition[] MountNodes()
        {
            var nodes = new List<AttachNodeDefinition> { Bottom(-1.3), Top(1.3) };
            for (int i = 0; i < 9; i++)
            {
                double angle = (22.5 + 45.0 * (i - 1)) * MathD.DegreesToRadians;
                nodes.Add(Engine("engine_" + i, i == 0 ? 0 : 1.28 * System.Math.Cos(angle), i == 0 ? 0 : 1.28 * System.Math.Sin(angle), 0.3));
            }

            return nodes.ToArray();
        }

        /// <summary>LV-1 engines: methalox at O/F 3.6, 40 % minimum throttle, three restarts.</summary>
        static EngineModuleDefinition Lv1Engine(double thrust, double ispVac, double ispSl, double gimbalDegrees, double spool) =>
            new EngineModuleDefinition(thrust, ispVac, ispSl, 0.4,
                new[] { new PropellantRatio(TestParts.Lox, Lv1Lox), new PropellantRatio(Ch4, Lv1Ch4) }, gimbalDegrees * MathD.DegreesToRadians, 3, spool);
    }
}

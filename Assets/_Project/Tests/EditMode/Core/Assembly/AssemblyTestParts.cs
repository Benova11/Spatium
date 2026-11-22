using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Core.AssemblyModel
{
    /// <summary>
    /// Test data for the assembly model: small parts with the art pipeline's node names (stack_top/stack_bottom, radial_n,
    /// engine_n), plus the LV-1 mirror (<see cref="TestVehicles.Lv1Definitions"/>). Part frames: origin at the cylinder's
    /// centre, +Z up the stack.
    /// </summary>
    public static class AssemblyTestParts
    {
        public const string Pod = "pod_2m5", Tank = "tank_2m5", BigTank = "tank_3m7", Adapter = "adapter_3m7_2m5", Engine = "engine_2m5",
            Mount = "mount_4", MiniEngine = "engine_mini", Decoupler = "decoupler_2m5", RadialDecoupler = "radial_decoupler", Booster = "booster",
            Hub = "hub", Leg = "leg", Chute = "chute_2m5", HeatShield = "heatshield_2m5", Clamp = "clamp_2m5", Fairing = "fairing_2m5",
            Nose = "nose_cone", Body = "body_tube", CylinderA = "cyl_a", CylinderB = "cyl_b", Strut = "strut", WeakStrut = "strut_weak";

        /// <summary>The weak strut's failure compression, N (every other limit is far away).</summary>
        public const double WeakStrutCompression = 12000;

        public const double PodMass = 1000, TankDry = 500, TankLox = 2100, TankRp1 = 900, EngineMass = 300, EngineThrust = 100000, EngineIspVac = 340, EngineIspSl = 300;
        public const double CylinderAMass = 1000, CylinderBMass = 3000;
        /// <summary>The nose cone's nose length, calibres, and radius, m.</summary>
        public const double NoseCalibres = 2.0, NoseRadius = 0.5, NoseLength = 2.0, BodyLength = 6.0;

        public static PartCatalog Catalog()
        {
            var parts = new List<PartDefinition>(TestVehicles.Lv1Definitions());
            parts.AddRange(Definitions());
            return new PartCatalog(parts);
        }

        public static PartDefinition[] Definitions() => new[]
        {
            new PartDefinition(Pod, "Pod", PodMass, 1.25, 2.0, Vector3d.Zero, Stack(1.0, 2.5, 2.5),
                new IPartModuleDefinition[] { new CommandModuleDefinition(new Vector3d(20000, 20000, 10000), 1, 10) }),
            new PartDefinition(Tank, "Tank 2.5", TankDry, 1.25, 4.0, Vector3d.Zero,
                With(Stack(2.0, 2.5, 2.5), Radial("radial_0", 1.25, 0, 0), Radial("radial_1", -1.25, 0, 0)),
                new IPartModuleDefinition[] { new TankModuleDefinition(TestParts.Lox, TankLox), new TankModuleDefinition(TestParts.Rp1, TankRp1) }),
            new PartDefinition(BigTank, "Tank 3.7", 2000, 1.85, 6.0, Vector3d.Zero, Stack(3.0, 3.7, 3.7),
                new IPartModuleDefinition[] { new TankModuleDefinition(TestParts.Lox, 7000), new TankModuleDefinition(TestParts.Rp1, 3000) }),
            new PartDefinition(Adapter, "Adapter 3.7 to 2.5", 200, 1.85, 1.0, Vector3d.Zero, Stack(0.5, 2.5, 3.7), null),
            new PartDefinition(Engine, "Engine", EngineMass, 0.8, 2.0, Vector3d.Zero, new[] { Top(1.0, 2.5) },
                new IPartModuleDefinition[] { TestParts.Engine(EngineThrust, EngineIspVac, EngineIspSl, 5 * MathD.DegreesToRadians, 2) }),
            new PartDefinition(Mount, "Mount, 1 + 4", 400, 1.25, 1.0, Vector3d.Zero, With(new[] { Top(0.5, 2.5) },
                EngineNode("engine_0", 0, 0), EngineNode("engine_1", 0.8, 0), EngineNode("engine_2", 0, 0.8), EngineNode("engine_3", -0.8, 0), EngineNode("engine_4", 0, -0.8)),
                null),
            new PartDefinition(MiniEngine, "Mini engine", 100, 0.3, 1.0, Vector3d.Zero, new[] { Top(0.5, 0.9) },
                new IPartModuleDefinition[] { TestParts.Engine(30000, 320, 280, 0.05, 2) }),
            new PartDefinition(Decoupler, "Decoupler 2.5", 100, 1.25, 0.4, Vector3d.Zero, Stack(0.2, 2.5, 2.5),
                new IPartModuleDefinition[] { new DecouplerModuleDefinition(5000, DecouplerSide.Child) }),
            new PartDefinition(RadialDecoupler, "Radial decoupler", 50, 0.2, 0.4, Vector3d.Zero,
                new[] { Radial("radial_0", -0.1, 0, 0, -1), Radial("radial_1", 0.1, 0, 0, 1) },
                new IPartModuleDefinition[] { new DecouplerModuleDefinition(2000, DecouplerSide.Parent) }),
            new PartDefinition(Booster, "Booster", 300, 0.5, 4.0, Vector3d.Zero, new[] { Radial("radial_0", -0.5, 0, 0, -1) },
                new IPartModuleDefinition[] { new TankModuleDefinition(TestParts.Lox, 700), new TankModuleDefinition(TestParts.Rp1, 300) }),
            new PartDefinition(Hub, "Hub, one radial node", 200, 1.0, 1.0, Vector3d.Zero, With(Stack(0.5, 2.5, 2.5), Radial("radial_0", 1.0, 0, 0)), null),
            new PartDefinition(Leg, "Leg", 50, 0.1, 2.0, Vector3d.Zero, new[] { Radial("radial_0", -0.1, 0, 0, -1) }, null),
            new PartDefinition(Chute, "Parachute", 50, 0.5, 0.5, Vector3d.Zero, new[] { Bottom(-0.25, 2.5) },
                new IPartModuleDefinition[] { new ParachuteModuleDefinition("Main", 0, 1, 500, 25, 8, 1, 0, new ParachuteDeployLimits(4000, 0.9, 2000, 10000), 3000, Vector3d.Zero) }),
            new PartDefinition(HeatShield, "Heat shield", 200, 1.25, 0.3, Vector3d.Zero, Stack(0.15, 2.5, 2.5),
                new IPartModuleDefinition[] { new HeatShieldModuleDefinition(new ResourceId("ablator"), 3300, 3e7), new DecouplerModuleDefinition(1000, DecouplerSide.Child) }),
            new PartDefinition(Clamp, "Clamp", 50, 1.25, 0.5, Vector3d.Zero, new[] { Top(0.25, 2.5) },
                new IPartModuleDefinition[] { new LaunchClampModuleDefinition() }),
            new PartDefinition(Fairing, "Fairing 2.5", 300, 1.25, 4.0, Vector3d.Zero, new[] { Bottom(-2.0, 2.5) },
                new IPartModuleDefinition[] { new FairingModuleDefinition(300, 1000) }, AeroCoefficients.OgiveNose),
            // A cone nose on a body tube, cross-flow term off (slender-body theory alone).
            new PartDefinition(Nose, "Nose cone", 100, NoseRadius, NoseLength, Vector3d.Zero, new[] { Bottom(-0.5 * NoseLength, 1.0) }, null,
                new AeroCoefficients(new AeroEnd(AeroCoefficients.OgiveFace, NoseCalibres), new AeroEnd(AeroCoefficients.FlatFace), AeroCoefficients.BluntBase, 0, 0)),
            new PartDefinition(Body, "Body tube", 400, NoseRadius, BodyLength, Vector3d.Zero, Stack(0.5 * BodyLength, 1.0, 1.0), null,
                new AeroCoefficients(new AeroEnd(AeroCoefficients.FlatFace), new AeroEnd(AeroCoefficients.FlatFace), AeroCoefficients.BluntBase, 0, 0)),
            new PartDefinition(CylinderA, "Cylinder A", CylinderAMass, 1.0, 2.0, new Vector3d(0, 0, 0.3), Stack(1.0, 2.5, 2.5), null),
            new PartDefinition(CylinderB, "Cylinder B", CylinderBMass, 1.25, 4.0, Vector3d.Zero, Stack(2.0, 2.5, 2.5), null),
            new PartDefinition(Strut, "Strut", 10, 1.25, 0.2, Vector3d.Zero, Stack(0.1, 2.5, 2.5), null),
            new PartDefinition(WeakStrut, "Weak strut", 10, 1.25, 0.2, Vector3d.Zero, Stack(0.1, 2.5, 2.5), null, null,
                new Spatium.Core.Structure.StructuralLimits(WeakStrutCompression, 1e9, 1e9, 1e9, 1e9)),
        };

        static AttachNodeDefinition[] Stack(double half, double top, double bottom) => new[] { Top(half, top), Bottom(-half, bottom) };

        static AttachNodeDefinition Top(double z, double size) => new AttachNodeDefinition("stack_top", new Vector3d(0, 0, z), Vector3d.UnitZ, size);

        static AttachNodeDefinition Bottom(double z, double size) => new AttachNodeDefinition("stack_bottom", new Vector3d(0, 0, z), -Vector3d.UnitZ, size);

        static AttachNodeDefinition Radial(string id, double x, double y, double z, double direction = 0) =>
            new AttachNodeDefinition(id, new Vector3d(x, y, z), direction == 0 ? new Vector3d(x, y, 0).Normalized : new Vector3d(direction, 0, 0), 0);

        static AttachNodeDefinition EngineNode(string id, double x, double y) => new AttachNodeDefinition(id, new Vector3d(x, y, -0.5), -Vector3d.UnitZ, 0.9);

        static AttachNodeDefinition[] With(AttachNodeDefinition[] nodes, params AttachNodeDefinition[] more)
        {
            var all = new List<AttachNodeDefinition>(nodes);
            all.AddRange(more);
            return all.ToArray();
        }
    }
}

using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// Test data: a small part set and blueprints built from it (test data, not a second home for game tunables).
    /// Stacks hang down the vehicle's −Z from a pod at the origin; engines thrust along +Z.
    /// </summary>
    public static class TestParts
    {
        public static readonly ResourceId Lox = new ResourceId("lox");
        public static readonly ResourceId Rp1 = new ResourceId("rp1");

        public const double PodMass = 1000;
        public const double TankS2Dry = 500, TankS2Lox = 2100, TankS2Rp1 = 900;
        public const double EngineS2Dry = 300, EngineS2Thrust = 100000, EngineS2IspVac = 340, EngineS2IspSl = 300;
        public const double DecouplerDry = 100, DecouplerImpulse = 5000;
        public const double TankS1Dry = 2000, TankS1Lox = 14000, TankS1Rp1 = 6000;
        public const double EngineS1Dry = 1500, EngineS1Thrust = 600000, EngineS1IspVac = 320, EngineS1IspSl = 280;
        public const double ClampDry = 50;

        // Blueprint instance ids of the two-stage stack.
        public const int Pod = 0, TankS2 = 1, EngineS2 = 2, Decoupler = 3, TankS1 = 4, EngineS1 = 5, Clamp = 6;

        public static PartCatalog Catalog() => new PartCatalog(Definitions());

        public static PartDefinition[] Definitions() => new[]
        {
            new PartDefinition("pod", "Pod", PodMass, 1.0, 2.0, Vector3d.Zero, StackNodes(1.0),
                new IPartModuleDefinition[] { new CommandModuleDefinition(new Vector3d(20000, 20000, 10000), 1, 10) }),
            new PartDefinition("tank-s2", "Upper tank", TankS2Dry, 1.0, 4.0, Vector3d.Zero, StackNodes(2.0),
                new IPartModuleDefinition[] { new TankModuleDefinition(Lox, TankS2Lox), new TankModuleDefinition(Rp1, TankS2Rp1) }),
            new PartDefinition("engine-s2", "Upper engine", EngineS2Dry, 0.8, 2.0, Vector3d.Zero, StackNodes(1.0),
                new IPartModuleDefinition[] { Engine(EngineS2Thrust, EngineS2IspVac, EngineS2IspSl, 0.05, 2) }),
            new PartDefinition("decoupler", "Decoupler", DecouplerDry, 1.0, 0.5, Vector3d.Zero, StackNodes(0.25),
                new IPartModuleDefinition[] { new DecouplerModuleDefinition(DecouplerImpulse, DecouplerSide.Child) }),
            new PartDefinition("tank-s1", "Lower tank", TankS1Dry, 1.5, 10.0, Vector3d.Zero, StackNodes(5.0),
                new IPartModuleDefinition[] { new TankModuleDefinition(Lox, TankS1Lox), new TankModuleDefinition(Rp1, TankS1Rp1) }),
            new PartDefinition("engine-s1", "Lower engine", EngineS1Dry, 1.2, 2.0, Vector3d.Zero, StackNodes(1.0),
                new IPartModuleDefinition[] { Engine(EngineS1Thrust, EngineS1IspVac, EngineS1IspSl, 0.1, 0) }),
            new PartDefinition("clamp", "Hold-down", ClampDry, 0.2, 1.0, Vector3d.Zero, StackNodes(0.5),
                new IPartModuleDefinition[] { new LaunchClampModuleDefinition() }),
            new PartDefinition("engine-lean", "Oxygen-rich engine", EngineS2Dry, 0.8, 2.0, Vector3d.Zero, StackNodes(1.0),
                new IPartModuleDefinition[] { Engine(EngineS2Thrust, EngineS2IspVac, EngineS2IspSl, 0.05, 2, LeanLoxFraction) }),
            new PartDefinition("cyl-a", "Cylinder A", 1000, 1.0, 2.0, Vector3d.Zero, StackNodes(1.0), null),
            new PartDefinition("cyl-b", "Cylinder B", 3000, 1.5, 4.0, Vector3d.Zero, StackNodes(2.0), null),
            new PartDefinition("drag-plate", "Drag plate", DragPlateMass, DragPlateRadius, 0.2, Vector3d.Zero, StackNodes(0.1), null, DragPlateAero),
            new PartDefinition("slab-light", "Light slab", 100, 0.5, 4.0, Vector3d.Zero, StackNodes(2.0), null),
            new PartDefinition("slab-heavy", "Heavy slab", 10000, 0.5, 4.0, Vector3d.Zero, StackNodes(2.0), null),
            new PartDefinition("engine-spool", "Spooling engine", EngineS2Dry, 0.8, 2.0, Vector3d.Zero, StackNodes(1.0),
                new IPartModuleDefinition[] { new EngineModuleDefinition(EngineS2Thrust, EngineS2IspVac, EngineS2IspSl, 0.0,
                    new[] { new PropellantRatio(Lox, 0.7), new PropellantRatio(Rp1, 0.3) }, 0, 2, SpoolTime) }),
        };

        /// <summary>A flat plate (100 kg, r 1 m): C_d 1 on either face at every Mach, no base drag, skin friction or normal force (not a slender body).</summary>
        public const double DragPlateMass = 100, DragPlateRadius = 1.0, DragPlateCd = 1.0;

        public static readonly AeroCoefficients DragPlateAero = new AeroCoefficients(
            new AeroEnd(new MachTable(new[] { 0.0 }, new[] { DragPlateCd })), new AeroEnd(new MachTable(new[] { 0.0 }, new[] { DragPlateCd })),
            new MachTable(new[] { 0.0 }, new[] { 0.0 }), 0, 0, normalForceSlope: 0);

        /// <summary>The spooling engine's spool time (full range), s.</summary>
        public const double SpoolTime = 2.0;

        /// <summary>The oxygen-rich engine's LOX share (the tanks hold 70 % LOX, so LOX runs out first).</summary>
        public const double LeanLoxFraction = 0.8;

        public static EngineModuleDefinition Engine(double thrust, double ispVac, double ispSl, double gimbal, int restarts, double loxFraction = 0.7) =>
            new EngineModuleDefinition(thrust, ispVac, ispSl, 0.0,
                new[] { new PropellantRatio(Lox, loxFraction), new PropellantRatio(Rp1, 1 - loxFraction) }, gimbal, restarts, 0);

        /// <summary>Top (+Z) and bottom (−Z) nodes at ±halfLength.</summary>
        public static AttachNodeDefinition[] StackNodes(double halfLength) => new[]
        {
            new AttachNodeDefinition("top", new Vector3d(0, 0, halfLength), Vector3d.UnitZ, 1.0),
            new AttachNodeDefinition("bottom", new Vector3d(0, 0, -halfLength), -Vector3d.UnitZ, 1.0),
        };

        /// <summary>A part hanging below its parent on the stack axis (its "top" on the parent's "bottom").</summary>
        public static PartPlacement Below(int id, string partId, int parent, double z) =>
            new PartPlacement(id, partId, parent, "top", "bottom", new Vector3d(0, 0, z), QuaternionD.Identity);

        public static PartPlacement Root(int id, string partId) =>
            new PartPlacement(id, partId, -1, null, null, Vector3d.Zero, QuaternionD.Identity);

        public static VehicleBlueprint PodOnly() =>
            new VehicleBlueprint("Pod", new[] { Root(Pod, "pod") }, new BlueprintStage[0]);

        /// <summary>Pod + upper tank + upper engine; one stage igniting the engine.</summary>
        public static VehicleBlueprint SingleStage() => new VehicleBlueprint("Single", new[]
        {
            Root(Pod, "pod"),
            Below(TankS2, "tank-s2", Pod, -3.0),
            Below(EngineS2, "engine-s2", TankS2, -6.0),
        }, new[] { new BlueprintStage(new[] { EngineS2 }) });

        /// <summary><see cref="SingleStage"/> with the oxygen-rich engine.</summary>
        public static VehicleBlueprint SingleStageLean() => new VehicleBlueprint("Lean", new[]
        {
            Root(Pod, "pod"),
            Below(TankS2, "tank-s2", Pod, -3.0),
            Below(EngineS2, "engine-lean", TankS2, -6.0),
        }, new[] { new BlueprintStage(new[] { EngineS2 }) });

        /// <summary>
        /// Two stages: stage 0 releases the clamp and ignites the lower engine; stage 1 fires the decoupler (it stays
        /// with the lower stage) and ignites the upper engine.
        /// </summary>
        public static VehicleBlueprint TwoStage() => new VehicleBlueprint("Two-stage", new[]
        {
            Root(Pod, "pod"),
            Below(TankS2, "tank-s2", Pod, -3.0),
            Below(EngineS2, "engine-s2", TankS2, -6.0),
            Below(Decoupler, "decoupler", EngineS2, -7.25),
            Below(TankS1, "tank-s1", Decoupler, -12.5),
            Below(EngineS1, "engine-s1", TankS1, -18.5),
            Below(Clamp, "clamp", EngineS1, -20.0),
        }, new[]
        {
            new BlueprintStage(new[] { Clamp, EngineS1 }),
            new BlueprintStage(new[] { Decoupler, EngineS2 }),
        });

        /// <summary>Pod + upper tank + the spooling engine; one stage igniting it.</summary>
        public static VehicleBlueprint SpoolingStage() => new VehicleBlueprint("Spooling", new[]
        {
            Root(Pod, "pod"),
            Below(TankS2, "tank-s2", Pod, -3.0),
            Below(EngineS2, "engine-spool", TankS2, -6.0),
        }, new[] { new BlueprintStage(new[] { EngineS2 }) });

        /// <summary>The drag plate alone.</summary>
        public static VehicleBlueprint DragPlate() => new VehicleBlueprint("Plate", new[] { Root(0, "drag-plate") }, new BlueprintStage[0]);

        /// <summary>Two identical 4 m slabs end to end, <paramref name="upper"/> on top of <paramref name="lower"/> (centres at z = 0 and −4).</summary>
        public static VehicleBlueprint Slabs(string upper, string lower) => new VehicleBlueprint("Slabs", new[]
        {
            Root(0, upper),
            Below(1, lower, 0, -4.0),
        }, new BlueprintStage[0]);

        /// <summary>Cylinder A (1000 kg, r 1, L 2) at z = 0 on top of cylinder B (3000 kg, r 1.5, L 4) at z = −3.</summary>
        public static VehicleBlueprint TwoCylinderStack() => new VehicleBlueprint("Stack", new[]
        {
            Root(0, "cyl-a"),
            Below(1, "cyl-b", 0, -3.0),
        }, new BlueprintStage[0]);
    }
}

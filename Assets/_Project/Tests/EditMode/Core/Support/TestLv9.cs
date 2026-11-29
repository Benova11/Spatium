using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Math;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// A hand copy of the shipping LV-9 with the lunar stack (reference-mission spec §2), so the headless fast loop can fly
    /// it. <b>The home of these numbers is the part and vehicle assets</b> built by <c>EditorTools/Content/LunarCatalogueBuilder</c>
    /// and <c>Lv9ContentBuilder</c> (on the art's measured sizes and nodes, copied here); the Unity-side
    /// <c>Lv9AssetMirrorTests</c> catch drift. The LV-1 parts the stack reuses come from <see cref="TestVehicles.Lv1Definitions"/>.
    /// Parts are placed node to node from the capsule (the root, at the origin) down, as the content builder places them.
    /// </summary>
    public static class TestLv9
    {
        /// <summary>The one sizing margin, from its home (the content builders read the same constant).</summary>
        const double G0 = PhysicalConstants.StandardGravity, Margin = Spatium.Core.Sheets.SheetStructureSettings.SizingMargin, SizingG = 4.0;

        /// <summary>Design compressions, N (the builder's <c>LunarCatalogueBuilder.DesignCompression</c>: margin × sizing load).</summary>
        public const double NineMetreTank = Margin * 34 * 2.60e6, StageJoint = Margin * 1.6e6 * SizingG * G0, ThirdStage = Margin * 11.8e6,
            Spacecraft = Margin * 3.3e6, Shroud = Margin * (6e3 * SizingG * G0 + 0.48e6), Service = Margin * 0.85e6,
            Capsule = Margin * 3.9e3 * 15 * G0;

        /// <summary>Methalox per 9 m tank section, kg: π·4.5²·8 m³ at 95 % fill, 832.6 kg/m³.</summary>
        public static readonly double NineMetreSectionPropellant = System.Math.PI * 4.5 * 4.5 * 8.0 * 0.95 * 832.6;

        public const double LanderPropellant = 42772, ServicePropellant = 12228;
        public const double HeavyThrust = 2.60e6, HeavyIspVac = 350, HeavyIspSl = 327;
        public const double LanderThrust = 150000, LanderIspVac = 355, LanderIspSl = 240;

        public const int FirstStageTanks = 11, SecondStageTanks = 3;

        /// <summary>The payload marker (<c>Lv9ContentBuilder.AscentStageLimit</c>): the ascent fires through the third-stage ignition.</summary>
        public const int AscentStageLimit = 6;
        public static readonly int[] SecondStageEngineNodes = { 0, 1, 2, 3, 4, 8, 12 };

        // Instance ids, as Lv9ContentBuilder assigns them.
        public const int Capsule1 = 1, HeatShield = 2, Service3 = 3, ReturnEngine = 4, Lander = 5, DescentEngine = 6, Decoupler = 7,
            S3TopTank = 8, S3Tank = 9, S3Engine = 10, Adapter = 11, ShroudId = 12, S2Mount = 13, Interstage = 14, S1Mount = 15,
            FirstWing = 20, Antenna = 22, FirstQuad = 23, FirstLeg = 30, FirstS2Tank = 40, FirstS2Engine = 50, FirstS1Tank = 60, FirstS1Engine = 100;

        /// <summary>The capsule's centre of mass on its part, m (<c>LunarCatalogueBuilder.Capsule</c>: toward the shield, and the lateral trim offset +Y).</summary>
        /// <para>M6: the 60 kg of RCS propellant left the dry mass for tanks (resources sit on the part's axis, at its centre when full), so the
        /// dry centre moves to keep the loaded capsule's where it was (3,325 kg at −0.70 / 0.0914 m): −0.70 × 3,325 / 3,268.2 and
        /// 0.0914 × 3,325 / 3,268.2 — the trim (L/D 0.30, brief §D) unchanged.</para>
        public const double CapsuleAxialCentreOfMass = -0.70 * 3325 / CapsuleDry, CapsuleLateralCentreOfMass = 0.0914 * 3325 / CapsuleDry;

        /// <summary>The heat shield's ablator (<c>LunarCatalogueBuilder.Capsule</c>), kg.</summary>
        public static readonly ResourceId Ablator = new ResourceId("ablator");

        public const double AblatorMass = 170;

        /// <summary>The capsule crew's sustained limit, g₀, and its tolerance, s (<c>LunarCatalogueBuilder.Capsule.CrewLimitG</c>).</summary>
        public const double CrewLimitG = 12, CrewLimitTolerance = 1;

        /// <summary>The capsule's command module, its two parachute sets and its hull limits (<c>LunarCatalogueBuilder.Capsule.Drogues/Mains/Hull</c>).</summary>
        /// <summary>
        /// The capsule's command module (no torque of its own since M6: its twelve thrusters replace the stand-in), its two parachute
        /// sets, its hull limits and its systems (<see cref="TestSystems.CapsuleSystems"/>: sealed RCS, reserves, battery, cabin, loads, omni).
        /// </summary>
        public static IPartModuleDefinition[] CapsuleModules()
        {
            var modules = new List<IPartModuleDefinition>
            {
                new CommandModuleDefinition(Vector3d.Zero, 2, 20, CrewLimitG * PhysicalConstants.StandardGravity, CrewLimitTolerance),
                Drogues(2),
                Mains(3),
                new HullImpactModuleDefinition(4, 9, 11, 15),
            };
            modules.AddRange(TestSystems.CapsuleSystems());
            return modules.ToArray();
        }

        /// <summary>
        /// Dry masses, kg (RM §2.1, §9): the capsule's 3,325 less its 60 kg of RCS propellant (now in tanks) plus the 3.2 kg of LiOH the brief
        /// adds (its stores' 15 + 3.2 kg stay in the dry mass: consumed mass is kept as waste); the service's 2,944 less 400 kg of RCS plus 4 kg of LiOH.
        /// </summary>
        public const double CapsuleDry = 3325 - TestSystems.CapsuleRcs + TestSystems.CapsuleLiOH, ServiceDry = 2944 - TestSystems.ServiceRcs + (TestSystems.ServiceLiOH - 38);

        /// <summary>Drogues: D₀ 4.0 m, C_D 0.55; q ≤ 10 kPa, Mach ≤ 0.9, below 10 km; reefed 40 % for 6 s; auto at 7 km; risers at the apex.</summary>
        public static ParachuteModuleDefinition Drogues(int canopies) => new ParachuteModuleDefinition("Drogue", 0, canopies, 0.55 * System.Math.PI * 2.0 * 2.0, 4.0, 8,
            0.40, 6, new ParachuteDeployLimits(10_000, 0.9, 0, 10_000), 7_000, new Vector3d(0, 0, 1.2));

        /// <summary>Mains: D₀ 21.3 m, cluster C_D 0.78; q ≤ 4 kPa, Mach ≤ 0.9, 2–10 km; reefed 10 % for 8 s; auto at 3 km; risers at the apex.</summary>
        public static ParachuteModuleDefinition Mains(int canopies) => new ParachuteModuleDefinition("Main", 1, canopies, 0.78 * System.Math.PI * 10.65 * 10.65, 21.3, 8,
            0.10, 8, new ParachuteDeployLimits(4_000, 0.9, 2_000, 10_000), 3_000, new Vector3d(0, 0, 1.2));

        /// <summary>The batch-2 parts as the content builder authors them on the measured art.</summary>
        public static PartDefinition[] Definitions()
        {
            const double tank9 = 4.7178, mount9 = 4.9738;
            return new[]
            {
                new PartDefinition("capsule_2m5", "capsule_2m5", CapsuleDry, 1.2761, 2.4, new Vector3d(0, CapsuleLateralCentreOfMass, CapsuleAxialCentreOfMass),
                    Nodes(Stack("stack_bottom", -1.2, -1, 2.5), Stack("stack_top", 1.2, 1, 1.25)), CapsuleModules(), AeroCoefficients.BluntNose,
                    StructuralLimitRules.ForDesignCompression(1.2761, 2.4, CapsuleModules(), Capsule)),
                Sized("heatshield_2m5", 400, 1.25, 0.3387, Nodes(Stack("stack_bottom", 0.10935, -1, 2.5), Stack("stack_top", 0.16935, 1, 2.5)), AeroCoefficients.HeatShield, Capsule,
                    new DecouplerModuleDefinition(2000, DecouplerSide.Parent), new TankModuleDefinition(Ablator, AblatorMass, 0),
                    new HeatShieldModuleDefinition(Ablator, 3300, 3e7)),
                Sized("service_3m7", ServiceDry, 1.9271, 3.4, ServiceNodes(), null, Service, Methalox(ServicePropellant, 0, new List<IPartModuleDefinition>(TestSystems.ServiceSystems()).ToArray())),
                Plain("engine_lander", 280, 0.566, 1.9241, Nodes(Stack("stack_top", 0.93795, 1, 1.25)), null,
                    Engine(LanderThrust, LanderIspVac, LanderIspSl, 0.20, 6, 9, 1.0), TestSystems.Loads(new LoadEntry(800, LoadCondition.Firing, LoadPhase.Any))),
                Plain("solar_wing", 40, 6.72, 1.0, Nodes(Attach(0)), AeroCoefficients.Stowed, TestSystems.Wing()),
                Plain("antenna_hga", 25, 1.5003, 0.92, Nodes(Attach(0)), AeroCoefficients.Stowed, TestSystems.HighGain(),
                    TestSystems.Loads(new LoadEntry(120, LoadCondition.Deployed, LoadPhase.Any))),
                Plain("rcs_quad", 20, 0.3511, 0.52, Nodes(Attach(0)), null,
                    new AttitudeThrusterModuleDefinition(1, TestSystems.RcsThrust, 0, 0, TestSystems.Propulsion(SupplyOrder.Primary))),
                Sized("lander_descent_3m7", 4722, 2.523, 4.9, LanderNodes(), null, Spacecraft,
                    Methalox(LanderPropellant, 0, new DecouplerModuleDefinition(5000, DecouplerSide.Child), TestSystems.Loads(new LoadEntry(80, LoadCondition.Always, LoadPhase.Any),
                        new LoadEntry(150, LoadCondition.Descent, LoadPhase.Any), new LoadEntry(200, LoadCondition.Surface, LoadPhase.Any)))),
                Plain("leg_lander", 110, 3.72, 3.4815, Nodes(Attach(1.60075)), AeroCoefficients.Stowed,
                    // The sidecar's mechanism: k, c, stroke, strut axis; the pad 3.3415 m below the hinge at 3.27 m out
                    // (part frame: −3.3415 + 1.60075; with the hinge at r 2.23 the pads stand 5.5 m from the axis).
                    new LandingLegModuleDefinition(1.0e5, 3.75e4, 0.7, new Vector3d(3.27, 0, -1.74075), new Vector3d(0.7267, 0, -0.687), 10.0, 150e3)),
                Sized("decoupler_3m7", 300, 1.85, 1.0, Nodes(Stack("stack_bottom", -0.5, -1, 3.7), Stack("stack_top", 0.5, 1, 3.7)), null, Spacecraft,
                    new DecouplerModuleDefinition(3e4, DecouplerSide.Child)),
                Sized("fairing_lander_5m2", 6000, 2.6, 9.5, Nodes(Stack("stack_bottom", -4.75, -1, 3.7)), AeroCoefficients.ConicalTransition(1.85, 2.6, 9.5), Shroud,
                    new DecouplerModuleDefinition(2e4, DecouplerSide.Child)),
                Sized("adapter_9m_3m7", 5000, 4.5, 7.0, Nodes(Stack("stack_bottom", -3.5, -1, 9.0), Stack("stack_top", 3.5, 1, 3.7)),
                    AeroCoefficients.ConicalTransition(1.85, 4.5, 7.0), ThirdStage, new DecouplerModuleDefinition(1.5e5, DecouplerSide.Child)),
                Sized("tank_9m_l8", 26500, tank9, 8.0, Nodes(Stack("stack_bottom", -4.0, -1, 9.0), Stack("stack_top", 4.0, 1, 9.0)), null, NineMetreTank,
                    Methalox(NineMetreSectionPropellant, TankModuleDefinition.DefaultUllagePressure)),
                Sized("mount_9m_7", 8000, mount9, 4.5, MountNodes(SecondStageEngineNodes), null, StageJoint,
                    Concat(new IPartModuleDefinition[] { new AttitudeThrusterModuleDefinition(4, 2000, 4.5, -2.25, TestSystems.Propulsion(SupplyOrder.Primary)) },
                        TestSystems.RcsTanks(TestSystems.S2Rcs))),
                new PartDefinition("mount_9m_34", "Thrust structure, 34 engines", 14000, mount9, 4.5, Vector3d.Zero, MountNodes(AllEngines()),
                    new IPartModuleDefinition[] { new LaunchClampModuleDefinition() }),
                Sized("interstage_9m", 8000, tank9, 7.0, Nodes(Stack("stack_bottom", -3.5, -1, 9.0), Stack("stack_top", 3.5, 1, 9.0)), null, StageJoint,
                    new DecouplerModuleDefinition(1.0e6, DecouplerSide.Child)),
                Plain("engine_heavy", 1700, 0.869, 3.1129, Nodes(Stack("stack_top", 1.54355, 1, 1.25)), null,
                    Engine(HeavyThrust, HeavyIspVac, HeavyIspSl, 0.40, 6, 1, 3.0)),
            };
        }

        /// <summary>Every part LV-9 flies: the batch-2 parts and the LV-1 parts its third stage reuses.</summary>
        public static PartCatalog Catalog()
        {
            var all = new List<PartDefinition>(Definitions());
            all.AddRange(TestVehicles.Lv1Definitions());
            return new PartCatalog(all);
        }

        /// <summary>
        /// LV-9 with the lunar stack, placed node to node, with its thirteen stages (Lv9ContentBuilder): the last the capsule's parachutes
        /// (its "deploy" stage action; the barometric rule deploys them anyway).
        /// </summary>
        public static VehicleBlueprint Lv9(PartCatalog catalog)
        {
            var parts = new List<PartPlacement> { new PartPlacement(Capsule1, "capsule_2m5", -1, "", "", Vector3d.Zero, QuaternionD.Identity) };
            Mount(catalog, parts, HeatShield, "heatshield_2m5", "stack_top", Capsule1, "stack_bottom");
            Mount(catalog, parts, Service3, "service_3m7", "stack_top", HeatShield, "stack_bottom");
            Mount(catalog, parts, ReturnEngine, "engine_lander", "stack_top", Service3, "engine_0");
            Mount(catalog, parts, FirstWing, "solar_wing", "attach", Service3, "radial_0");
            Mount(catalog, parts, FirstWing + 1, "solar_wing", "attach", Service3, "radial_1");
            Mount(catalog, parts, Antenna, "antenna_hga", "attach", Service3, "radial_2");
            for (int i = 0; i < 4; i++)
            {
                Mount(catalog, parts, FirstQuad + i, "rcs_quad", "attach", Service3, "radial_" + (3 + i));
            }

            Mount(catalog, parts, Lander, "lander_descent_3m7", "stack_top", Service3, "stack_bottom");
            Mount(catalog, parts, DescentEngine, "engine_lander", "stack_top", Lander, "engine_0");
            for (int i = 0; i < 4; i++)
            {
                Mount(catalog, parts, FirstLeg + i, "leg_lander", "attach", Lander, "radial_" + i);
            }

            Mount(catalog, parts, Decoupler, "decoupler_3m7", "stack_top", Lander, "stack_bottom");
            Mount(catalog, parts, ShroudId, "fairing_lander_5m2", "stack_bottom", Decoupler, "stack_bottom");
            Mount(catalog, parts, S3TopTank, "tank_3m7_l16", "stack_top", Decoupler, "stack_bottom");
            Mount(catalog, parts, S3Tank, "tank_3m7_l6_upper", "stack_top", S3TopTank, "stack_bottom");
            Mount(catalog, parts, S3Engine, "engine_vacuum", "stack_top", S3Tank, "engine_0");
            Mount(catalog, parts, Adapter, "adapter_9m_3m7", "stack_top", S3Tank, "stack_bottom");
            int above = Adapter;
            for (int i = 0; i < SecondStageTanks; i++)
            {
                Mount(catalog, parts, FirstS2Tank + i, "tank_9m_l8", "stack_top", above, "stack_bottom");
                above = FirstS2Tank + i;
            }

            Mount(catalog, parts, S2Mount, "mount_9m_7", "stack_top", above, "stack_bottom");
            var s2 = new List<int>();
            for (int i = 0; i < SecondStageEngineNodes.Length; i++)
            {
                Mount(catalog, parts, FirstS2Engine + i, "engine_heavy", "stack_top", S2Mount, "engine_" + SecondStageEngineNodes[i]);
                s2.Add(FirstS2Engine + i);
            }

            Mount(catalog, parts, Interstage, "interstage_9m", "stack_top", S2Mount, "stack_bottom");
            above = Interstage;
            for (int i = 0; i < FirstStageTanks; i++)
            {
                Mount(catalog, parts, FirstS1Tank + i, "tank_9m_l8", "stack_top", above, "stack_bottom");
                above = FirstS1Tank + i;
            }

            Mount(catalog, parts, S1Mount, "mount_9m_34", "stack_top", above, "stack_bottom");
            var s1 = new List<int>();
            for (int i = 0; i < 34; i++)
            {
                Mount(catalog, parts, FirstS1Engine + i, "engine_heavy", "stack_top", S1Mount, "engine_" + i);
                s1.Add(FirstS1Engine + i);
            }

            return new VehicleBlueprint("LV-9", parts, new[]
            {
                new BlueprintStage(s1, "BOOST"), new BlueprintStage(new[] { S1Mount }), new BlueprintStage(new[] { Interstage }), new BlueprintStage(s2, "CORE"),
                new BlueprintStage(new[] { ShroudId }, "SHROUD"), new BlueprintStage(new[] { Adapter }), new BlueprintStage(new[] { S3Engine }, "TLI"),
                new BlueprintStage(new[] { Decoupler }), new BlueprintStage(new[] { DescentEngine }, "DESCENT"), new BlueprintStage(new[] { Lander }),
                new BlueprintStage(new[] { ReturnEngine }, "RETURN"), new BlueprintStage(new[] { HeatShield }, "CAPSULE"), new BlueprintStage(new[] { Capsule1 }),
            }, ascentStageLimit: AscentStageLimit);
        }

        /// <summary>The spacecraft (capsule, service module, lander with its legs) above the decoupler on the third stage.</summary>
        static readonly int[] SpacecraftParts =
        {
            Capsule1, HeatShield, Service3, ReturnEngine, FirstWing, FirstWing + 1, Antenna, FirstQuad, FirstQuad + 1, FirstQuad + 2, FirstQuad + 3,
            Lander, DescentEngine, FirstLeg, FirstLeg + 1, FirstLeg + 2, FirstLeg + 3,
        };

        /// <summary>
        /// What LV-9 leaves in the parking orbit (its activations 0–6 fired: S1, clamps, interstage, S2, shroud, adapter, S3 ignition):
        /// the third stage under the spacecraft, with the rest of the stage list — S3's engine (to light), the S3 separation, the
        /// descent engine, the lander separation, the return engine, the heat shield — and the marker on S3's ignition.
        /// </summary>
        public static VehicleBlueprint UpperStack(PartCatalog catalog)
        {
            var keep = new List<int>(SpacecraftParts) { Decoupler, S3TopTank, S3Tank, S3Engine };
            return Subset(Lv9(catalog), "LV-9 upper stack", keep, new[]
            {
                new BlueprintStage(new[] { S3Engine }), new BlueprintStage(new[] { Decoupler }), new BlueprintStage(new[] { DescentEngine }),
                new BlueprintStage(new[] { Lander }), new BlueprintStage(new[] { ReturnEngine }), new BlueprintStage(new[] { HeatShield }),
            }, 0);
        }

        /// <summary>The spacecraft after the third stage has gone: descent engine (to light), lander separation, return engine, heat shield.</summary>
        public static VehicleBlueprint LanderStack(PartCatalog catalog) =>
            Subset(Lv9(catalog), "LV-9 lander stack", new List<int>(SpacecraftParts), new[]
            {
                new BlueprintStage(new[] { DescentEngine }), new BlueprintStage(new[] { Lander }), new BlueprintStage(new[] { ReturnEngine }),
                new BlueprintStage(new[] { HeatShield }),
            }, VehicleBlueprint.AllStages);

        /// <summary>The capsule and its heat shield alone, as they enter after the return stage's jettison (M5 brief §C).</summary>
        public static VehicleBlueprint CapsuleStack(PartCatalog catalog) =>
            Subset(Lv9(catalog), "LV-9 capsule", new List<int> { Capsule1, HeatShield }, new BlueprintStage[0], VehicleBlueprint.AllStages);

        /// <summary>
        /// The return stack: the capsule and shield on the service stage with its engine, wings, antenna and RCS quads, the last stage
        /// the heat shield's separation (M5 brief §C: jettison at EI − 15 min).
        /// </summary>
        public static VehicleBlueprint ReturnStack(PartCatalog catalog) =>
            Subset(Lv9(catalog), "LV-9 return stack", new List<int>
            {
                Capsule1, HeatShield, Service3, ReturnEngine, FirstWing, FirstWing + 1, Antenna, FirstQuad, FirstQuad + 1, FirstQuad + 2, FirstQuad + 3,
            }, new[] { new BlueprintStage(new[] { HeatShield }) }, VehicleBlueprint.AllStages);

        static VehicleBlueprint Subset(VehicleBlueprint full, string name, List<int> keep, BlueprintStage[] stages, int ascentStageLimit)
        {
            var parts = new List<PartPlacement>();
            foreach (PartPlacement part in full.Parts)
            {
                if (keep.Contains(part.InstanceId))
                {
                    parts.Add(part);
                }
            }

            return new VehicleBlueprint(name, parts, stages, ascentStageLimit);
        }

        /// <summary>The builder's rule: node meets node; a radial part spun about Z until its node faces back along the host's.</summary>
        static void Mount(PartCatalog catalog, List<PartPlacement> parts, int id, string partId, string node, int parentId, string parentNode)
        {
            PartPlacement parent = parts.Find(p => p.InstanceId == parentId);
            catalog.Get(partId).TryGetAttachNode(node, out AttachNodeDefinition mine);
            catalog.Get(parent.PartId).TryGetAttachNode(parentNode, out AttachNodeDefinition theirs);
            double spin = System.Math.Abs(mine.Direction.Z) < 0.5
                ? System.Math.Atan2(-theirs.Direction.Y, -theirs.Direction.X) - System.Math.Atan2(mine.Direction.Y, mine.Direction.X)
                : 0;
            QuaternionD rotation = QuaternionD.AxisAngle(Vector3d.UnitZ, spin);
            parts.Add(new PartPlacement(id, partId, parentId, node, parentNode, parent.Position + theirs.Position - rotation.Rotate(mine.Position), rotation));
        }

        static PartDefinition Sized(string id, double dry, double radius, double length, AttachNodeDefinition[] nodes, AeroCoefficients aero,
            double designCompression, params IPartModuleDefinition[] modules) =>
            new PartDefinition(id, id, dry, radius, length, Vector3d.Zero, nodes, modules, aero,
                StructuralLimitRules.ForDesignCompression(radius, length, modules, designCompression));

        static PartDefinition Plain(string id, double dry, double radius, double length, AttachNodeDefinition[] nodes, AeroCoefficients aero,
            params IPartModuleDefinition[] modules) =>
            new PartDefinition(id, id, dry, radius, length, Vector3d.Zero, nodes, modules, aero);

        static IPartModuleDefinition[] Methalox(double propellant, double ullagePressure, params IPartModuleDefinition[] more)
        {
            var modules = new List<IPartModuleDefinition>
            {
                new TankModuleDefinition(TestParts.Lox, propellant * TestVehicles.Lv1Lox, ullagePressure),
                new TankModuleDefinition(TestVehicles.Ch4, propellant * TestVehicles.Lv1Ch4, ullagePressure),
            };
            modules.AddRange(more);
            return modules.ToArray();
        }

        static EngineModuleDefinition Engine(double thrust, double ispVac, double ispSl, double minThrottle, double gimbalDegrees, int restarts, double spool) =>
            new EngineModuleDefinition(thrust, ispVac, ispSl, minThrottle,
                new[] { new PropellantRatio(TestParts.Lox, TestVehicles.Lv1Lox), new PropellantRatio(TestVehicles.Ch4, TestVehicles.Lv1Ch4) },
                gimbalDegrees * MathD.DegreesToRadians, restarts, spool);

        static AttachNodeDefinition[] Nodes(params AttachNodeDefinition[] nodes) => nodes;

        static IPartModuleDefinition[] Concat(IPartModuleDefinition[] a, IPartModuleDefinition[] b)
        {
            var all = new List<IPartModuleDefinition>(a);
            all.AddRange(b);
            return all.ToArray();
        }

        static AttachNodeDefinition Stack(string id, double z, double direction, double size) =>
            new AttachNodeDefinition(id, new Vector3d(0, 0, z), new Vector3d(0, 0, direction), size);

        static AttachNodeDefinition Node(string id, double x, double y, double z, double dx, double dy, double size) =>
            new AttachNodeDefinition(id, new Vector3d(x, y, z), new Vector3d(dx, dy, 0), size);

        static AttachNodeDefinition Attach(double z) => Node("attach", 0, 0, z, -1, 0, 0.5);

        static AttachNodeDefinition[] ServiceNodes()
        {
            // The RCS hard-points sit at 22.5° + k·90° on the 1.85 m flank (clear of the stowed footpads): cos and sin of 22.5°.
            const double a = 0.92388, b = 0.38268, ra = 1.7092, rb = 0.7080;
            return new[]
            {
                Stack("stack_bottom", -1.7, -1, 3.7), Stack("stack_top", 1.7, 1, 2.5),
                new AttachNodeDefinition("engine_0", new Vector3d(0, 0, -0.8), -Vector3d.UnitZ, 1.25),
                Node("radial_0", 1.85, 0, 0.0, 1, 0, 0.5), Node("radial_1", -1.85, 0, 0.0, -1, 0, 0.5), Node("radial_2", 0, -1.85, 0.25, 0, -1, 0.5),
                Node("radial_3", ra, rb, 0.4, a, b, 0.5), Node("radial_4", -rb, ra, 0.4, -b, a, 0.5), Node("radial_5", -ra, -rb, 0.4, -a, -b, 0.5),
                Node("radial_6", rb, -ra, 0.4, b, -a, 0.5), Node("radial_7", 0, 1.85, -0.95, 0, 1, 0.5),
            };
        }

        static AttachNodeDefinition[] LanderNodes()
        {
            const double d = 0.70711, c = 1.5769;
            return new[]
            {
                Stack("stack_bottom", -2.45, -1, 3.7), Stack("stack_top", 2.45, 1, 3.7),
                new AttachNodeDefinition("engine_0", new Vector3d(0, 0, -1.5), -Vector3d.UnitZ, 1.25),
                Node("radial_0", c, c, -0.52, d, d, 0.5), Node("radial_1", -c, c, -0.52, -d, d, 0.5),
                Node("radial_2", -c, -c, -0.52, -d, -d, 0.5), Node("radial_3", c, -c, -0.52, d, -d, 0.5),
            };
        }

        static int[] AllEngines()
        {
            var all = new int[34];
            for (int i = 0; i < all.Length; i++)
            {
                all[i] = i;
            }

            return all;
        }

        /// <summary>
        /// The 9 m thrust structure's stack nodes at ±2.25 m and its engine positions on the plane 0.15 m above its centre, in
        /// rings of 4 (±0.6718, ±0.6718), 12 (r 2.55 m at 15° + k·30°) and 18 (r 3.84 m at k·20°); <paramref name="engines"/> picks them.
        /// </summary>
        static AttachNodeDefinition[] MountNodes(int[] engines)
        {
            var nodes = new List<AttachNodeDefinition> { Stack("stack_bottom", -2.25, -1, 9.0), Stack("stack_top", 2.25, 1, 9.0) };
            foreach (int i in engines)
            {
                double x, y;
                if (i < 4)
                {
                    x = (i == 0 || i == 3 ? 1 : -1) * 0.6718;
                    y = (i < 2 ? 1 : -1) * 0.6718;
                }
                else
                {
                    double radius = i < 16 ? 2.55 : 3.84;
                    double angle = (i < 16 ? 15.0 + 30.0 * (i - 4) : 20.0 * (i - 16)) * MathD.DegreesToRadians;
                    x = radius * System.Math.Cos(angle);
                    y = radius * System.Math.Sin(angle);
                }

                nodes.Add(new AttachNodeDefinition("engine_" + i, new Vector3d(x, y, 0.15), -Vector3d.UnitZ, 1.25));
            }

            return nodes.ToArray();
        }
    }
}

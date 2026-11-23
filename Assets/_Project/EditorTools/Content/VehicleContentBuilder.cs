using System.Collections.Generic;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// Seeds the first part catalogue and the launch vehicle ("LV-1", a two-stage methalox launcher of the 3.7 m family:
    /// three 16 m tanks on nine boosters, lift-off thrust-to-weight 1.44). Propellant loads are what the tanks hold
    /// (<see cref="TankGeometry"/>: a 3.7 m barrel with √2:1 domes, less 3 % ullage) at the bulk density of LOX
    /// (1141 kg/m³) and liquid CH4 (422 kg/m³) at O/F 3.6, 832.6 kg/m³: a 16 m tank 131.4 t, the 8 m 61.9 t, the 6 m upper
    /// 44.5 t. With them the reference payload is 15.35 t (it reaches 200 × 200 km with ≈ 180 m/s to spare; 15.5 t before the upper stage's
    /// 150 kg of MMH/NTO, M6). Tanks are
    /// held at 2.5 bar. Joint limits: each part on the load path is sized to a design compression (Core's
    /// <c>StructuralLimitRules.ForDesignCompression</c>), <see cref="SizingMargin"/> × its sizing load (the larger of its
    /// nominal-ascent peak and its load at a design qα of 3,500 Pa·rad at max-Q; the booster tanks also for full gimbal at
    /// max-Q); see <see cref="DesignCompression"/>.
    /// Assets are the home of their numbers once created; this creates what is missing, or overwrites with
    /// <c>-forceContent</c>. Sizes are provisional until the art import measures the meshes. The headless mission tests fly a
    /// mirror of these numbers (<c>Tests/EditMode/Core/Support/TestVehicles.Lv1</c>): change both together. Aerodynamics
    /// (<see cref="AeroShapeTable"/>): the fairing is a tangent-ogive nose; everything else is a flat-ended cylinder with
    /// turbulent skin friction — tanks, interstage, adapter and mount on the stack's side, the engines' small faces in the
    /// stack's wake (the shadowing leaves them no windward face), the payload enclosed by the fairing. (The payload adapter
    /// is a 3.7 m ring inside the fairing, not a conical transition.)
    /// </summary>
    public static class VehicleContentBuilder
    {
        const string Data = "Assets/_Project/ScriptableObjects/";
        public const string PartLibraryPath = Data + "Parts/PartLibrary.asset";
        public const string LaunchVehiclePath = Data + "Vehicles/LV1.asset";
        public const string CameraRigPath = Data + "Config/CameraRigSettings.asset";
        public const string FlightControlPath = Data + "Config/FlightControlSettings.asset";
        public const string MapSettingsPath = Data + "Config/MapSettings.asset";

        // Methalox at a mixture ratio of 3.6 (oxidiser : fuel by mass), its bulk density, and the 3.7 m family's barrel radius.
        const double LoxFraction = 3.6 / 4.6;
        const double Ch4Fraction = 1.0 / 4.6;
        const double BulkDensity = 832.6;
        const double BarrelRadius = 1.85;

        /// <summary>
        /// The one sizing margin: a part's design compression (failure) over its sizing load. It is Core's ultimate factor
        /// (<c>StructuralLimitRules.UltimateFactor</c>, 1.4: failure over design limit) times ≈ 1.07 of headroom, so a part's
        /// design limit sits ≈ 7 % above the load it was sized for — the nominal ascent and the design-qα case stay just
        /// under the HUD's design-limit caution, and failure is 1.5 × away. The lunar parts use it too (<see cref="LunarCatalogueBuilder"/>).
        /// </summary>
        internal const double SizingMargin = 1.5;

        /// <summary>
        /// Sizing loads, N: the larger of the part's nominal-ascent peak equivalent compression (N − P + M·N_c/M_b) and its
        /// load at qα = 3,500 Pa·rad at max-Q, from the headless LV-1 flights, rounded up so that the design compression is a
        /// round figure — hence the thirds (the booster tanks for full gimbal at max-Q: 8.2 MN flown, sized at 8.33 MN). The
        /// upper tank is also LV-9's third-stage base: it is sized to that case (<see cref="LunarCatalogueBuilder.SizingLoad.ThirdStage"/>;
        /// on LV-1 its pressure carries the flight loads).
        /// </summary>
        static class SizingLoad
        {
            public const double PayloadAdapter = 0.8e6, Fairing = 566_666.67, UpperTank = LunarCatalogueBuilder.SizingLoad.ThirdStage, Interstage = 3.0e6,
                BoosterTank = 8_333_333.33;
        }

        /// <summary>
        /// Design compressions (failure in compression), N: <see cref="SizingMargin"/> × <see cref="SizingLoad"/>. Unnamed
        /// parts (payload simulator, engines, mount) use Core's fallback rule.
        /// </summary>
        static class DesignCompression
        {
            public const double PayloadAdapter = SizingMargin * SizingLoad.PayloadAdapter, Fairing = SizingMargin * SizingLoad.Fairing,
                UpperTank = SizingMargin * SizingLoad.UpperTank, Interstage = SizingMargin * SizingLoad.Interstage,
                BoosterTank = SizingMargin * SizingLoad.BoosterTank;
        }

        [MenuItem("Spatium/Content/Build vehicles")]
        public static void Build()
        {
            BuildParts();
            ArtImportBuilder.Build();
            BuildVehicles();
        }

        /// <summary>Step 1: settings and the part catalogue's physical data.</summary>
        public static void BuildParts()
        {
            ContentUtil.LoadOrCreate<CameraRigSettings>(CameraRigPath, out _);
            ContentUtil.LoadOrCreateSettings<FlightControlSettings>(FlightControlPath);
            ContentUtil.LoadOrCreate<Spatium.Gameplay.Map.MapSettings>(MapSettingsPath, out _);

            var parts = new List<PartAsset>
            {
                Part("adapter_payload_3m7", "Payload adapter and avionics", "command", 1000, 1.85, 1.2, Stack(1.2, 3.7, 2.5),
                    new List<PartModuleData> { new CommandModuleData { torquePitch = 40000, torqueYaw = 40000, torqueRoll = 20000, crewSeats = 0, controlPriority = 10 } },
                    designCompression: DesignCompression.PayloadAdapter),
                // The reference payload: a mass simulator inside the fairing (no art: drawn as a placeholder cylinder).
                Part("payload_mass_sim", "Payload mass simulator", "payload", 15350, 1.25, 4.0, Stack(4.0, 2.5, 2.5), new List<PartModuleData>()),
                // Jettisoned in one piece for now: a decoupler that leaves with the fairing.
                Part("fairing_3m7", "Payload fairing", "structure", 1900, 1.85, 9.0, Stack(9.0, 3.7, 3.7),
                    new List<PartModuleData> { new DecouplerModuleData { ejectionImpulse = 3000, staysWithParent = false } }, AeroShapeTable.OgiveNose,
                    DesignCompression.Fairing),
                Part("tank_3m7_l6_upper", "Upper-stage tank", "tank", 4000, 1.85, 6.0, Stack(6.0, 3.7, 3.7),
                    WithThrusters(Methalox(TankGeometry.Capacity(BarrelRadius, 6.0, BulkDensity)), UpperStageThrusters), designCompression: DesignCompression.UpperTank),
                Part("engine_vacuum", "Vacuum engine", "engine", 550, 1.3, 4.2, Stack(4.2, 1.25, 0),
                    new List<PartModuleData> { Engine(930000, 363, 100, 0.4, 4, 3, 2.0) }),
                Part("interstage_3m7", "Interstage", "decoupler", 1500, 1.85, 5.0, Stack(5.0, 3.7, 3.7),
                    new List<PartModuleData> { new DecouplerModuleData { ejectionImpulse = 60000, staysWithParent = false } },
                    designCompression: DesignCompression.Interstage),
                Part("tank_3m7_l16", "Propellant tank 16 m", "tank", 9000, 1.85, 16.0, Stack(16.0, 3.7, 3.7),
                    Methalox(TankGeometry.Capacity(BarrelRadius, 16.0, BulkDensity)), designCompression: DesignCompression.BoosterTank),
                // Not on LV-1; sized as the 16 m tank it would replace.
                Part("tank_3m7_l8", "Propellant tank 8 m", "tank", 4800, 1.85, 8.0, Stack(8.0, 3.7, 3.7),
                    Methalox(TankGeometry.Capacity(BarrelRadius, 8.0, BulkDensity)), designCompression: DesignCompression.BoosterTank),
                Part("mount_3m7_9", "Thrust structure, nine engines", "structure", 2500, 1.85, 2.0, Stack(2.0, 3.7, 3.7),
                    new List<PartModuleData> { new LaunchClampModuleData() }),
                Part("engine_booster", "Booster engine", "engine", 470, 0.46, 2.8, Stack(2.8, 1.25, 0),
                    new List<PartModuleData> { Engine(850000, 327, 300, 0.4, 5, 3, 1.5) }),
            };
            // The lunar mission's parts (the 9 m launcher family and the spacecraft): LunarCatalogueBuilder.
            parts.AddRange(LunarCatalogueBuilder.Parts());

            var library = ContentUtil.LoadOrCreate<PartLibraryAsset>(PartLibraryPath, out bool libraryCreated);
            if (libraryCreated || ContentUtil.Force)
            {
                library.EditorAuthor(parts);
                EditorUtility.SetDirty(library);
            }

            AssetDatabase.SaveAssets();
        }

        /// <summary>Step 3, after the art import has measured the parts: the pre-assembled vehicles.</summary>
        public static void BuildVehicles()
        {
            var vehicle = ContentUtil.LoadOrCreate<VehicleBlueprintAsset>(LaunchVehiclePath, out _);

            // LV-1, assembled node to node from the payload adapter down. Always rebuilt: it depends on the parts' measured sizes.
            var parts = new List<VehicleBlueprintAsset.Placement>();
            VehicleBlueprintAsset.Placement adapter = Root(parts, 1, "adapter_payload_3m7");
            // The fairing stands on the same plane as the adapter and encloses it and the payload.
            Attach(parts, 2, "fairing_3m7", "stack_bottom", adapter, "stack_bottom");
            Attach(parts, 18, "payload_mass_sim", "stack_bottom", adapter, "stack_top");
            VehicleBlueprintAsset.Placement upperTank = Attach(parts, 3, "tank_3m7_l6_upper", "stack_top", adapter, "stack_bottom");
            Attach(parts, 4, "engine_vacuum", "stack_top", upperTank, HasNode(upperTank.part, "engine_0") ? "engine_0" : "stack_bottom", sink: HasNode(upperTank.part, "engine_0") ? 0.0 : 0.3);
            VehicleBlueprintAsset.Placement interstage = Attach(parts, 5, "interstage_3m7", "stack_top", upperTank, "stack_bottom");
            VehicleBlueprintAsset.Placement tankB = Attach(parts, 6, "tank_3m7_l16", "stack_top", interstage, "stack_bottom");
            VehicleBlueprintAsset.Placement tankA = Attach(parts, 7, "tank_3m7_l16", "stack_top", tankB, "stack_bottom");
            // The stretch (lift-off thrust-to-weight 1.94 → 1.44): a third 16 m tank.
            VehicleBlueprintAsset.Placement tankC = Attach(parts, 19, "tank_3m7_l16", "stack_top", tankA, "stack_bottom");
            VehicleBlueprintAsset.Placement mount = Attach(parts, 8, "mount_3m7_9", "stack_top", tankC, "stack_bottom");

            var boosters = new List<int>();
            const double ringRadius = 1.28;
            for (int i = 0; i < 9; i++)
            {
                string node = "engine_" + i;
                VehicleBlueprintAsset.Placement engine;
                if (HasNode(mount.part, node))
                {
                    engine = Attach(parts, 9 + i, "engine_booster", "stack_top", mount, node);
                }
                else
                {
                    // No art yet: recess the engines into the structure on a centre + ring-of-eight pattern.
                    engine = Attach(parts, 9 + i, "engine_booster", "stack_top", mount, "stack_bottom", sink: 0.6);
                    if (i > 0)
                    {
                        double angle = (i - 1) * System.Math.PI / 4.0;
                        engine.x += ringRadius * System.Math.Cos(angle);
                        engine.y += ringRadius * System.Math.Sin(angle);
                    }
                }

                boosters.Add(engine.instanceId);
            }

            var stages = new List<VehicleBlueprintAsset.Stage>
            {
                new VehicleBlueprintAsset.Stage { partInstanceIds = boosters, role = "BOOST" },  // ignition
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 8 } },    // clamp release
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 5 } },    // separation
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 4 }, role = "UPPER" },  // upper-stage ignition
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 2 }, role = "FAIRING" },  // fairing jettison
            };

            // LV-1's program (Tests/EditMode/Sim/AscentMission.Lv1Parameters): the defaults in FlightControlSettings were tuned on it.
            vehicle.EditorAuthor("LV-1", parts, stages, ascentStageLimit: -1, ascentProgram: new AscentProgramData
            {
                pitchOverSpeed = 35, pitchKickDegrees = 7, maxAccelerationG = 4, maxDynamicPressure = 40000, handoverDynamicPressure = 1000, handoverAltitude = 100000,
            });
            EditorUtility.SetDirty(vehicle);
            Lv9ContentBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[VehicleContentBuilder] Vehicle content ready.");
        }

        internal static PartAsset Load(string id) =>AssetDatabase.LoadAssetAtPath<PartAsset>($"{Data}Parts/{id}.asset");

        static bool HasNode(PartAsset part, string id) => FindNode(part, id) != null;

        internal static AttachNodeData FindNode(PartAsset part, string id)
        {
            foreach (AttachNodeData node in part.AttachNodes)
            {
                if (node.id == id)
                {
                    return node;
                }
            }

            return null;
        }

        static VehicleBlueprintAsset.Placement Root(List<VehicleBlueprintAsset.Placement> parts, int id, string partId)
        {
            var placement = new VehicleBlueprintAsset.Placement { instanceId = id, part = Load(partId), parentInstanceId = -1, attachNode = "", parentAttachNode = "" };
            parts.Add(placement);
            return placement;
        }

        /// <summary>Places a part so that its node meets the parent's node (no rotation); <paramref name="sink"/> pushes it into the parent along the stack axis.</summary>
        static VehicleBlueprintAsset.Placement Attach(List<VehicleBlueprintAsset.Placement> parts, int id, string partId, string node,
            VehicleBlueprintAsset.Placement parent, string parentNode, double sink = 0.0)
        {
            PartAsset part = Load(partId);
            AttachNodeData mine = FindNode(part, node) ?? throw new System.InvalidOperationException($"{partId} has no node '{node}'.");
            AttachNodeData theirs = FindNode(parent.part, parentNode) ?? throw new System.InvalidOperationException($"{parent.part.Id} has no node '{parentNode}'.");
            var placement = new VehicleBlueprintAsset.Placement
            {
                instanceId = id, part = part, parentInstanceId = parent.instanceId, attachNode = node, parentAttachNode = parentNode,
                x = parent.x + theirs.x - mine.x,
                y = parent.y + theirs.y - mine.y,
                z = parent.z + theirs.z - mine.z + sink * (theirs.directionZ < 0 ? 1.0 : -1.0),
            };
            parts.Add(placement);
            return placement;
        }

        internal static PartAsset Part(string id, string name, string category, double dryMass, double radius, double length,
            List<AttachNodeData> nodes, List<PartModuleData> modules, string aeroShape = AeroShapeTable.Cylinder, double designCompression = 0,
            double narrowDiameter = 0)
        {
            var asset = ContentUtil.LoadOrCreate<PartAsset>($"{Data}Parts/{id}.asset", out bool created);
            if (created || ContentUtil.Force)
            {
                asset.EditorAuthor(id, name, category, dryMass, radius, length, 0, nodes, modules,
                    new PartAeroData { shape = aeroShape, narrowDiameter = narrowDiameter }, asset.VisualAddress);
                asset.EditorSetDesignCompression(designCompression);
                EditorUtility.SetDirty(asset);
            }

            return asset;
        }

        internal static List<AttachNodeData> Stack(double length, double topSize, double bottomSize)
        {
            var nodes = new List<AttachNodeData> { new AttachNodeData { id = "stack_top", z = length * 0.5, directionZ = 1, size = topSize } };
            if (bottomSize > 0)
            {
                nodes.Add(new AttachNodeData { id = "stack_bottom", z = -length * 0.5, directionZ = -1, size = bottomSize });
            }

            return nodes;
        }

        /// <summary>
        /// The upper stage's attitude thrusters (LV-1's second stage, LV-9's third): four 220 N blocks on the 3.7 m aft skirt
        /// (r 1.85 m, the tank's aft node 2.7 m below its centre on the measured art). Torque from geometry: roll 4·220·1.85 =
        /// 1.6 kN·m; pitch/yaw 2·220·(1.85 + L) with L the skirt's distance from the centre of mass (catalogue #9).
        /// </summary>
        internal static AttitudeThrusterModuleData UpperStageThrusters =>
            LivingVehicleContent.Thrusters(4, 220, 1.85, -2.7, SupplyOrder.Primary);

        /// <summary><paramref name="modules"/> with <paramref name="thrusters"/> added, and their MMH/NTO (M6: S3's 150 kg, producer decision).</summary>
        internal static List<PartModuleData> WithThrusters(List<PartModuleData> modules, AttitudeThrusterModuleData thrusters)
        {
            modules.Add(thrusters);
            modules.AddRange(LivingVehicleContent.RcsTanks(LivingVehicleContent.S3Rcs));
            return modules;
        }

        /// <summary>A methalox tank of <paramref name="propellant"/> kg at O/F 3.6, held at the default ullage pressure.</summary>
        internal static List<PartModuleData> Methalox(double propellant, double ullagePressure = TankModuleDefinition.DefaultUllagePressure) => new List<PartModuleData>
        {
            new TankModuleData { resource = "lox", capacity = propellant * LoxFraction, ullagePressure = ullagePressure },
            new TankModuleData { resource = "ch4", capacity = propellant * Ch4Fraction, ullagePressure = ullagePressure },
        };

        internal static EngineModuleData Engine(double thrust, double vacuumIsp, double seaLevelIsp, double minThrottle, double gimbalDegrees, int restarts, double spool) =>
            new EngineModuleData
            {
                vacuumThrust = thrust, vacuumIsp = vacuumIsp, seaLevelIsp = seaLevelIsp, minThrottle = minThrottle,
                gimbalRangeDegrees = gimbalDegrees, restarts = restarts, spoolTime = spool,
                propellants = new List<PropellantRatioData>
                {
                    new PropellantRatioData { resource = "lox", massFraction = LoxFraction },
                    new PropellantRatioData { resource = "ch4", massFraction = Ch4Fraction },
                },
            };
    }
}

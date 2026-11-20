using System.Collections.Generic;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// Seeds the first part catalogue and the launch vehicle ("LV-1", a two-stage methalox launcher of the 3.7 m family).
    /// Propellant loads are what the tanks hold: 95 % of the bounding cylinder at the bulk density of LOX (1141 kg/m³) and
    /// liquid CH4 (422 kg/m³) at O/F 3.6, 832.6 kg/m³ (a 16 m tank 136 t, the 8 m 68 t, the 6 m upper 51 t); with them the
    /// reference payload is 12 t (13 t reaches orbit with ≈ 65 m/s to spare). Assets are the home of their numbers once created; this creates what is
    /// missing, or overwrites with <c>-forceContent</c>. Sizes are provisional until the art import measures the meshes.
    /// The headless mission tests fly a mirror of these numbers (<c>Tests/EditMode/Core/Support/TestVehicles.Lv1</c>):
    /// change both together. Aerodynamics (<see cref="AeroShapeTable"/>): the fairing is an ogive nose; everything else is a
    /// flat-ended cylinder with turbulent skin friction — tanks, interstage, adapter and mount on the stack's side, the
    /// engines' small faces in the stack's wake (the shadowing leaves them no windward face), the payload enclosed by the fairing.
    /// </summary>
    public static class VehicleContentBuilder
    {
        const string Data = "Assets/_Project/ScriptableObjects/";
        public const string PartLibraryPath = Data + "Parts/PartLibrary.asset";
        public const string LaunchVehiclePath = Data + "Vehicles/LV1.asset";
        public const string CameraRigPath = Data + "Config/CameraRigSettings.asset";
        public const string FlightControlPath = Data + "Config/FlightControlSettings.asset";
        public const string MapSettingsPath = Data + "Config/MapSettings.asset";

        // Methalox at a mixture ratio of 3.6 (oxidiser : fuel by mass).
        const double LoxFraction = 3.6 / 4.6;
        const double Ch4Fraction = 1.0 / 4.6;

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
            ContentUtil.LoadOrCreate<FlightControlSettings>(FlightControlPath, out _);
            ContentUtil.LoadOrCreate<Spatium.Gameplay.Map.MapSettings>(MapSettingsPath, out _);

            var parts = new List<PartAsset>
            {
                Part("adapter_payload_3m7", "Payload adapter and avionics", "command", 1000, 1.85, 1.2, Stack(1.2, 3.7, 2.5),
                    new List<PartModuleData> { new CommandModuleData { torquePitch = 40000, torqueYaw = 40000, torqueRoll = 20000, crewSeats = 0, controlPriority = 10 } }),
                // The reference payload: a mass simulator inside the fairing (no art: drawn as a placeholder cylinder).
                Part("payload_mass_sim", "Payload mass simulator", "payload", 12000, 1.25, 4.0, Stack(4.0, 2.5, 2.5), new List<PartModuleData>()),
                // Jettisoned in one piece for now: a decoupler that leaves with the fairing.
                Part("fairing_3m7", "Payload fairing", "structure", 1900, 1.85, 9.0, Stack(9.0, 3.7, 3.7),
                    new List<PartModuleData> { new DecouplerModuleData { ejectionImpulse = 3000, staysWithParent = false } }, AeroShapeTable.OgiveNose),
                Part("tank_3m7_l6_upper", "Upper-stage tank", "tank", 4000, 1.85, 6.0, Stack(6.0, 3.7, 3.7),
                    new List<PartModuleData> { Tank("lox", 51000 * LoxFraction), Tank("ch4", 51000 * Ch4Fraction) }),
                Part("engine_vacuum", "Vacuum engine", "engine", 550, 1.3, 4.2, Stack(4.2, 1.25, 0),
                    new List<PartModuleData> { Engine(930000, 363, 100, 0.4, 4, 3, 2.0) }),
                Part("interstage_3m7", "Interstage", "decoupler", 1500, 1.85, 5.0, Stack(5.0, 3.7, 3.7),
                    new List<PartModuleData> { new DecouplerModuleData { ejectionImpulse = 60000, staysWithParent = false } }),
                Part("tank_3m7_l16", "Propellant tank 16 m", "tank", 9000, 1.85, 16.0, Stack(16.0, 3.7, 3.7),
                    new List<PartModuleData> { Tank("lox", 136000 * LoxFraction), Tank("ch4", 136000 * Ch4Fraction) }),
                Part("tank_3m7_l8", "Propellant tank 8 m", "tank", 4800, 1.85, 8.0, Stack(8.0, 3.7, 3.7),
                    new List<PartModuleData> { Tank("lox", 68000 * LoxFraction), Tank("ch4", 68000 * Ch4Fraction) }),
                Part("mount_3m7_9", "Thrust structure, nine engines", "structure", 2500, 1.85, 2.0, Stack(2.0, 3.7, 3.7),
                    new List<PartModuleData> { new LaunchClampModuleData() }),
                Part("engine_booster", "Booster engine", "engine", 470, 0.46, 2.8, Stack(2.8, 1.25, 0),
                    new List<PartModuleData> { Engine(850000, 327, 300, 0.4, 5, 3, 1.5) }),
            };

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
            VehicleBlueprintAsset.Placement mount = Attach(parts, 8, "mount_3m7_9", "stack_top", tankA, "stack_bottom");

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
                new VehicleBlueprintAsset.Stage { partInstanceIds = boosters },               // ignition
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 8 } },    // clamp release
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 5 } },    // separation
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 4 } },    // upper-stage ignition
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 2 } },    // fairing jettison
            };

            vehicle.EditorAuthor("LV-1", parts, stages);
            EditorUtility.SetDirty(vehicle);
            AssetDatabase.SaveAssets();
            Debug.Log("[VehicleContentBuilder] Vehicle content ready.");
        }

        static PartAsset Load(string id) => AssetDatabase.LoadAssetAtPath<PartAsset>($"{Data}Parts/{id}.asset");

        static bool HasNode(PartAsset part, string id) => FindNode(part, id) != null;

        static AttachNodeData FindNode(PartAsset part, string id)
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

        static PartAsset Part(string id, string name, string category, double dryMass, double radius, double length,
            List<AttachNodeData> nodes, List<PartModuleData> modules, string aeroShape = AeroShapeTable.Cylinder)
        {
            var asset = ContentUtil.LoadOrCreate<PartAsset>($"{Data}Parts/{id}.asset", out bool created);
            if (created || ContentUtil.Force)
            {
                asset.EditorAuthor(id, name, category, dryMass, radius, length, 0, nodes, modules, new PartAeroData { shape = aeroShape }, asset.VisualAddress);
                EditorUtility.SetDirty(asset);
            }

            return asset;
        }

        static List<AttachNodeData> Stack(double length, double topSize, double bottomSize)
        {
            var nodes = new List<AttachNodeData> { new AttachNodeData { id = "stack_top", z = length * 0.5, directionZ = 1, size = topSize } };
            if (bottomSize > 0)
            {
                nodes.Add(new AttachNodeData { id = "stack_bottom", z = -length * 0.5, directionZ = -1, size = bottomSize });
            }

            return nodes;
        }

        static TankModuleData Tank(string resource, double capacity) => new TankModuleData { resource = resource, capacity = capacity };

        static EngineModuleData Engine(double thrust, double vacuumIsp, double seaLevelIsp, double minThrottle, double gimbalDegrees, int restarts, double spool) =>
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

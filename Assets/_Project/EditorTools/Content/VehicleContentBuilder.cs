using System.Collections.Generic;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// Seeds the first part catalogue and the Sprint-1 launch vehicle ("LV-1", a two-stage kerolox launcher of the
    /// 3.7 m family). Assets are the home of their numbers once created; this creates what is missing, or
    /// overwrites with <c>-forceContent</c>. Sizes are provisional until the art import measures the meshes.
    /// </summary>
    public static class VehicleContentBuilder
    {
        const string Data = "Assets/_Project/ScriptableObjects/";
        public const string PartLibraryPath = Data + "Parts/PartLibrary.asset";
        public const string LaunchVehiclePath = Data + "Vehicles/LV1.asset";
        public const string CameraRigPath = Data + "Config/CameraRigSettings.asset";
        public const string FlightControlPath = Data + "Config/FlightControlSettings.asset";
        public const string MapSettingsPath = Data + "Config/MapSettings.asset";

        // Kerolox at a mixture ratio of 2.36 (oxidiser : fuel by mass).
        const double LoxFraction = 2.36 / 3.36;
        const double Rp1Fraction = 1.0 / 3.36;

        [MenuItem("Spatium/Content/Build vehicles")]
        public static void Build()
        {
            ContentUtil.LoadOrCreate<CameraRigSettings>(CameraRigPath, out _);
            ContentUtil.LoadOrCreate<FlightControlSettings>(FlightControlPath, out _);
            ContentUtil.LoadOrCreate<Spatium.Gameplay.Map.MapSettings>(MapSettingsPath, out _);

            PartAsset adapter = Part("adapter_payload_3m7", "Payload adapter and avionics", "command", 10000, 1.85, 1.2,
                Stack(1.2, 3.7, 2.5), new List<PartModuleData> { new CommandModuleData { torquePitch = 40000, torqueYaw = 40000, torqueRoll = 20000, crewSeats = 0, controlPriority = 10 } });
            PartAsset fairing = Part("fairing_3m7", "Payload fairing", "structure", 1900, 1.85, 9.0, Stack(9.0, 3.7, 0), new List<PartModuleData>());
            PartAsset upperTank = Part("tank_3m7_l6_upper", "Upper-stage tank", "tank", 4000, 1.85, 6.0, Stack(6.0, 3.7, 3.7),
                new List<PartModuleData> { Tank("lox", 100000 * LoxFraction), Tank("rp1", 100000 * Rp1Fraction) });
            PartAsset vacuumEngine = Part("engine_vacuum", "Vacuum engine", "engine", 550, 1.3, 4.2, Stack(4.2, 1.25, 0),
                new List<PartModuleData> { Engine(930000, 348, 100, 0.4, 4, -1, 2.0) });
            PartAsset interstage = Part("interstage_3m7", "Interstage", "decoupler", 1500, 1.85, 5.0, Stack(5.0, 3.7, 3.7),
                new List<PartModuleData> { new DecouplerModuleData { ejectionImpulse = 60000, staysWithParent = false } });
            PartAsset tank16 = Part("tank_3m7_l16", "Propellant tank 16 m", "tank", 9000, 1.85, 16.0, Stack(16.0, 3.7, 3.7),
                new List<PartModuleData> { Tank("lox", 200000 * LoxFraction), Tank("rp1", 200000 * Rp1Fraction) });
            PartAsset tank8 = Part("tank_3m7_l8", "Propellant tank 8 m", "tank", 4800, 1.85, 8.0, Stack(8.0, 3.7, 3.7),
                new List<PartModuleData> { Tank("lox", 100000 * LoxFraction), Tank("rp1", 100000 * Rp1Fraction) });
            PartAsset mount = Part("mount_3m7_9", "Thrust structure, nine engines", "structure", 2500, 1.85, 2.0, Stack(2.0, 3.7, 3.7),
                new List<PartModuleData> { new LaunchClampModuleData() });
            PartAsset booster = Part("engine_booster", "Booster engine", "engine", 470, 0.46, 2.8, Stack(2.8, 1.25, 0),
                new List<PartModuleData> { Engine(850000, 311, 282, 0.4, 5, -1, 1.5) });

            var library = ContentUtil.LoadOrCreate<PartLibraryAsset>(PartLibraryPath, out bool libraryCreated);
            if (libraryCreated || ContentUtil.Force)
            {
                library.EditorAuthor(new List<PartAsset> { adapter, fairing, upperTank, vacuumEngine, interstage, tank16, tank8, mount, booster });
                EditorUtility.SetDirty(library);
            }

            BuildLaunchVehicle(adapter, fairing, upperTank, vacuumEngine, interstage, tank16, mount, booster);
            AssetDatabase.SaveAssets();
            Debug.Log("[VehicleContentBuilder] Vehicle content ready.");
        }

        static void BuildLaunchVehicle(PartAsset adapter, PartAsset fairing, PartAsset upperTank, PartAsset vacuumEngine,
            PartAsset interstage, PartAsset tank16, PartAsset mount, PartAsset booster)
        {
            var vehicle = ContentUtil.LoadOrCreate<VehicleBlueprintAsset>(LaunchVehiclePath, out bool created);
            if (!created && !ContentUtil.Force)
            {
                return;
            }

            // Vehicle frame: +Z = nose, z = 0 at the bottom plane of the thrust structure. Part origins are cylinder centres.
            var parts = new List<VehicleBlueprintAsset.Placement>();
            double z = 0;
            double mountZ = Centre(ref z, mount.Length);
            double tankAZ = Centre(ref z, tank16.Length);
            double tankBZ = Centre(ref z, tank16.Length);
            double interstageBottom = z;
            double interstageZ = Centre(ref z, interstage.Length);
            double upperBottom = z;
            double upperZ = Centre(ref z, upperTank.Length);
            double adapterZ = Centre(ref z, adapter.Length);
            double fairingZ = Centre(ref z, fairing.Length);

            parts.Add(Place(1, adapter, -1, adapterZ));
            parts.Add(Place(2, fairing, 1, fairingZ));
            parts.Add(Place(3, upperTank, 1, upperZ));
            // The vacuum engine hangs below the upper tank, inside the interstage.
            parts.Add(Place(4, vacuumEngine, 3, upperBottom + 0.3 - vacuumEngine.Length * 0.5));
            parts.Add(Place(5, interstage, 3, interstageZ));
            parts.Add(Place(6, tank16, 5, tankBZ));
            parts.Add(Place(7, tank16, 6, tankAZ));
            parts.Add(Place(8, mount, 7, mountZ));

            var boosters = new List<int>();
            double engineZ = 0.6 - booster.Length * 0.5;
            const double ringRadius = 1.28;
            for (int i = 0; i < 9; i++)
            {
                VehicleBlueprintAsset.Placement engine = Place(9 + i, booster, 8, engineZ);
                if (i > 0)
                {
                    double angle = (i - 1) * System.Math.PI / 4.0;
                    engine.x = ringRadius * System.Math.Cos(angle);
                    engine.y = ringRadius * System.Math.Sin(angle);
                }

                parts.Add(engine);
                boosters.Add(engine.instanceId);
            }

            var stages = new List<VehicleBlueprintAsset.Stage>
            {
                new VehicleBlueprintAsset.Stage { partInstanceIds = boosters },            // ignition
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 8 } }, // clamp release
                new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int> { 5, 4 } }, // separation + upper-stage ignition
            };

            vehicle.EditorAuthor("LV-1", parts, stages);
            EditorUtility.SetDirty(vehicle);
        }

        static double Centre(ref double z, double length)
        {
            double centre = z + length * 0.5;
            z += length;
            return centre;
        }

        static VehicleBlueprintAsset.Placement Place(int id, PartAsset part, int parent, double z) =>
            new VehicleBlueprintAsset.Placement
            {
                instanceId = id, part = part, parentInstanceId = parent,
                attachNode = parent < 0 ? "" : "stack_top", parentAttachNode = parent < 0 ? "" : "stack_bottom", z = z,
            };

        static PartAsset Part(string id, string name, string category, double dryMass, double radius, double length,
            List<AttachNodeData> nodes, List<PartModuleData> modules)
        {
            var asset = ContentUtil.LoadOrCreate<PartAsset>($"{Data}Parts/{id}.asset", out bool created);
            if (created || ContentUtil.Force)
            {
                asset.EditorAuthor(id, name, category, dryMass, radius, length, 0, nodes, modules, asset.VisualAddress);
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
                    new PropellantRatioData { resource = "rp1", massFraction = Rp1Fraction },
                },
            };
    }
}

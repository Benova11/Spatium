using System.Collections.Generic;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;
using static Spatium.EditorTools.Content.VehicleContentBuilder;
using Placement = Spatium.Gameplay.Vehicles.Data.VehicleBlueprintAsset.Placement;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// The stock lunar vehicle (reference-mission spec §2, ADR-0023): the three-stage LV-9 with the lunar stack on top,
    /// assembled node to node on the parts' measured nodes, from the capsule (the root) down.
    /// <list type="bullet">
    /// <item>Spacecraft: <c>capsule_2m5</c> on <c>heatshield_2m5</c> on <c>service_3m7</c> (its <c>engine_lander</c>, two
    /// solar wings, the antenna and four RCS quads on its hard points) on <c>lander_descent_3m7</c> (its
    /// <c>engine_lander</c> and four legs) on <c>decoupler_3m7</c>.</item>
    /// <item>Third stage: <c>tank_3m7_l16</c> over <c>tank_3m7_l6_upper</c> with <c>engine_vacuum</c>; the shroud
    /// <c>fairing_lander_5m2</c> stands on the decoupler's bottom plane (the plane the third stage's top meets) and encloses
    /// the decoupler, the descent stage and the service stage. The spec's <c>adapter_payload_3m7</c> is not used: its top
    /// node is 2.5 m, the decoupler's 3.7 m, so the decoupler sits on the third stage's tank directly and the capsule's
    /// command module flies the vehicle (1 t less on the third stage).</item>
    /// <item><c>adapter_9m_3m7</c>; second stage: three <c>tank_9m_l8</c> on <c>mount_9m_7</c> with seven
    /// <c>engine_heavy</c> on its nodes 0–3, 4, 8 and 12; <c>interstage_9m</c>; first stage: eleven <c>tank_9m_l8</c> on
    /// <c>mount_9m_34</c> with 34 <c>engine_heavy</c>.</item>
    /// <item>Stages, each separating before the next lights (hot staging is not modelled): first-stage ignition, release,
    /// interstage separation, second-stage ignition, shroud jettison, adapter separation, third-stage ignition, spacecraft
    /// separation, descent-engine ignition, descent-stage separation, return-engine ignition, heat-shield separation.</item>
    /// </list>
    /// Its ascent program (<see cref="Program"/>) is flown headless by <c>Tests/EditMode/Sim</c> (the hand copy
    /// <c>TestLv9</c>): change both together.
    /// </summary>
    public static class Lv9ContentBuilder
    {
        public const string VehiclePath = "Assets/_Project/ScriptableObjects/Vehicles/LV9.asset";

        /// <summary>The first stage's tank sections (spec §2.4: eleven; a twelfth adds 0.17 km/s).</summary>
        public const int FirstStageTanks = 11;

        /// <summary>The second stage's tank sections.</summary>
        public const int SecondStageTanks = 3;

        /// <summary>The second stage's engine positions on the 34-engine pattern: the inner four and three of the twelve-ring.</summary>
        public static readonly int[] SecondStageEngineNodes = { 0, 1, 2, 3, 4, 8, 12 };

        // Instance ids (stable: the mirror and the tests name parts by them).
        public const int Capsule = 1, HeatShield = 2, Service = 3, ReturnEngine = 4, Lander = 5, DescentEngine = 6, Decoupler = 7,
            S3TopTank = 8, S3Tank = 9, S3Engine = 10, Adapter = 11, Shroud = 12, S2Mount = 13, Interstage = 14, S1Mount = 15,
            FirstWing = 20, Antenna = 22, FirstQuad = 23, FirstLeg = 30, FirstS2Tank = 40, FirstS2Engine = 50, FirstS1Tank = 60, FirstS1Engine = 100;

        /// <summary>
        /// LV-9's payload marker: the ascent may fire through the third-stage ignition (activation 6); the spacecraft
        /// separation and the lander's and return engines' stages are the payload's (flight-dynamics brief §A).
        /// </summary>
        public const int AscentStageLimit = 6;

        /// <summary>LV-9's acceleration limit, g (its program's; the lunar parts' joints are sized at it).</summary>
        public const double MaxAccelerationG = 4.0;

        /// <summary>LV-9's ascent program (see <c>Tests/EditMode/Sim/AscentMission.Lv9Parameters</c> for how it was tuned).</summary>
        public static AscentProgramData Program => new AscentProgramData
        {
            pitchOverSpeed = 30, pitchKickDegrees = 3.2, maxAccelerationG = MaxAccelerationG, maxDynamicPressure = 35000, handoverDynamicPressure = 1000,
            handoverAltitude = 100000,
        };

        public static void Build()
        {
            ApplyArtVariant("mount_9m_7", "mount_9m_34", "stack_top", "stack_bottom", "engine_0", "engine_1", "engine_2", "engine_3", "engine_4", "engine_8", "engine_12");

            var parts = new List<Placement>();
            Placement capsule = Root(parts, Capsule, "capsule_2m5");
            Placement shield = Mount(parts, HeatShield, "heatshield_2m5", "stack_top", capsule, "stack_bottom");
            Placement service = Mount(parts, Service, "service_3m7", "stack_top", shield, "stack_bottom");
            Mount(parts, ReturnEngine, "engine_lander", "stack_top", service, "engine_0");
            Mount(parts, FirstWing, "solar_wing", "attach", service, "radial_0");
            Mount(parts, FirstWing + 1, "solar_wing", "attach", service, "radial_1");
            Mount(parts, Antenna, "antenna_hga", "attach", service, "radial_2");
            for (int i = 0; i < 4; i++)
            {
                Mount(parts, FirstQuad + i, "rcs_quad", "attach", service, "radial_" + (3 + i));
            }

            Placement lander = Mount(parts, Lander, "lander_descent_3m7", "stack_top", service, "stack_bottom");
            Mount(parts, DescentEngine, "engine_lander", "stack_top", lander, "engine_0");
            for (int i = 0; i < 4; i++)
            {
                Mount(parts, FirstLeg + i, "leg_lander", "attach", lander, "radial_" + i);
            }

            Placement decoupler = Mount(parts, Decoupler, "decoupler_3m7", "stack_top", lander, "stack_bottom");
            // The shroud stands on the decoupler's bottom plane (a shared plane, as LV-1's fairing on its adapter).
            Mount(parts, Shroud, "fairing_lander_5m2", "stack_bottom", decoupler, "stack_bottom");
            Placement topTank = Mount(parts, S3TopTank, "tank_3m7_l16", "stack_top", decoupler, "stack_bottom");
            Placement s3Tank = Mount(parts, S3Tank, "tank_3m7_l6_upper", "stack_top", topTank, "stack_bottom");
            Mount(parts, S3Engine, "engine_vacuum", "stack_top", s3Tank, "engine_0");
            Placement above = Mount(parts, Adapter, "adapter_9m_3m7", "stack_top", s3Tank, "stack_bottom");

            for (int i = 0; i < SecondStageTanks; i++)
            {
                above = Mount(parts, FirstS2Tank + i, "tank_9m_l8", "stack_top", above, "stack_bottom");
            }

            Placement s2Mount = Mount(parts, S2Mount, "mount_9m_7", "stack_top", above, "stack_bottom");
            var s2Engines = new List<int>();
            for (int i = 0; i < SecondStageEngineNodes.Length; i++)
            {
                s2Engines.Add(Mount(parts, FirstS2Engine + i, "engine_heavy", "stack_top", s2Mount, "engine_" + SecondStageEngineNodes[i]).instanceId);
            }

            above = Mount(parts, Interstage, "interstage_9m", "stack_top", s2Mount, "stack_bottom");
            for (int i = 0; i < FirstStageTanks; i++)
            {
                above = Mount(parts, FirstS1Tank + i, "tank_9m_l8", "stack_top", above, "stack_bottom");
            }

            Placement s1Mount = Mount(parts, S1Mount, "mount_9m_34", "stack_top", above, "stack_bottom");
            var s1Engines = new List<int>();
            for (int i = 0; i < LunarCatalogueBuilder.FirstStageEngines; i++)
            {
                s1Engines.Add(Mount(parts, FirstS1Engine + i, "engine_heavy", "stack_top", s1Mount, "engine_" + i).instanceId);
            }

            var stages = new List<VehicleBlueprintAsset.Stage>
            {
                Stage("BOOST", s1Engines),        // first-stage ignition
                Stage(S1Mount),                   // release
                Stage(Interstage),                // first-stage separation (the interstage goes with it)
                Stage("CORE", s2Engines),         // second-stage ignition
                Stage("SHROUD", Shroud),          // shroud jettison (above 110 km, q < 10 Pa)
                Stage(Adapter),                   // second-stage separation (the adapter goes with it)
                Stage("TLI", S3Engine),           // third-stage ignition: insertion, then TLI
                Stage(Decoupler),                 // spacecraft separation (the ring stays on the third stage)
                Stage("DESCENT", DescentEngine),  // descent engine: MCC, LOI, descent
                Stage(Lander),                    // lunar lift-off: the descent stage stays
                Stage("RETURN", ReturnEngine),    // return engine: ascent, TEI
                Stage("CAPSULE", HeatShield),     // return stage jettisoned before entry: the capsule goes on alone
                Stage(Capsule),                   // parachutes, next set (the barometric rule deploys them anyway; M5 T3): Core names it CAPSULE
            };

            var vehicle = ContentUtil.LoadOrCreate<VehicleBlueprintAsset>(VehiclePath, out _);
            vehicle.EditorAuthor("LV-9", parts, stages, ascentStageLimit: AscentStageLimit, ascentProgram: Program);
            EditorUtility.SetDirty(vehicle);
            Debug.Log($"[Lv9ContentBuilder] LV-9 ready: {parts.Count} parts, {stages.Count} stages.");
        }

        static VehicleBlueprintAsset.Stage Stage(params int[] ids) => new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int>(ids) };

        static VehicleBlueprintAsset.Stage Stage(List<int> ids) => new VehicleBlueprintAsset.Stage { partInstanceIds = ids };

        /// <summary>A stage with its role label (UX return-and-entry §6.3).</summary>
        static VehicleBlueprintAsset.Stage Stage(string role, params int[] ids) => new VehicleBlueprintAsset.Stage { partInstanceIds = new List<int>(ids), role = role };

        static VehicleBlueprintAsset.Stage Stage(string role, List<int> ids) => new VehicleBlueprintAsset.Stage { partInstanceIds = ids, role = role };

        static Placement Root(List<Placement> parts, int id, string partId)
        {
            var placement = new Placement { instanceId = id, part = Load(partId), parentInstanceId = -1, attachNode = "", parentAttachNode = "" };
            parts.Add(placement);
            return placement;
        }

        /// <summary>
        /// Places a part so that its node meets the parent's. Stack and engine nodes join along the axis without a turn (end to
        /// end, or on a shared plane); a radial part (its node across the axis) is spun about the stack axis until its node
        /// faces the host's hard point. Parents here are never turned (only radial parts turn, and nothing hangs from them).
        /// </summary>
        static Placement Mount(List<Placement> parts, int id, string partId, string node, Placement parent, string parentNode)
        {
            PartAsset part = Load(partId);
            AttachNodeData mine = FindNode(part, node) ?? throw new System.InvalidOperationException($"{partId} has no node '{node}'.");
            AttachNodeData theirs = FindNode(parent.part, parentNode) ?? throw new System.InvalidOperationException($"{parent.part.Id} has no node '{parentNode}'.");
            if (parent.spinDegrees != 0 || parent.flipDegrees != 0)
            {
                throw new System.InvalidOperationException($"{parent.part.Id} is turned; this builder hangs parts from unturned parents only.");
            }

            double spin = 0;
            bool radial = System.Math.Abs(mine.directionZ) < 0.5;
            if (radial)
            {
                // Turn the part's mounting face (its node direction) to point back at the host: along −(host node direction).
                spin = System.Math.Atan2(-theirs.directionY, -theirs.directionX) - System.Math.Atan2(mine.directionY, mine.directionX);
            }

            double cos = System.Math.Cos(spin), sin = System.Math.Sin(spin);
            double ownX = cos * mine.x - sin * mine.y, ownY = sin * mine.x + cos * mine.y;
            var placement = new Placement
            {
                instanceId = id, part = part, parentInstanceId = parent.instanceId, attachNode = node, parentAttachNode = parentNode,
                x = parent.x + theirs.x - ownX,
                y = parent.y + theirs.y - ownY,
                z = parent.z + theirs.z - mine.z,
                spinDegrees = System.Math.Round(spin * 180.0 / System.Math.PI, 6),
            };
            parts.Add(placement);
            return placement;
        }

        /// <summary>
        /// A data-only part drawn with another part's art: <paramref name="variantId"/> takes <paramref name="artId"/>'s
        /// measured size, visual and the named subset of its nodes (run after the art import).
        /// </summary>
        static void ApplyArtVariant(string variantId, string artId, params string[] nodeIds)
        {
            PartAsset variant = Load(variantId), art = Load(artId);
            var nodes = new List<AttachNodeData>();
            foreach (string id in nodeIds)
            {
                AttachNodeData node = FindNode(art, id) ?? throw new System.InvalidOperationException($"{artId} has no node '{id}'.");
                nodes.Add(new AttachNodeData
                {
                    id = node.id, x = node.x, y = node.y, z = node.z, directionX = node.directionX, directionY = node.directionY, directionZ = node.directionZ, size = node.size,
                });
            }

            variant.EditorSetVisual(art.Radius, art.Length, art.VisualCentreAbovePivot, art.VisualAddress, nodes);
            EditorUtility.SetDirty(variant);
        }
    }
}

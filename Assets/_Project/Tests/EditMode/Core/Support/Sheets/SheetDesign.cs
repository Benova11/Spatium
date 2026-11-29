using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Math;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Core.Proving;

namespace Spatium.Tests.EditMode.Core.Support.Sheets
{
    /// <summary>
    /// A "rocket sheet" design built from the existing part catalogue (the LV-1 and LV-9 hand copies, <see cref="TestLv9"/>): per stage a
    /// diameter family, tank segments, an engine type and count, and a payload mass (the payload mass simulator). Test data, ported from the
    /// autopilot spike (2026-11-28, <c>spike/autopilot-design-sweep</c>): the seed of the future rocket sheet (S7 T4 makes it a design).
    /// </summary>
    public sealed class SheetDesign
    {
        public string Name;

        /// <summary>37 = the 3.7 m family (LV-1 parts), 90 = the 9 m family (LV-9 parts; a 3.7 m third stage as LV-9's).</summary>
        public int Family;

        public int StageCount;

        /// <summary>S1: 3.7 m — l16 tanks (+ one 6 m section when <see cref="S1Short"/>); 9 m — 8 m sections.</summary>
        public int S1Tanks;

        public bool S1Short;
        public int S1Engines;

        /// <summary>S2: 3.7 m — l16 tanks above the 6 m engine tank; 9 m — 8 m sections on the 7-node mount.</summary>
        public int S2Tanks;

        public string S2Engine = "engine_vacuum";
        public int S2Engines = 1;

        /// <summary>S3 (3.7 m always): l16 tanks above the 6 m engine tank.</summary>
        public int S3Tanks;

        public string S3Engine = "engine_vacuum";
        public double Payload;

        public SheetDesign With(double payload)
        {
            var copy = (SheetDesign)MemberwiseClone();
            copy.Payload = payload;
            return copy;
        }

        public override string ToString()
        {
            string s1 = Family == 37 ? $"{S1Tanks}x16{(S1Short ? "+6" : "")} {S1Engines}xB" : $"{S1Tanks}x8m {S1Engines}xH";
            string s2 = Family == 37 ? $"{S2Tanks}x16+6 {S2Engines}x{Short(S2Engine)}" : $"{S2Tanks}x8m {S2Engines}xH";
            string s3 = StageCount == 3 ? $" / {S3Tanks}x16+6 1x{Short(S3Engine)}" : "";
            return $"{(Family == 37 ? "3.7" : "9.0")}m {s1} / {s2}{s3} / P {Payload / 1000:F1} t";
        }

        static string Short(string engine) => engine == "engine_vacuum" ? "V" : engine == "engine_booster" ? "B" : engine == "engine_heavy" ? "H" : "L";
    }

    /// <summary>Builds a <see cref="SheetDesign"/>'s catalogue and blueprint (test code; the content builders' node-to-node rule), and the proof's view of it.</summary>
    public static class SheetBuilder
    {
        public const int PayloadId = 2, AdapterId = 1, FairingId = 3;

        /// <summary>The payload part: its dry mass is the payload.</summary>
        public const string PayloadPart = "payload_mass_sim";

        /// <summary>
        /// The design as a proof flies it (<see cref="IProofDesign"/>): the payload mass simulator's dry mass is the payload, the parts named in
        /// <paramref name="strength"/> sized to their loads at the design's payload (kept at every payload).
        /// </summary>
        public static IProofDesign Proof(SheetDesign d, IReadOnlyDictionary<string, double> strength = null)
        {
            PartCatalog catalog = Catalog(d.Payload, strength);
            return new PayloadPartDesign(d.Name ?? d.ToString(), catalog, Build(d, catalog), PayloadPart);
        }

        /// <summary>
        /// LV-9's and LV-1's parts with the payload mass simulator at <paramref name="payload"/> kg; the parts named in
        /// <paramref name="strength"/> get their structural limits scaled by the factor (a sheet that sizes its own structure).
        /// </summary>
        public static PartCatalog Catalog(double payload, IReadOnlyDictionary<string, double> strength = null)
        {
            var all = new List<PartDefinition>();
            foreach (PartDefinition part in TestLv9.Catalog().Parts)
            {
                PartDefinition p = part.Id == PayloadPart
                    ? new PartDefinition(PayloadPart, "Payload mass simulator", System.Math.Max(1.0, payload), 1.25, 4.0, Vector3d.Zero,
                        new[] { Stack("stack_top", 2.0, 1, 3.7), Stack("stack_bottom", -2.0, -1, 3.7) }, null)
                    : part;
                if (strength != null && strength.TryGetValue(p.Id, out double k) && k > 1)
                {
                    StructuralLimits s = p.Structure;
                    p = new PartDefinition(p.Id, p.Name, p.DryMass, p.Radius, p.Length, p.CentreOfMassOffset, p.AttachNodes, p.Modules, p.Aero,
                        new StructuralLimits(s.MaxCompression * k, s.MaxTension * k, s.MaxShear * k, s.MaxBending * k, s.MaxTorsion * k, s.PressurePreload),
                        p.Thermal);
                }

                all.Add(p);
            }

            return new PartCatalog(all);
        }

        public static VehicleBlueprint Build(SheetDesign d, PartCatalog catalog)
        {
            var parts = new List<PartPlacement> { new PartPlacement(AdapterId, "adapter_payload_3m7", -1, "", "", Vector3d.Zero, QuaternionD.Identity) };
            Mount(catalog, parts, FairingId, "fairing_3m7", "stack_bottom", AdapterId, "stack_bottom");
            Mount(catalog, parts, PayloadId, PayloadPart, "stack_bottom", AdapterId, "stack_top");
            int next = 10;
            int above = AdapterId;
            var stages = new List<BlueprintStage>();
            List<int> s3Engines = null;
            int upperSeparator = -1;

            // The 3.7 m upper stage(s): S3 (if three stages) then, for the 3.7 m family, S2.
            if (d.StageCount == 3)
            {
                s3Engines = UpperStage(catalog, parts, ref next, ref above, d.S3Tanks, d.S3Engine);
                upperSeparator = next++;
                Mount(catalog, parts, upperSeparator, d.Family == 37 ? "interstage_3m7" : "adapter_9m_3m7", "stack_top", above, "stack_bottom");
                above = upperSeparator;
            }
            else if (d.Family == 90)
            {
                // The payload stack on the 9 m upper stage through the 9 m → 3.7 m adapter (never staged: it stays).
                int adapter = next++;
                Mount(catalog, parts, adapter, "adapter_9m_3m7", "stack_top", above, "stack_bottom");
                above = adapter;
            }

            List<int> s2Engines;
            int interstage;
            if (d.Family == 37)
            {
                s2Engines = UpperStage(catalog, parts, ref next, ref above, d.S2Tanks, d.S2Engine);
                interstage = next++;
                Mount(catalog, parts, interstage, "interstage_3m7", "stack_top", above, "stack_bottom");
                above = interstage;
            }
            else
            {
                for (int i = 0; i < d.S2Tanks; i++)
                {
                    int t = next++;
                    Mount(catalog, parts, t, "tank_9m_l8", "stack_top", above, "stack_bottom");
                    above = t;
                }

                int mount2 = next++;
                Mount(catalog, parts, mount2, "mount_9m_7", "stack_top", above, "stack_bottom");
                s2Engines = new List<int>();
                foreach (int node in NineMetreUpperNodes(d.S2Engines))
                {
                    int e = next++;
                    Mount(catalog, parts, e, "engine_heavy", "stack_top", mount2, "engine_" + node);
                    s2Engines.Add(e);
                }

                interstage = next++;
                Mount(catalog, parts, interstage, "interstage_9m", "stack_top", mount2, "stack_bottom");
                above = interstage;
            }

            // S1.
            string tank1 = d.Family == 37 ? "tank_3m7_l16" : "tank_9m_l8";
            if (d.Family == 37 && d.S1Short)
            {
                int t = next++;
                Mount(catalog, parts, t, "tank_3m7_l6_upper", "stack_top", above, "stack_bottom");
                above = t;
            }

            for (int i = 0; i < d.S1Tanks; i++)
            {
                int t = next++;
                Mount(catalog, parts, t, tank1, "stack_top", above, "stack_bottom");
                above = t;
            }

            int mount1 = next++;
            Mount(catalog, parts, mount1, d.Family == 37 ? "mount_3m7_9" : "mount_9m_34", "stack_top", above, "stack_bottom");
            var s1Engines = new List<int>();
            foreach (int node in d.Family == 37 ? ThreeSevenNodes(d.S1Engines) : NineMetreBoosterNodes(d.S1Engines))
            {
                int e = next++;
                Mount(catalog, parts, e, d.Family == 37 ? "engine_booster" : "engine_heavy", "stack_top", mount1, "engine_" + node);
                s1Engines.Add(e);
            }

            stages.Add(new BlueprintStage(s1Engines));
            stages.Add(new BlueprintStage(new[] { mount1 }));
            stages.Add(new BlueprintStage(new[] { interstage }));
            stages.Add(new BlueprintStage(s2Engines));
            stages.Add(new BlueprintStage(new[] { FairingId }));
            if (d.StageCount == 3)
            {
                stages.Add(new BlueprintStage(new[] { upperSeparator }));
                stages.Add(new BlueprintStage(s3Engines));
            }

            return new VehicleBlueprint(d.Name ?? d.ToString(), parts, stages);
        }

        /// <summary>A 3.7 m upper stage under <paramref name="above"/>: l16 tanks, the 6 m engine tank, one engine; returns its engine ids.</summary>
        static List<int> UpperStage(PartCatalog catalog, List<PartPlacement> parts, ref int next, ref int above, int tanks, string engine)
        {
            for (int i = 0; i < tanks; i++)
            {
                int t = next++;
                Mount(catalog, parts, t, "tank_3m7_l16", "stack_top", above, "stack_bottom");
                above = t;
            }

            int upper = next++;
            Mount(catalog, parts, upper, "tank_3m7_l6_upper", "stack_top", above, "stack_bottom");
            int e = next++;
            Mount(catalog, parts, e, engine, "stack_top", upper, "engine_0");
            above = upper;
            return new List<int> { e };
        }

        /// <summary>The 3.7 m thrust structure's symmetric patterns: centre (0) and the ring of eight (1–8).</summary>
        public static int[] ThreeSevenNodes(int count) => count switch
        {
            1 => new[] { 0 },
            4 => new[] { 1, 3, 5, 7 },
            5 => new[] { 0, 1, 3, 5, 7 },
            8 => new[] { 1, 2, 3, 4, 5, 6, 7, 8 },
            9 => new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 },
            _ => throw new System.ArgumentException("3.7 m mount: 1, 4, 5, 8 or 9 engines"),
        };

        /// <summary>The 9 m 34-engine structure's patterns: inner 4 (0–3), ring of 12 (4–15), ring of 18 (16–33).</summary>
        public static int[] NineMetreBoosterNodes(int count)
        {
            var nodes = new List<int>();
            void Range(int from, int to, int stride)
            {
                for (int i = from; i <= to; i += stride) nodes.Add(i);
            }

            switch (count)
            {
                case 4: Range(0, 3, 1); break;
                case 6: Range(4, 15, 2); break;
                case 9: Range(16, 33, 2); break;
                case 10: Range(0, 3, 1); Range(4, 15, 2); break;
                case 12: Range(4, 15, 1); break;
                case 13: Range(0, 3, 1); Range(16, 33, 2); break;
                case 16: Range(0, 3, 1); Range(4, 15, 1); break;
                case 18: Range(16, 33, 1); break;
                case 22: Range(0, 3, 1); Range(16, 33, 1); break;
                case 30: Range(4, 33, 1); break;
                case 34: Range(0, 33, 1); break;
                default: throw new System.ArgumentException("9 m booster mount: 4, 6, 9, 10, 12, 13, 16, 18, 22, 30 or 34 engines");
            }

            return nodes.ToArray();
        }

        /// <summary>The 9 m 7-engine structure (nodes 0–3 inner, 4/8/12 the three of the ring).</summary>
        public static int[] NineMetreUpperNodes(int count) => count switch
        {
            3 => new[] { 4, 8, 12 },
            4 => new[] { 0, 1, 2, 3 },
            7 => new[] { 0, 1, 2, 3, 4, 8, 12 },
            _ => throw new System.ArgumentException("9 m upper mount: 3, 4 or 7 engines"),
        };

        /// <summary>TestLv9's rule: node meets node (stack parts unrotated).</summary>
        static void Mount(PartCatalog catalog, List<PartPlacement> parts, int id, string partId, string node, int parentId, string parentNode)
        {
            PartPlacement parent = parts.Find(p => p.InstanceId == parentId);
            if (!catalog.Get(partId).TryGetAttachNode(node, out AttachNodeDefinition mine) ||
                !catalog.Get(parent.PartId).TryGetAttachNode(parentNode, out AttachNodeDefinition theirs))
            {
                throw new System.ArgumentException($"no node {partId}.{node} or {parent.PartId}.{parentNode}");
            }

            parts.Add(new PartPlacement(id, partId, parentId, node, parentNode, parent.Position + theirs.Position - mine.Position, QuaternionD.Identity));
        }

        static AttachNodeDefinition Stack(string id, double z, double direction, double size) =>
            new AttachNodeDefinition(id, new Vector3d(0, 0, z), new Vector3d(0, 0, direction), size);

        public static string F(double v, int digits = 0) => v.ToString("F" + digits, CultureInfo.InvariantCulture);
    }
}

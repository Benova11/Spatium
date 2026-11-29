using System;
using System.Collections.Generic;

namespace Spatium.Core.Sheets
{
    /// <summary>A tank section a family's tanks are made from: the part and the tank length it adds, m (its nominal barrel length).</summary>
    public sealed class SheetTankSection
    {
        /// <summary>No section (a family without an engine tank).</summary>
        public static readonly SheetTankSection None = new SheetTankSection(string.Empty, 0);

        public SheetTankSection(string partId, double length)
        {
            PartId = partId ?? string.Empty;
            Length = length;
        }

        public string PartId { get; }
        public double Length { get; }
        public bool Exists => PartId.Length > 0;
    }

    /// <summary>A symmetric way to hang <see cref="Count"/> engines on a thrust structure: the engine nodes' numbers.</summary>
    public sealed class SheetEnginePattern
    {
        public SheetEnginePattern(params int[] nodes)
        {
            Nodes = nodes ?? Array.Empty<int>();
        }

        public int Count => Nodes.Count;
        public IReadOnlyList<int> Nodes { get; }
    }

    /// <summary>A thrust structure and the engine counts it takes (one pattern per count).</summary>
    public sealed class SheetMount
    {
        /// <summary>No thrust structure: the stage's single engine hangs on its engine tank.</summary>
        public static readonly SheetMount None = new SheetMount(string.Empty);

        public SheetMount(string partId, params SheetEnginePattern[] patterns)
        {
            PartId = partId ?? string.Empty;
            Patterns = patterns ?? Array.Empty<SheetEnginePattern>();
        }

        public string PartId { get; }
        public IReadOnlyList<SheetEnginePattern> Patterns { get; }
        public bool Exists => PartId.Length > 0;

        public bool TryGetPattern(int engineCount, out SheetEnginePattern pattern)
        {
            for (int i = 0; i < Patterns.Count; i++)
            {
                if (Patterns[i].Count == engineCount)
                {
                    pattern = Patterns[i];
                    return true;
                }
            }

            pattern = null;
            return false;
        }
    }

    /// <summary>
    /// One diameter's parts (immutable data): the tank sections (any order; the builder takes the longest first), the engine tank an upper
    /// stage without a thrust structure ends in (its one engine hangs on it; <see cref="SheetTankSection.None"/> when
    /// <see cref="UpperMount"/> exists), the booster's thrust structure (the pad holds it) and the upper stages', and the interstage to
    /// a stage of the same diameter.
    /// </summary>
    public sealed class SheetFamily
    {
        public SheetFamily(double diameter, IReadOnlyList<SheetTankSection> sections, SheetTankSection engineTank, SheetMount boosterMount, SheetMount upperMount,
            string interstageId)
        {
            Diameter = diameter;
            Sections = sections ?? Array.Empty<SheetTankSection>();
            EngineTank = engineTank ?? SheetTankSection.None;
            BoosterMount = boosterMount ?? SheetMount.None;
            UpperMount = upperMount ?? SheetMount.None;
            InterstageId = interstageId ?? string.Empty;
        }

        public double Diameter { get; }
        public IReadOnlyList<SheetTankSection> Sections { get; }
        public SheetTankSection EngineTank { get; }
        public SheetMount BoosterMount { get; }
        public SheetMount UpperMount { get; }
        public string InterstageId { get; }
    }

    /// <summary>The adapter from a wider stage (or stack) below to a narrower one above.</summary>
    public sealed class SheetTransition
    {
        public SheetTransition(double lowerDiameter, double upperDiameter, string partId)
        {
            LowerDiameter = lowerDiameter;
            UpperDiameter = upperDiameter;
            PartId = partId;
        }

        public double LowerDiameter { get; }
        public double UpperDiameter { get; }
        public string PartId { get; }
    }

    /// <summary>
    /// The one table that says which catalogue parts a sheet is built from (immutable data; the builder's logic names no part): the
    /// families by diameter, the transitions between diameters, the payload section (the adapter the stack hangs from — the root —, the
    /// payload part whose dry mass is the payload, the fairings a sheet may name) and the node names the stack is joined by.
    /// </summary>
    public sealed class SheetPartsTable
    {
        /// <summary>Two diameters within this are the same family, m.</summary>
        public const double DiameterTolerance = 0.01;

        public SheetPartsTable(IReadOnlyList<SheetFamily> families, IReadOnlyList<SheetTransition> transitions, string payloadAdapterId, double payloadDiameter,
            string payloadPartId, IReadOnlyList<string> fairingIds, string topNode, string bottomNode, string engineNodePrefix)
        {
            Families = families ?? Array.Empty<SheetFamily>();
            Transitions = transitions ?? Array.Empty<SheetTransition>();
            PayloadAdapterId = payloadAdapterId;
            PayloadDiameter = payloadDiameter;
            PayloadPartId = payloadPartId;
            FairingIds = fairingIds ?? Array.Empty<string>();
            TopNode = topNode;
            BottomNode = bottomNode;
            EngineNodePrefix = engineNodePrefix;
        }

        public IReadOnlyList<SheetFamily> Families { get; }
        public IReadOnlyList<SheetTransition> Transitions { get; }

        /// <summary>The stack's root: the payload sits on it, the fairing and the top stage hang from it.</summary>
        public string PayloadAdapterId { get; }

        /// <summary>The payload section's diameter, m (a top stage of another diameter joins it through a transition).</summary>
        public double PayloadDiameter { get; }

        /// <summary>The payload's part: its dry mass is the sheet's payload.</summary>
        public string PayloadPartId { get; }

        public IReadOnlyList<string> FairingIds { get; }

        /// <summary>The stack nodes ("stack_top", "stack_bottom") and the engine nodes' prefix ("engine_", then the pattern's number).</summary>
        public string TopNode { get; }

        public string BottomNode { get; }
        public string EngineNodePrefix { get; }

        public bool TryGetFamily(double diameter, out SheetFamily family)
        {
            for (int i = 0; i < Families.Count; i++)
            {
                if (System.Math.Abs(Families[i].Diameter - diameter) <= DiameterTolerance)
                {
                    family = Families[i];
                    return true;
                }
            }

            family = null;
            return false;
        }

        public bool TryGetTransition(double lowerDiameter, double upperDiameter, out SheetTransition transition)
        {
            for (int i = 0; i < Transitions.Count; i++)
            {
                if (System.Math.Abs(Transitions[i].LowerDiameter - lowerDiameter) <= DiameterTolerance &&
                    System.Math.Abs(Transitions[i].UpperDiameter - upperDiameter) <= DiameterTolerance)
                {
                    transition = Transitions[i];
                    return true;
                }
            }

            transition = null;
            return false;
        }

        public bool HasFairing(string fairingId)
        {
            for (int i = 0; i < FairingIds.Count; i++)
            {
                if (string.Equals(FairingIds[i], fairingId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The table of the parts that exist today (LV-1's 3.7 m family and LV-9's 9 m family; the part assets are the home of the parts
        /// themselves): 3.7 m — 16 m and 6 m sections, the 6 m upper tank as the engine tank, the nine-engine thrust structure
        /// (1, 4, 5, 8 or 9 engines); 9 m — 8 m sections, the 34-engine structure (4, 6, 9, 10, 12, 13, 16, 18, 22, 30 or 34) and the
        /// seven-engine upper one (3, 4 or 7); the 9 m → 3.7 m adapter; the 3.7 m payload adapter, mass simulator and fairing.
        /// </summary>
        public static SheetPartsTable Stock() => new SheetPartsTable(
            new[]
            {
                new SheetFamily(3.7,
                    new[] { new SheetTankSection("tank_3m7_l16", 16.0), new SheetTankSection("tank_3m7_l6_upper", 6.0) },
                    new SheetTankSection("tank_3m7_l6_upper", 6.0),
                    new SheetMount("mount_3m7_9", new SheetEnginePattern(0), new SheetEnginePattern(1, 3, 5, 7), new SheetEnginePattern(0, 1, 3, 5, 7),
                        new SheetEnginePattern(1, 2, 3, 4, 5, 6, 7, 8), new SheetEnginePattern(0, 1, 2, 3, 4, 5, 6, 7, 8)),
                    SheetMount.None, "interstage_3m7"),
                new SheetFamily(9.0,
                    new[] { new SheetTankSection("tank_9m_l8", 8.0) },
                    SheetTankSection.None,
                    // Inner 4 (0–3), ring of 12 (4–15), ring of 18 (16–33).
                    new SheetMount("mount_9m_34", new SheetEnginePattern(Range(0, 3, 1)), new SheetEnginePattern(Range(4, 15, 2)),
                        new SheetEnginePattern(Range(16, 33, 2)), new SheetEnginePattern(Join(Range(0, 3, 1), Range(4, 15, 2))),
                        new SheetEnginePattern(Range(4, 15, 1)), new SheetEnginePattern(Join(Range(0, 3, 1), Range(16, 33, 2))),
                        new SheetEnginePattern(Join(Range(0, 3, 1), Range(4, 15, 1))), new SheetEnginePattern(Range(16, 33, 1)),
                        new SheetEnginePattern(Join(Range(0, 3, 1), Range(16, 33, 1))), new SheetEnginePattern(Range(4, 33, 1)),
                        new SheetEnginePattern(Range(0, 33, 1))),
                    new SheetMount("mount_9m_7", new SheetEnginePattern(4, 8, 12), new SheetEnginePattern(0, 1, 2, 3), new SheetEnginePattern(0, 1, 2, 3, 4, 8, 12)),
                    "interstage_9m"),
            },
            new[] { new SheetTransition(9.0, 3.7, "adapter_9m_3m7") },
            "adapter_payload_3m7", 3.7, "payload_mass_sim", new[] { "fairing_3m7" }, "stack_top", "stack_bottom", "engine_");

        static int[] Range(int from, int to, int stride)
        {
            var nodes = new List<int>();
            for (int i = from; i <= to; i += stride)
            {
                nodes.Add(i);
            }

            return nodes.ToArray();
        }

        static int[] Join(int[] a, int[] b)
        {
            var all = new List<int>(a);
            all.AddRange(b);
            return all.ToArray();
        }
    }
}

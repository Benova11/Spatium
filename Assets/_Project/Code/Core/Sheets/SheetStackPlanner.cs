using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// Lays a sheet out as a stack of catalogue parts (<see cref="SheetVehicleBuilder"/>'s first step; the stack's rule is stated there):
    /// which part hangs where, node to node, which stage each leaves with, and the plain reason when the parts cannot make the sheet.
    /// </summary>
    sealed class SheetStackPlanner
    {
        /// <summary>A tank length is made from sections within this, m.</summary>
        const double LengthTolerance = 1e-6;

        readonly IPartCatalog _parts;
        readonly SheetPartsTable _table;

        public SheetStackPlanner(IPartCatalog parts, SheetPartsTable table)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _table = table ?? throw new ArgumentNullException(nameof(table));
        }

        public bool TryPlan(IRocketSheet sheet, out SheetPlan plan, out string problem)
        {
            plan = new SheetPlan();
            int count = sheet.Stages.Count;
            if (!_table.HasFairing(sheet.FairingId) || !_parts.TryGet(sheet.FairingId, out _))
            {
                problem = $"there is no fairing '{sheet.FairingId}'";
                return false;
            }

            if (!_parts.TryGet(_table.PayloadAdapterId, out _) || !_parts.TryGet(_table.PayloadPartId, out _))
            {
                problem = "the catalogue has no payload adapter or payload part";
                return false;
            }

            for (int k = 0; k < count; k++)
            {
                if (!_table.TryGetFamily(sheet.Stages[k].Diameter, out _))
                {
                    problem = $"there are no parts for a {Metres(sheet.Stages[k].Diameter)} m stage";
                    return false;
                }

                plan.Engines.Add(new List<int>());
                plan.Separators.Add(-1);
            }

            int top = count - 1;
            if (!Add(plan, SheetVehicleBuilder.AdapterInstance, _table.PayloadAdapterId, SheetPartRole.PayloadAdapter, top, -1, null, null, out problem) ||
                !Add(plan, SheetVehicleBuilder.FairingInstance, sheet.FairingId, SheetPartRole.Fairing, top, SheetVehicleBuilder.AdapterInstance, _table.BottomNode, _table.BottomNode, out problem) ||
                !Add(plan, SheetVehicleBuilder.PayloadInstance, _table.PayloadPartId, SheetPartRole.Payload, top, SheetVehicleBuilder.AdapterInstance, _table.BottomNode, _table.TopNode, out problem))
            {
                return false;
            }

            int above = SheetVehicleBuilder.AdapterInstance;
            double diameterAbove = _table.PayloadDiameter;
            for (int k = top; k >= 0; k--)
            {
                SheetStage stage = sheet.Stages[k];
                _table.TryGetFamily(stage.Diameter, out SheetFamily family);
                if (k == top && System.Math.Abs(stage.Diameter - diameterAbove) > SheetPartsTable.DiameterTolerance)
                {
                    // The payload section on a stage of another diameter: a transition that stays.
                    if (!TryTransition(stage.Diameter, diameterAbove, out string transitionId, out problem) ||
                        !Hang(plan, transitionId, SheetPartRole.Transition, k, ref above, out problem))
                    {
                        return false;
                    }
                }

                if (!PlanStage(plan, stage, family, k, ref above, out problem))
                {
                    return false;
                }

                if (k > 0)
                {
                    SheetStage below = sheet.Stages[k - 1];
                    string separatorId;
                    if (System.Math.Abs(below.Diameter - stage.Diameter) <= SheetPartsTable.DiameterTolerance)
                    {
                        separatorId = family.InterstageId;
                    }
                    else if (!TryTransition(below.Diameter, stage.Diameter, out separatorId, out problem))
                    {
                        return false;
                    }

                    SheetPartRole role = separatorId == family.InterstageId ? SheetPartRole.Interstage : SheetPartRole.Transition;
                    if (!Hang(plan, separatorId, role, k - 1, ref above, out problem))
                    {
                        return false;
                    }

                    if (!SheetParts.Has<DecouplerModuleDefinition>(plan.Find(above).Template))
                    {
                        problem = $"'{separatorId}' cannot separate two stages";
                        return false;
                    }

                    plan.Separators[k] = above;
                }

                diameterAbove = stage.Diameter;
            }

            problem = null;
            return true;
        }

        /// <summary>Stage <paramref name="k"/>'s tanks, thrust structure and engines under <paramref name="above"/> (left at the part the next one hangs from).</summary>
        bool PlanStage(SheetPlan plan, SheetStage stage, SheetFamily family, int k, ref int above, out string problem)
        {
            if (!_parts.TryGet(stage.EngineId, out PartDefinition engine) || !SheetParts.Has<EngineModuleDefinition>(engine))
            {
                problem = $"there is no engine '{stage.EngineId}'";
                return false;
            }

            if (!SheetParts.Burns(SheetParts.EngineOf(engine)))
            {
                problem = $"the engine '{stage.EngineId}' lists no propellants";
                return false;
            }

            SheetMount mount = k == 0 ? family.BoosterMount : family.UpperMount;
            bool onEngineTank = !mount.Exists;
            if (onEngineTank && !family.EngineTank.Exists)
            {
                problem = $"the {Metres(family.Diameter)} m parts have no thrust structure for {(k == 0 ? "a booster" : "an upper stage")}";
                return false;
            }

            double sectionLength = stage.TankLength - (onEngineTank ? family.EngineTank.Length : 0);
            var counts = new int[family.Sections.Count];
            int[] order = LongestFirst(family.Sections);
            if (sectionLength < -LengthTolerance || !Fill(family.Sections, order, 0, sectionLength, counts))
            {
                problem = $"a {Metres(family.Diameter)} m {(k == 0 ? "booster" : "upper-stage")} tank of {Metres(stage.TankLength)} m is not made from the family's sections ({SectionList(family, onEngineTank)})";
                return false;
            }

            // Shorter sections above longer ones.
            for (int i = order.Length - 1; i >= 0; i--)
            {
                for (int n = 0; n < counts[order[i]]; n++)
                {
                    if (!Hang(plan, family.Sections[order[i]].PartId, SheetPartRole.Tank, k, ref above, out problem))
                    {
                        return false;
                    }
                }
            }

            SheetEnginePattern pattern;
            if (onEngineTank)
            {
                if (stage.EngineCount != 1)
                {
                    problem = $"a {Metres(family.Diameter)} m upper stage takes one engine, not {stage.EngineCount}";
                    return false;
                }

                pattern = new SheetEnginePattern(0);
                if (!Hang(plan, family.EngineTank.PartId, SheetPartRole.Tank, k, ref above, out problem))
                {
                    return false;
                }
            }
            else
            {
                if (!mount.TryGetPattern(stage.EngineCount, out pattern))
                {
                    problem = $"the {Metres(family.Diameter)} m {(k == 0 ? "booster" : "upper")} thrust structure takes {CountList(mount)} engines, not {stage.EngineCount}";
                    return false;
                }

                if (!Hang(plan, mount.PartId, SheetPartRole.Mount, k, ref above, out problem))
                {
                    return false;
                }

                if (k == 0)
                {
                    plan.BoosterMount = above;
                }
            }

            for (int i = 0; i < pattern.Nodes.Count; i++)
            {
                int id = plan.Next++;
                string node = _table.EngineNodePrefix + pattern.Nodes[i].ToString(CultureInfo.InvariantCulture);
                if (!Add(plan, id, stage.EngineId, SheetPartRole.Engine, k, above, _table.TopNode, node, out problem))
                {
                    return false;
                }

                plan.Engines[k].Add(id);
            }

            problem = null;
            return true;
        }

        bool TryTransition(double lower, double upper, out string partId, out string problem)
        {
            if (_table.TryGetTransition(lower, upper, out SheetTransition transition))
            {
                partId = transition.PartId;
                problem = null;
                return true;
            }

            partId = null;
            problem = $"there is no adapter from {Metres(lower)} m to {Metres(upper)} m";
            return false;
        }

        /// <summary>The next stack part, its top node on <paramref name="above"/>'s bottom node; <paramref name="above"/> becomes it.</summary>
        bool Hang(SheetPlan plan, string partId, SheetPartRole role, int stage, ref int above, out string problem)
        {
            int id = plan.Next++;
            if (!Add(plan, id, partId, role, stage, above, _table.TopNode, _table.BottomNode, out problem))
            {
                return false;
            }

            above = id;
            return true;
        }

        /// <summary>Node meets node, unrotated (the content builders' rule).</summary>
        bool Add(SheetPlan plan, int id, string partId, SheetPartRole role, int stage, int parentId, string node, string parentNode, out string problem)
        {
            if (!_parts.TryGet(partId, out PartDefinition template))
            {
                problem = $"the catalogue has no part '{partId}'";
                return false;
            }

            var slot = new SheetSlot { Id = id, ParentId = parentId, Stage = stage, Template = template, Role = role, Node = node ?? string.Empty, ParentNode = parentNode ?? string.Empty };
            if (parentId >= 0)
            {
                SheetSlot parent = plan.Find(parentId);
                if (!template.TryGetAttachNode(node, out AttachNodeDefinition mine) || !parent.Template.TryGetAttachNode(parentNode, out AttachNodeDefinition theirs))
                {
                    problem = $"'{partId}' does not fit on '{parent.Template.Id}' ({node} on {parentNode})";
                    return false;
                }

                slot.Position = parent.Position + theirs.Position - mine.Position;
            }

            plan.Slots.Add(slot);
            problem = null;
            return true;
        }

        /// <summary>Whether whole sections make <paramref name="length"/>, the fewest first (longest sections tried in the largest numbers first).</summary>
        static bool Fill(IReadOnlyList<SheetTankSection> sections, int[] order, int at, double length, int[] counts)
        {
            if (System.Math.Abs(length) <= LengthTolerance)
            {
                for (int i = at; i < order.Length; i++)
                {
                    counts[order[i]] = 0;
                }

                return true;
            }

            if (at >= order.Length || length < 0)
            {
                return false;
            }

            double each = sections[order[at]].Length;
            if (!(each > 0))
            {
                return false;
            }

            for (int n = (int)System.Math.Floor((length + LengthTolerance) / each); n >= 0; n--)
            {
                counts[order[at]] = n;
                if (Fill(sections, order, at + 1, length - n * each, counts))
                {
                    return true;
                }
            }

            return false;
        }

        static int[] LongestFirst(IReadOnlyList<SheetTankSection> sections)
        {
            var order = new int[sections.Count];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i;
            }

            // Insertion sort: stable, so the table's order breaks ties.
            for (int i = 1; i < order.Length; i++)
            {
                for (int j = i; j > 0 && sections[order[j]].Length > sections[order[j - 1]].Length; j--)
                {
                    (order[j], order[j - 1]) = (order[j - 1], order[j]);
                }
            }

            return order;
        }

        static string Metres(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        static string SectionList(SheetFamily family, bool withEngineTank)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < family.Sections.Count; i++)
            {
                text.Append(i > 0 ? ", " : string.Empty).Append(Metres(family.Sections[i].Length)).Append(" m");
            }

            return withEngineTank ? text.Append("; its engine tank is ").Append(Metres(family.EngineTank.Length)).Append(" m of it").ToString() : text.ToString();
        }

        static string CountList(SheetMount mount)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < mount.Patterns.Count; i++)
            {
                text.Append(i == 0 ? string.Empty : i == mount.Patterns.Count - 1 ? " or " : ", ").Append(mount.Patterns[i].Count);
            }

            return text.ToString();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// The reference <see cref="ISheetVehicleBuilder"/>. The stack hangs from the payload adapter (the root), node to node, unrotated:
    /// <list type="number">
    /// <item>the fairing on the adapter's lower node, the payload on its upper; a transition under it when the top stage is of another
    /// diameter (never staged);</item>
    /// <item>each stage from the top down: its tank from the family's sections (the fewest that make the length, shorter ones above
    /// longer), then — an upper stage of a family without an upper thrust structure — the engine tank (part of the tank length) with
    /// its one engine, else the thrust structure with the engines on the pattern for their count; then the separation joint to the
    /// stage below (the family's interstage, or the transition between the two diameters), which leaves with the stage below;</item>
    /// <item>the stage list: the booster's engines, its thrust structure (the pad's release), then per upper stage the separation and
    /// the engines, with the fairing after the second stage's ignition (it goes above the program's jettison altitude).</item>
    /// </list>
    /// Then each part gets its structure from the injected <see cref="ISheetStructure"/>, top-down, so every load is the mass really
    /// above it. Which parts those are is the <see cref="SheetPartsTable"/>'s; a sized part flies under "<c>template@instance</c>".
    /// </summary>
    public sealed class SheetVehicleBuilder : ISheetVehicleBuilder
    {
        /// <summary>Instance ids: the payload adapter, the payload, the fairing; the stack counts on from <see cref="FirstStackInstance"/>, top-down.</summary>
        public const int AdapterInstance = 1, PayloadInstance = 2, FairingInstance = 3, FirstStackInstance = 10;

        /// <summary>A tank length is made from sections within this, m.</summary>
        const double LengthTolerance = 1e-6;

        readonly IPartCatalog _parts;
        readonly SheetPartsTable _table;
        readonly ISheetStructure _structure;

        public SheetVehicleBuilder(IPartCatalog parts, SheetPartsTable table, ISheetStructure structure)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _table = table ?? throw new ArgumentNullException(nameof(table));
            _structure = structure ?? throw new ArgumentNullException(nameof(structure));
        }

        /// <summary>One part of the plan: where it hangs, what it is for, which stage it leaves (or arrives) with.</summary>
        sealed class Slot
        {
            public int Id, ParentId, Stage;
            public PartDefinition Template;
            public SheetPartRole Role;
            public string Node, ParentNode;
            public Vector3d Position;
            public SheetStructureEntry Sized;
        }

        /// <summary>The plan under construction.</summary>
        sealed class Plan
        {
            public readonly List<Slot> Slots = new List<Slot>();
            public readonly List<List<int>> Engines = new List<List<int>>();
            public readonly List<int> Separators = new List<int>();
            public int BoosterMount = -1, Next = FirstStackInstance;

            public Slot Find(int id)
            {
                for (int i = 0; i < Slots.Count; i++)
                {
                    if (Slots[i].Id == id)
                    {
                        return Slots[i];
                    }
                }

                return null;
            }
        }

        public bool TryBuild(IRocketSheet sheet, out SheetVehicle vehicle, out string problem)
        {
            vehicle = null;
            if (!TryPlan(sheet, out Plan plan, out problem))
            {
                return false;
            }

            Size(sheet, plan);
            vehicle = Assemble(sheet, plan);
            return true;
        }

        // ---- the plan ----

        bool TryPlan(IRocketSheet sheet, out Plan plan, out string problem)
        {
            plan = new Plan();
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
            if (!Add(plan, AdapterInstance, _table.PayloadAdapterId, SheetPartRole.PayloadAdapter, top, -1, null, null, out problem) ||
                !Add(plan, FairingInstance, sheet.FairingId, SheetPartRole.Fairing, top, AdapterInstance, _table.BottomNode, _table.BottomNode, out problem) ||
                !Add(plan, PayloadInstance, _table.PayloadPartId, SheetPartRole.Payload, top, AdapterInstance, _table.BottomNode, _table.TopNode, out problem))
            {
                return false;
            }

            int above = AdapterInstance;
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

                    if (!Has<DecouplerModuleDefinition>(plan.Find(above).Template))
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
        bool PlanStage(Plan plan, SheetStage stage, SheetFamily family, int k, ref int above, out string problem)
        {
            if (!_parts.TryGet(stage.EngineId, out PartDefinition engine) || !Has<EngineModuleDefinition>(engine))
            {
                problem = $"there is no engine '{stage.EngineId}'";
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
        bool Hang(Plan plan, string partId, SheetPartRole role, int stage, ref int above, out string problem)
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
        bool Add(Plan plan, int id, string partId, SheetPartRole role, int stage, int parentId, string node, string parentNode, out string problem)
        {
            if (!_parts.TryGet(partId, out PartDefinition template))
            {
                problem = $"the catalogue has no part '{partId}'";
                return false;
            }

            var slot = new Slot { Id = id, ParentId = parentId, Stage = stage, Template = template, Role = role, Node = node ?? string.Empty, ParentNode = parentNode ?? string.Empty };
            if (parentId >= 0)
            {
                Slot parent = plan.Find(parentId);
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

        // ---- the structure ----

        /// <summary>Sizes every part top-down: the payload and the fairing (they carry themselves), the adapter under them, then the stack.</summary>
        void Size(IRocketSheet sheet, Plan plan)
        {
            Slot fairing = plan.Find(FairingInstance);
            double noseZ = fairing.Position.Z + 0.5 * fairing.Template.Length;
            double noseRadius = BottomRadius(fairing.Template);
            var thrust = new double[sheet.Stages.Count];
            double most = 0;
            for (int k = 0; k < thrust.Length; k++)
            {
                most = System.Math.Max(most, sheet.Stages[k].EngineCount * EngineOf(_parts.Get(sheet.Stages[k].EngineId)).VacuumThrust);
                thrust[k] = most;
            }

            // The vehicle's totals on the stock parts (the trimmed max-q case's lateral acceleration); its base is the booster's thrust structure.
            double vehicleMass = 0, vehicleMoment = 0, baseZ = double.PositiveInfinity;
            foreach (Slot slot in plan.Slots)
            {
                double stock = (slot.Role == SheetPartRole.Payload ? System.Math.Max(Proving.PayloadPartDesign.MinimumPayload, sheet.PayloadMass) : slot.Template.DryMass)
                               + Contents(slot.Template);
                vehicleMass += stock;
                vehicleMoment += stock * (slot.Position.Z + slot.Template.CentreOfMassOffset.Z);
                baseZ = slot.Role == SheetPartRole.Engine ? baseZ : System.Math.Min(baseZ, slot.Position.Z);
            }

            double vehicleCentre = vehicleMoment / vehicleMass;
            double mass = 0, moment = 0, frontal = 0;
            var order = new List<Slot> { plan.Find(PayloadInstance), fairing, plan.Find(AdapterInstance) };
            for (int i = 0; i < plan.Slots.Count; i++)
            {
                if (plan.Slots[i].Id >= FirstStackInstance)
                {
                    order.Add(plan.Slots[i]);
                }
            }

            foreach (Slot slot in order)
            {
                PartDefinition template = slot.Role == SheetPartRole.Payload ? WithMass(slot.Template, sheet.PayloadMass) : slot.Template;
                bool carriesItself = slot.Role == SheetPartRole.Payload || slot.Role == SheetPartRole.Fairing;
                double contents = Contents(template);
                double centreZ = slot.Position.Z + template.CentreOfMassOffset.Z;
                // The payload rides inside the fairing: the air does not load it.
                bool inFairing = slot.Role == SheetPartRole.Payload;
                frontal = inFairing ? frontal : System.Math.Max(frontal, System.Math.Max(TopRadius(template), BottomRadius(template)));
                var load = new SheetPartLoad(carriesItself ? 0 : mass, carriesItself ? 0 : moment, contents, centreZ, JointZ(slot, template),
                    System.Math.Min(TopRadius(template), BottomRadius(template)), TopRadius(template), BottomRadius(template), template.Length, noseZ,
                    inFairing ? 0 : noseRadius, inFairing ? 0 : frontal, thrust[slot.Stage], vehicleMass, vehicleCentre, baseZ);
                slot.Sized = _structure.Size(slot.Id, slot.Role, template, template.Id + "@" + slot.Id.ToString(CultureInfo.InvariantCulture), load);
                double wet = slot.Sized.Part.DryMass + contents;
                mass += wet;
                moment += wet * centreZ;
            }
        }

        PartDefinition WithMass(PartDefinition part, double mass) => new PartDefinition(part.Id, part.Name, System.Math.Max(Proving.PayloadPartDesign.MinimumPayload, mass),
            part.Radius, part.Length, part.CentreOfMassOffset, part.AttachNodes, part.Modules, part.Aero, part.Structure, part.Thermal);

        double JointZ(Slot slot, PartDefinition part) => slot.Position.Z +
            (part.TryGetAttachNode(_table.BottomNode, out AttachNodeDefinition bottom) ? bottom.Position.Z : -0.5 * part.Length);

        double TopRadius(PartDefinition part) => part.TryGetAttachNode(_table.TopNode, out AttachNodeDefinition node) ? 0.5 * node.Size : BottomRadiusOrOwn(part);

        double BottomRadius(PartDefinition part) => part.TryGetAttachNode(_table.BottomNode, out AttachNodeDefinition node) ? 0.5 * node.Size : TopRadius(part);

        double BottomRadiusOrOwn(PartDefinition part) => part.TryGetAttachNode(_table.BottomNode, out AttachNodeDefinition node) ? 0.5 * node.Size : part.Radius;

        /// <summary>The resources a part holds as loaded (its tanks, full), kg.</summary>
        static double Contents(PartDefinition part)
        {
            double mass = 0;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is TankModuleDefinition tank)
                {
                    mass += tank.Capacity;
                }
            }

            return mass;
        }

        // ---- the vehicle ----

        SheetVehicle Assemble(IRocketSheet sheet, Plan plan)
        {
            var placements = new List<PartPlacement>(plan.Slots.Count);
            var structure = new List<SheetStructureEntry>(plan.Slots.Count);
            var definitions = new List<PartDefinition>(_parts.Parts.Count + plan.Slots.Count);
            PartDefinition payload = plan.Find(PayloadInstance).Sized.Part;
            for (int i = 0; i < _parts.Parts.Count; i++)
            {
                definitions.Add(_parts.Parts[i].Id == payload.Id ? payload : _parts.Parts[i]);
            }

            foreach (Slot slot in plan.Slots)
            {
                structure.Add(slot.Sized);
                if (!slot.Sized.IsStock)
                {
                    definitions.Add(slot.Sized.Part);
                }

                placements.Add(new PartPlacement(slot.Id, slot.Sized.Part.Id, slot.ParentId, slot.Node, slot.ParentNode, slot.Position, QuaternionD.Identity));
            }

            var stages = new List<BlueprintStage> { new BlueprintStage(plan.Engines[0]) };
            if (plan.BoosterMount >= 0)
            {
                stages.Add(new BlueprintStage(new[] { plan.BoosterMount }));
            }

            for (int k = 1; k < plan.Engines.Count; k++)
            {
                stages.Add(new BlueprintStage(new[] { plan.Separators[k] }));
                stages.Add(new BlueprintStage(plan.Engines[k]));
                if (k == 1)
                {
                    stages.Add(new BlueprintStage(new[] { FairingInstance }));
                }
            }

            if (plan.Engines.Count == 1)
            {
                stages.Add(new BlueprintStage(new[] { FairingInstance }));
            }

            return new SheetVehicle(sheet, new PartCatalog(definitions), new VehicleBlueprint(sheet.Name, placements, stages), payload.Id, Statement(sheet, plan), structure);
        }

        /// <summary>The mass statement: per stage what its engines burn of what its tanks hold, and everything else that rides with it.</summary>
        SheetMassStatement Statement(IRocketSheet sheet, Plan plan)
        {
            var stages = new List<SheetStageMass>(sheet.Stages.Count);
            for (int k = 0; k < sheet.Stages.Count; k++)
            {
                EngineModuleDefinition engine = EngineOf(_parts.Get(sheet.Stages[k].EngineId));
                double total = 0;
                var held = new double[engine.Propellants.Count];
                foreach (Slot slot in plan.Slots)
                {
                    if (slot.Stage != k || slot.Role == SheetPartRole.Payload || slot.Role == SheetPartRole.Fairing)
                    {
                        continue;
                    }

                    PartDefinition part = slot.Sized.Part;
                    total += part.DryMass;
                    for (int m = 0; m < part.Modules.Count; m++)
                    {
                        if (part.Modules[m] is TankModuleDefinition tank)
                        {
                            total += tank.Capacity;
                            for (int p = 0; p < held.Length; p++)
                            {
                                if (engine.Propellants[p].Resource == tank.Resource)
                                {
                                    held[p] += tank.Capacity;
                                }
                            }
                        }
                    }
                }

                double burnable = double.PositiveInfinity;
                for (int p = 0; p < held.Length; p++)
                {
                    burnable = System.Math.Min(burnable, held[p] / engine.Propellants[p].MassFraction);
                }

                int count = sheet.Stages[k].EngineCount;
                stages.Add(new SheetStageMass(total - burnable, burnable, count, count * engine.VacuumThrust, engine.VacuumIsp, engine.SeaLevelIsp));
            }

            return new SheetMassStatement(stages, plan.Find(PayloadInstance).Sized.Part.DryMass, plan.Find(FairingInstance).Sized.Part.DryMass);
        }

        static EngineModuleDefinition EngineOf(PartDefinition part)
        {
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is EngineModuleDefinition engine)
                {
                    return engine;
                }
            }

            throw new ArgumentException($"'{part.Id}' is not an engine.");
        }

        static bool Has<T>(PartDefinition part)
        {
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is T)
                {
                    return true;
                }
            }

            return false;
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

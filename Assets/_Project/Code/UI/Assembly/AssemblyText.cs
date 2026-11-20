using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Bodies;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Hud;
using Spatium.Meta.Crafts;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The assembly screen's words (vehicle-assembly UX §6.3, §9, §11, §13): the one table that turns Core's stable ids —
    /// checklist items, staging checks, edit refusals, craft-file errors, stage actions and conditions, catalogue groups — and
    /// their numbers into text. Called when a read-out changes (its revision), never per frame; numbers go through the one
    /// formatter.
    /// </summary>
    public sealed class AssemblyText
    {
        static readonly string[] Groups =
        {
            "COMMAND", "PROPULSION", "TANKS", "STRUCTURE", "PAYLOAD & AERO", "DESCENT", "CONTROL", "POWER & COMMS", "GROUND",
        };

        static readonly string[] Verbs = { "", "ign", "rel", "sep", "jet", "dep" };

        readonly IUnitFormatter _format;
        readonly IPartCatalog _parts;
        readonly FormattedValue _a = new FormattedValue();
        readonly FormattedValue _b = new FormattedValue();
        readonly Dictionary<string, string> _labels = new Dictionary<string, string>();

        public AssemblyText(IUnitFormatter format, IPartCatalog parts)
        {
            _format = format;
            _parts = parts;
        }

        /// <summary>A catalogue group's heading.</summary>
        public static string Group(CatalogueGroup group) => Groups[(int)group];

        /// <summary>A stage item's verb (<c>ign rel sep jet dep</c>, UX §6.1).</summary>
        public static string Verb(StageAction action) => Verbs[(int)action];

        /// <summary>A body's display name (<c>earth</c> → <c>Earth</c>).</summary>
        public static string Body(BodyId body)
        {
            string id = body.Value;
            return id.Length == 0 ? string.Empty : char.ToUpperInvariant(id[0]) + id.Substring(1);
        }

        /// <summary>The conditions chip (UX §6.1): <c>Auto</c>, <c>Earth SL</c>, <c>vac</c>, <c>Moon</c>.</summary>
        public static string Condition(StageCondition condition)
        {
            switch (condition.Kind)
            {
                case StageConditionKind.Surface: return condition.Body.Value == "earth" ? "Earth SL" : Body(condition.Body);
                case StageConditionKind.Vacuum: return "vac";
                default: return "Auto";
            }
        }

        /// <summary>A resolved condition as the stage row shows it (<c>Earth ascent</c>, <c>Earth SL</c>, <c>vac</c>), with <c>auto</c> marked.</summary>
        public static string Condition(ResolvedCondition condition)
        {
            string word = condition.EffectiveKind == StageConditionKind.Vacuum ? "vac"
                : condition.EffectiveKind == StageConditionKind.Ascent ? Body(condition.Body) + " ascent"
                : condition.Body.Value == "earth" ? "Earth SL" : Body(condition.Body);
            return condition.IsAuto ? word + " (auto)" : word;
        }

        /// <summary>
        /// A part's stage-item label, upper case, cut at a comma and without a trailing <c>engine</c> (<c>Booster engine</c> →
        /// <c>BOOSTER</c>, <c>Thrust structure, nine engines</c> → <c>THRUST STRUCTURE</c>).
        /// </summary>
        public string Label(string partId)
        {
            if (partId == null)
            {
                return string.Empty;
            }

            if (!_labels.TryGetValue(partId, out string label))
            {
                string name = _parts.TryGet(partId, out PartDefinition part) && !string.IsNullOrEmpty(part.Name) ? part.Name : partId;
                int comma = name.IndexOf(',');
                if (comma > 0)
                {
                    name = name.Substring(0, comma);
                }

                if (name.EndsWith(" engine", System.StringComparison.OrdinalIgnoreCase))
                {
                    name = name.Substring(0, name.Length - " engine".Length);
                }

                label = name.ToUpperInvariant();
                _labels[partId] = label;
            }

            return label;
        }

        /// <summary>A stage item chip: <c>ign BOOSTER ×9</c>.</summary>
        public string Item(StageItem item) => Verb(item.Action) + " " + Label(item.PartId) + (item.Count > 1 ? " ×" + item.Count : string.Empty);

        /// <summary>The words of a checklist line (UX §9).</summary>
        public string Checklist(ChecklistItem item, VehicleDesign design, MissionTargetDefinition target)
        {
            switch (item.Id)
            {
                case ChecklistItemId.NoCommandPart:
                    return "No command part - the vehicle cannot be controlled";
                case ChecklistItemId.NoEngineInFirstStage:
                    return "No engine ignites in S1 - nothing lifts the vehicle";
                case ChecklistItemId.LiftOffTwrBelowOne:
                    _format.Ratio(item.ValueOf(CheckValueKeys.Twr), _a);
                    return "Lift-off TWR " + _a.Text + " (Earth SL) - thrust below weight, the vehicle stays on the pad";
                case ChecklistItemId.LooseParts:
                    int loose = (int)item.ValueOf(CheckValueKeys.Count);
                    return loose + (loose == 1 ? " part" : " parts") + " not connected to the vehicle";
                case ChecklistItemId.EmptyStaging:
                    return "Staging is empty - nothing can be activated";
                case ChecklistItemId.PartLimitExceeded:
                    return "Part limit " + (int)item.ValueOf(CheckValueKeys.Limit) + " exceeded - " + (int)item.ValueOf(CheckValueKeys.Count) + " parts";
                case ChecklistItemId.MissingPart:
                    return "Part \"" + FirstPartId(item, design) + "\" no longer exists - replace or delete it";
                case ChecklistItemId.DeltaVShortOfTarget:
                    _format.DeltaV(item.ValueOf(CheckValueKeys.DeltaV), _a);
                    _format.DeltaV(item.ValueOf(CheckValueKeys.Shortfall), _b);
                    return "Δv " + _a.Text + " m/s - " + _b.Text + " m/s short of " + target.Name + (target.IsEstimate ? " (est.)" : string.Empty);
                case ChecklistItemId.CentreOfPressureAhead:
                    _format.Length(System.Math.Abs(item.ValueOf(CheckValueKeys.CopMargin)), _a);
                    return item.Severity == CheckSeverity.Advisory
                        ? "CoP " + WithUnit(_a) + " ahead of CoM at max-Q - unstable, held by engine gimbal"
                        : "CoP " + WithUnit(_a) + " ahead of CoM - unstable, and the S1 gimbals cannot hold it at max-Q";
                case ChecklistItemId.ConnectionOverLimit:
                    return Connection(item, design, CheckValueKeys.Utilisation, "of limit");
                case ChecklistItemId.ConnectionOverDesignLimit:
                    return Connection(item, design, CheckValueKeys.DesignUtilisation, "of design limit");
                case ChecklistItemId.EngineWithoutPropellant:
                    return Label(FirstPartId(item, design)) + (item.PartInstanceIds.Count > 1 ? " ×" + item.PartInstanceIds.Count : string.Empty)
                           + " has no propellant it can reach - it can never burn";
                case ChecklistItemId.UnbalancedThrust:
                    _format.Degrees(item.ValueOf(CheckValueKeys.Offset), _a);
                    _format.Degrees(item.ValueOf(CheckValueKeys.GimbalRange), _b);
                    return "Thrust line misses the CoM by " + WithUnit(_a) + " - beyond the " + WithUnit(_b) + " gimbal range";
                case ChecklistItemId.StagingIssue:
                    return Staging(item.Staging, design);
                case ChecklistItemId.ConnectionHeldByAccelerationLimit:
                    return Headroom(item, design);
                case ChecklistItemId.TallerThanHall:
                    _format.Length(item.ValueOf(CheckValueKeys.Height), _a);
                    _format.Length(item.ValueOf(CheckValueKeys.HallHeight), _b);
                    return "Vehicle " + WithUnit(_a) + " - above the hall's " + WithUnit(_b) + " clear height";
                default:
                    return item.Id.ToString();
            }
        }

        /// <summary>The words of a staging mistake (UX §6.3).</summary>
        public string Staging(StagingIssue issue, VehicleDesign design)
        {
            string stage = "S" + (issue.StageIndex + 1), other = "S" + (issue.OtherStageIndex + 1);
            string parts = PartsLabel(issue.PartInstanceIds, design);
            switch (issue.Id)
            {
                case StagingCheckId.EngineBelowDecouplerLitInItsStage:
                    return stage + " ignites " + parts + " below the decoupler it fires - the engine is dropped as it lights";
                case StagingCheckId.EngineAboveDecouplerLitEarlier:
                    return stage + " ignites " + parts + " above the " + other + " decoupler - it fires into the stage below";
                case StagingCheckId.ChutesBeforeCapsuleSeparation:
                    return "Parachutes deploy in " + stage + ", before the capsule separates in " + other;
                case StagingCheckId.ChutesBeforeHeatShieldJettison:
                    return "Parachutes deploy in " + stage + " with the heat shield still attached";
                case StagingCheckId.FairingInLiftOffStage:
                    return "Fairing jettisons at lift-off - payload exposed through max-Q";
                case StagingCheckId.ActivatablePartUnstaged:
                    return parts + " in no stage - it is never activated";
                case StagingCheckId.ClampsUnstaged:
                    return "Launch clamps are in no stage - the vehicle stays held to the pad";
                default:
                    return issue.Id.ToString();
            }
        }

        /// <summary>Why an edit was refused (the status line and the ghost's line, UX §4.1).</summary>
        public string Refusal(EditResult result)
        {
            switch (result.Refusal)
            {
                case EditRefusal.None: return string.Empty;
                case EditRefusal.DiameterMismatch: return Mismatch(result.Check);
                case EditRefusal.PartLimitReached: return "Part limit reached";
                case EditRefusal.NodeOccupied: return "That node is taken";
                case EditRefusal.WrongNodeKind: return "That part does not attach there";
                case EditRefusal.WouldCreateCycle: return "A part cannot hang from itself";
                case EditRefusal.InvalidSymmetry: return "Symmetry needs a radial node";
                case EditRefusal.SymmetryPositionOccupied: return "A symmetry position is taken";
                case EditRefusal.NoFreeEnginePosition: return "No free engine position on that ring";
                case EditRefusal.InvalidStage: return "No such stage";
                case EditRefusal.InvalidValue: return "Value out of range";
                case EditRefusal.NotStageable: return "That part has nothing to do in a stage";
                case EditRefusal.AlreadyRoot: return "Only a connected part can become the root";
                case EditRefusal.NotAttached: return "That part is not attached";
                case EditRefusal.HistoryEmpty: return "Nothing to undo";
                case EditRefusal.NoChange: return "No change";
                case EditRefusal.RootExists: return "The hall already has a root";
                default: return "Refused: " + result.Refusal;
            }
        }

        /// <summary>The ghost's line on an incompatible node (UX §4.1 step 3).</summary>
        public string Mismatch(AttachCheck check)
        {
            switch (check.Compatibility)
            {
                case AttachCompatibility.WrongDiameter:
                    _format.Diameter(check.OwnDiameter, _a);
                    _format.Diameter(check.ParentDiameter, _b);
                    string own = WithUnit(_a), node = WithUnit(_b), nodeBare = _b.Text;
                    return own + " part on a " + node + " node - needs an adapter (" + nodeBare + " → " + own + ")";
                case AttachCompatibility.WrongKind: return "That part does not attach to this node";
                case AttachCompatibility.Occupied: return "That node is taken";
                case AttachCompatibility.Cycle: return "A part cannot hang from itself";
                default: return string.Empty;
            }
        }

        /// <summary>A craft-file outcome (UX §11, §13).</summary>
        public static string CraftError(CraftLoadError error)
        {
            switch (error)
            {
                case CraftLoadError.None: return string.Empty;
                case CraftLoadError.Unreadable: return "Could not read the craft file";
                case CraftLoadError.NewerFormat: return "Craft written by a newer version of the game";
                case CraftLoadError.UnknownCraft: return "No such craft";
                case CraftLoadError.NameInUse: return "Name in use";
                case CraftLoadError.InvalidName: return "A name is 1 to 48 characters";
                case CraftLoadError.ReadOnlyStock: return "Stock vehicles are read-only - save as a copy";
                case CraftLoadError.StorageFailed: return "Could not save - the disk refused the write";
                default: return error.ToString();
            }
        }

        string Connection(ChecklistItem item, VehicleDesign design, string key, string limit)
        {
            // A connection names its two parts; the line names the first (the child), as the spec's "S2 interstage".
            string where = Label(FirstPartId(item, design)).ToLowerInvariant();
            int stage = (int)item.ValueOf(CheckValueKeys.Stage);
            string component = LoadComponentLabels.For((LoadComponent)(int)item.ValueOf(CheckValueKeys.Component));
            _format.Percent(item.ValueOf(key), _a);
            string text = "S" + (System.Math.Max(0, stage) + 1) + " " + where + ": " + component + " " + _a.Text + "% " + limit + " at "
                          + Case((LoadCaseKind)(int)item.ValueOf(CheckValueKeys.LoadCase), stage);
            double held = item.ValueOf(CheckValueKeys.AccelerationLimit);
            if (held > 0)
            {
                _format.Gravities(held, _b);
                text += " at the ascent program's " + WithUnit(_b);
            }

            return text + " (predicted)";
        }

        /// <summary>A connection the ascent program's acceleration limit keeps within its design limit (UX §9 advisory).</summary>
        string Headroom(ChecklistItem item, VehicleDesign design)
        {
            string where = Label(FirstPartId(item, design)).ToLowerInvariant();
            int stage = (int)item.ValueOf(CheckValueKeys.Stage);
            string component = LoadComponentLabels.For((LoadComponent)(int)item.ValueOf(CheckValueKeys.Component));
            _format.Gravities(item.ValueOf(CheckValueKeys.AccelerationAtLimit), _a);
            _format.Gravities(item.ValueOf(CheckValueKeys.AccelerationLimit), _b);
            return "S" + (stage + 1) + " " + where + ": " + component + " exceeds its design limit above " + WithUnit(_a) + " at S" + (stage + 1)
                   + " burnout - the ascent program limits it to " + WithUnit(_b);
        }

        static string Case(LoadCaseKind kind, int stage)
        {
            switch (kind)
            {
                case LoadCaseKind.Pad: return "the pad";
                case LoadCaseKind.LiftOff: return "lift-off";
                case LoadCaseKind.MaxQ: return "max-Q";
                default: return "S" + (stage + 1) + " burnout";
            }
        }

        string PartsLabel(IReadOnlyList<int> ids, VehicleDesign design)
        {
            string partId = FirstPartIdOf(ids, design);
            return Label(partId) + (ids.Count > 1 ? " ×" + ids.Count : string.Empty);
        }

        static string FirstPartId(ChecklistItem item, VehicleDesign design) => FirstPartIdOf(item.PartInstanceIds, design);

        static string FirstPartIdOf(IReadOnlyList<int> ids, VehicleDesign design) =>
            ids.Count > 0 && design != null && design.TryGetPart(ids[0], out DesignPart part) ? part.PartId : string.Empty;

        static string WithUnit(FormattedValue value) => value.Unit.Length == 0 ? value.Text : value.Text + " " + value.Unit;
    }
}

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
    /// The assembly screen's words (vehicle-assembly UX §3, §6.3, §9, §11, §12, §13): the one table that turns Core's stable ids —
    /// checklist items, staging checks, edit refusals, craft-file errors, stage actions and conditions, catalogue groups and
    /// card figures — their numbers, and the screen's fixed words (sheets, top bar, browser, flight menu) into text. Words with
    /// numbers or part names are instance members (<see cref="IAssemblyText"/>); fixed words are static. Called when a read-out
    /// changes (its revision), never per frame; numbers go through the one formatter.
    /// </summary>
    public sealed class AssemblyText : IAssemblyText
    {
        // ---- buttons and fixed lines (sheets, top bar, browser, flight menu) --------------------------------------------

        public const string SaveButton = "SAVE";
        public const string DontSaveButton = "DON'T SAVE";
        public const string CancelButton = "CANCEL";
        public const string BackButton = "BACK";
        public const string OkButton = "OK";
        /// <summary>The budget header when the lift-off TWR lies below the ascent estimate's floor (no number is honest there).</summary>
        public const string AscentBeyondEstimate = "lift-off TWR too low for the estimate";
        public const string SetButton = "SET";
        public const string DeleteButton = "DELETE";
        public const string ReplaceButton = "REPLACE";
        public const string LaunchButton = "LAUNCH";
        public const string RevertButton = "REVERT";
        public const string ExitButton = "EXIT";

        /// <summary>The custom-target sheet's question (UX §8).</summary>
        public const string CustomTargetPrompt = "Custom Δv target, m/s";

        /// <summary>The target menu's last entry.</summary>
        public const string CustomTargetChoice = "Custom Δv…";

        /// <summary>Launch's reason on an empty hall.</summary>
        public const string NothingToLaunch = "Nothing to launch - the hall is empty";

        /// <summary>Launch's reason while a part is held.</summary>
        public const string PlaceHeldFirst = "Place or drop the part first";

        /// <summary>The flight menu's Revert to assembly confirm (UX §12).</summary>
        public const string DiscardFlightPrompt = "Discard this flight since launch?";

        /// <summary>The flight menu's Exit to entry confirm (as built: UX §14's as-built note).</summary>
        public const string LeaveFlightPrompt = "Leave this flight for the entry screen? It is not saved.";

        public const string BrowserOpenTitle = "OPEN A VEHICLE";
        public const string BrowserSaveTitle = "SAVE AS";
        public const string StockTag = "STOCK";
        public const string UnreadableTag = "UNREADABLE";
        public const string StockNote = "read-only - opens as a copy";
        public const string OpenStockButton = "OPEN COPY";
        public const string OpenButton = "OPEN";
        public const string RadialBadge = "RADIAL";

        /// <summary><c>Save changes to "LV-1 copy"?</c> (UX §11).</summary>
        public static string SaveChangesPrompt(string name) => "Save changes to \"" + name + "\"?";

        /// <summary>The delete confirm naming the craft (UX §11).</summary>
        public static string DeletePrompt(string name) => "Delete \"" + name + "\"? This cannot be undone.";

        /// <summary>The overwrite confirm of a save as.</summary>
        public static string ReplacePrompt(string name) => "Replace \"" + name + "\"? The saved craft is overwritten.";

        /// <summary>The cautions confirm before a launch (UX §12).</summary>
        public static string LaunchCautionsPrompt(int cautions) => "Launch with " + cautions + (cautions == 1 ? " caution?" : " cautions?");

        /// <summary>The top bar after a save completes.</summary>
        public static string Saved(string name) => "Saved \"" + name + "\"";

        /// <summary>The target selector on a custom target, with its Δv already formatted.</summary>
        public static string CustomTargetLabel(string deltaV) => "Custom " + deltaV + " m/s";

        /// <summary>A craft card's edit time (UTC, minutes).</summary>
        public static string Edited(System.DateTime utc) => "edited " + utc.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) + " UTC";

        /// <summary>A part count (<c>1 part</c>, <c>18 parts</c>).</summary>
        public static string Parts(int count) => count + (count == 1 ? " part" : " parts");

        /// <summary>The missing-parts and repaired-tweakables report after an open (UX §11).</summary>
        public static string OpenReport(IReadOnlyList<MissingPartRecord> missing, int repairs)
        {
            var text = new System.Text.StringBuilder();
            if (missing.Count == 1)
            {
                text.Append("Part \"").Append(missing[0].PartId).Append("\" no longer exists - replace or delete it. It stands in as a grey placeholder.");
            }
            else if (missing.Count > 1)
            {
                text.Append(missing.Count).Append(" part definitions no longer exist (\"").Append(missing[0].PartId)
                    .Append("\" …) - replace or delete them. They stand in as grey placeholders.");
            }

            if (repairs > 0)
            {
                text.Append(text.Length > 0 ? " " : string.Empty).Append(repairs)
                    .Append(repairs == 1 ? " tweakable was out of range and was reset" : " tweakables were out of range and were reset")
                    .Append(" (fills to 0-100 %, thrust limits to the engine's range).");
            }

            return text.ToString();
        }

        /// <summary>A catalogue sort's label.</summary>
        public static string Sort(CatalogueSort sort)
        {
            switch (sort)
            {
                case CatalogueSort.Mass: return "MASS";
                case CatalogueSort.Diameter: return "SIZE";
                default: return "A–Z";
            }
        }

        // ---- words with numbers and part names --------------------------------------------------------------------------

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
        public static string Group(CatalogueGroup group)
        {
            switch (group)
            {
                case CatalogueGroup.Command: return "COMMAND";
                case CatalogueGroup.Propulsion: return "PROPULSION";
                case CatalogueGroup.Tanks: return "TANKS";
                case CatalogueGroup.PayloadAndAero: return "PAYLOAD & AERO";
                case CatalogueGroup.Descent: return "DESCENT";
                case CatalogueGroup.Control: return "CONTROL";
                case CatalogueGroup.PowerAndComms: return "POWER & COMMS";
                case CatalogueGroup.Ground: return "GROUND";
                default: return "STRUCTURE";
            }
        }

        /// <summary>A stage item's verb (<c>ign rel sep jet dep</c>, UX §6.1).</summary>
        public static string Verb(StageAction action)
        {
            switch (action)
            {
                case StageAction.Ignite: return "ign";
                case StageAction.Release: return "rel";
                case StageAction.Separate: return "sep";
                case StageAction.Jettison: return "jet";
                case StageAction.Deploy: return "dep";
                default: return string.Empty;
            }
        }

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
                case ChecklistItemId.WeakAscentStage:
                    _format.Ratio(item.ValueOf(CheckValueKeys.Twr), _a);
                    _format.Ratio(item.ValueOf(CheckValueKeys.Limit), _b);
                    return "S" + ((int)item.ValueOf(CheckValueKeys.Stage) + 1) + " lights at TWR " + _a.Text
                           + " (launch-body g) - below " + _b.Text + ": a weak upper stage loses much of its Δv to gravity on the way to orbit";
                case ChecklistItemId.AscentEstimateOutOfRange:
                    _format.Ratio(item.ValueOf(CheckValueKeys.Twr), _a);
                    _format.Ratio(item.ValueOf(CheckValueKeys.Limit), _b);
                    return "Lift-off TWR " + _a.Text + " - too low for the ascent estimate (below " + _b.Text + "); the ascent leg is a lower bound";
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
                case CraftLoadError.InvalidName: return "A name is 1 to " + DesignNames.MaxLength + " characters";
                case CraftLoadError.ReadOnlyStock: return "Stock vehicles are read-only - save as a copy";
                case CraftLoadError.StorageFailed: return "Could not save - the disk refused the write";
                case CraftLoadError.Busy: return "Still busy with the last file operation - try again";
                default: return error.ToString();
            }
        }

        public string CardFigure(CardFigure figure)
        {
            string qualifier;
            switch (figure.Qualifier)
            {
                case CardFigureQualifier.Vacuum: qualifier = " vac"; break;
                case CardFigureQualifier.Wet: qualifier = " wet"; break;
                case CardFigureQualifier.Dry: qualifier = " dry"; break;
                case CardFigureQualifier.Axial: qualifier = " axial"; break;
                default: qualifier = string.Empty; break;
            }

            switch (figure.Quantity)
            {
                case CardFigureQuantity.Mass:
                    _format.Mass(figure.Value, _a);
                    return WithUnit(_a) + qualifier;
                case CardFigureQuantity.Thrust:
                    _format.Thrust(figure.Value, _a);
                    return WithUnit(_a) + qualifier;
                case CardFigureQuantity.Isp:
                    _format.Isp(figure.Value, _a);
                    return WithUnit(_a) + qualifier;
                case CardFigureQuantity.Seats:
                    int seats = (int)figure.Value;
                    return seats + (seats == 1 ? " seat" : " seats") + qualifier;
                default:
                    return string.Empty;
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

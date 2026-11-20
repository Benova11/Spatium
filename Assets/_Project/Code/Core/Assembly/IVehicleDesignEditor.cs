// ---------------------------------------------------------------------------------------------------------------------
// Spatium.Core.Assembly — the vehicle assembly model (Sprint 3 T1). Entry points for the engine/UI side:
//
//  Editing (one VehicleDesignEditor instance implements all three; one command history):
//   IVehicleDesignSource   — the current immutable VehicleDesign + Revision (poll to recompute).
//   IVehicleDesignEditor   — part edits: Place (the hall's click, one DesignPlacement), AddRoot, AddPart (+symmetry), AddLoose, FillEngineCluster, Attach (re-attach a
//                            sub-assembly), Detach, DeletePart, DeleteSubAssembly, DeleteLoose, Duplicate, Rotate,
//                            MakeRoot, BreakSymmetry, SetFill, SetThrustLimit, SetPreviewDeployed, Rename, Load.
//   IStagingEditor         — MoveToStage, MoveToNewStage, MoveStage, AddStage, RemoveStage, SetStageCondition,
//                            SetAllStageConditions, ResetToAuto.
//   IDesignUndo            — Undo / Redo / CanUndo / CanRedo (unlimited within AssemblySettings.UndoMemoryBudgetBytes).
//
//  Rules and queries (pure, stateless apart from caches):
//   IAttachmentRules       — can a part / sub-assembly attach at a node (AttachCheck: kind, diameter, occupied, cycle).
//   IAdapterQuery          — "Show adapters": parts joining two stack diameters.
//   IDesignGeometry        — derived placements, nodes, height / max diameter / datum; the ghost's pose.
//   IDesignBlueprintConverter — VehicleDesign <-> VehicleBlueprint (what the factory flies).
//   IAutoStaging           — the auto-staging rule (UX §6.2 as built: one action kind per activation).
//   IStagingChecks         — the seven staging checks (StagingCheckId, stable).
//   IStageConditionResolver — StageCondition (Auto / Surface / Vacuum of a body) -> pressure and gravity.
//
//  Engineering read-outs (the numbers that fly: StageStack, MassPropertiesCalculator, AerodynamicsPhase and
//  RigidStructuralModel run on a VehicleState built from the design, never added to a universe):
//   IDesignStagePerformance — per stage Δv / TWR / burn time / masses under each stage's condition (cheap).
//   IDesignAnalysis        — DesignReadout: totals, stages, centres (CoM wet/dry/track, CoT, CoP + gimbal authority),
//                            predicted connection loads at the reference cases, Δv budget against a MissionTargetDefinition.
//   IPlacementPreview      — the ghost's preview: mass delta and the affected stage's Δv / TWR before -> after.
//   IDesignChecklist       — launch readiness: blockers, cautions, advisories (ChecklistItemId, stable) with their numbers.
//
//  Data: AssemblySettings, NodeKindTable, NodePairingTable, ReferenceLoadCases, MissionTargetDefinition /
//  MissionTargetCatalog. Craft files: Spatium.Meta.Crafts (ICraftFileSerializer, ICraftLibrary, ICraftStorage).
//  Implementations (one scope registers them all; the reference wiring is Tests/EditMode/Core/Assembly/AssemblyRig.cs):
//   VehicleDesignEditor over IDesignOperations / IStagingOperations / IDesignHistory; PlaceholderPartCatalog (IPartCatalog
//   + IMissingParts: register it as the scope's catalog so missing parts never crash); the flight's MassPropertiesCalculator,
//   VehicleTopology, StageStack, PropellantSource, RigidStructuralModel (with SurfaceHold) and an AerodynamicsPhase built on
//   a ReferenceFlightConditions (also registered as IReferenceFlightConditions) feed the read-outs.
//  Frame: every position is the Core vehicle frame (+Z up the stack, origin at the root part's origin); heights for the
//  ruler are z − DesignGeometry.DatumZ. Units SI.
// ---------------------------------------------------------------------------------------------------------------------

using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The part edits of the assembly screen. Every operation either applies — one undo step, the design replaced, auto
    /// staging re-run when on — or is refused with an <see cref="EditRefusal"/> and changes nothing. Operations on a part
    /// in a symmetry group take an <see cref="EditScope"/>.
    /// </summary>
    public interface IVehicleDesignEditor : IVehicleDesignSource
    {
        /// <summary>Replaces the design (new, open, revert). Not undoable: clears the history (UX: file operations are not undo steps).</summary>
        void Load(VehicleDesign design);

        /// <summary>
        /// Commits <paramref name="placement"/> (the hall's click: root, loose, part, engine cluster or sub-assembly, rolled as
        /// it says) as one step — the same edit <see cref="IPlacementPreview"/> previews.
        /// </summary>
        EditResult Place(DesignPlacement placement);

        /// <summary>Places the first part as the root (the hall must have no root).</summary>
        EditResult AddRoot(string partId);

        /// <summary>
        /// Adds <paramref name="partId"/> by its node <paramref name="ownNodeId"/> at <paramref name="target"/>, with
        /// <paramref name="symmetry"/> copies (1, 2, 3, 4, 6, 8; above 1 only on a radial node: copies go to the parent's
        /// radial nodes at the same height and angular spacing where it declares them, else to the picked node turned
        /// about the parent's +Z axis by k·360°/n), each rolled <paramref name="rollSteps"/> roll steps. The copies share a
        /// new symmetry group. Created ids in the result.
        /// </summary>
        EditResult AddPart(string partId, string ownNodeId, AttachTarget target, int symmetry, int rollSteps = 0);

        /// <summary>Puts <paramref name="partId"/> on the floor as a new loose sub-assembly (an unsnapped placement).</summary>
        EditResult AddLoose(string partId);

        /// <summary>
        /// Fills every free engine position of <paramref name="mountInstanceId"/> on the same ring as
        /// <paramref name="engineNodeId"/> (same distance from the mount's axis; the centre is its own ring) with
        /// <paramref name="enginePartId"/>, each rolled <paramref name="rollSteps"/>, in one step; the engines share a new symmetry group.
        /// </summary>
        EditResult FillEngineCluster(string enginePartId, int mountInstanceId, string engineNodeId, int rollSteps = 0);

        /// <summary>
        /// Attaches the sub-assembly topped by <paramref name="subAssemblyRoot"/> (loose, or attached: it is lifted with
        /// everything on its far side from the root) by that part's node <paramref name="ownNodeId"/> at
        /// <paramref name="target"/>, with <paramref name="symmetry"/> copies as in <see cref="AddPart"/> (copies duplicate
        /// the sub-assembly; corresponding parts share a group). The top (and each copy's top) takes the roll
        /// <paramref name="rollSteps"/> at its new node, as the ghost shows it.
        /// </summary>
        EditResult Attach(int subAssemblyRoot, string ownNodeId, AttachTarget target, int symmetry, int rollSteps = 0);

        /// <summary>Lifts <paramref name="instanceId"/>'s sub-assembly (and, by scope, its symmetry siblings') to the floor.</summary>
        EditResult Detach(int instanceId, EditScope scope);

        /// <summary>Deletes the part (and, by scope, its symmetry siblings); its children become loose sub-assemblies.</summary>
        EditResult DeletePart(int instanceId, EditScope scope);

        /// <summary>Deletes the part with everything on its far side from the root (and, by scope, its siblings' sub-assemblies).</summary>
        EditResult DeleteSubAssembly(int instanceId, EditScope scope);

        /// <summary>Deletes every loose part (the checklist's <c>[Delete loose]</c>).</summary>
        EditResult DeleteLoose();

        /// <summary>Copies <paramref name="instanceId"/>'s sub-assembly onto the floor (tweakables kept, symmetry dropped); the new top's id first.</summary>
        EditResult Duplicate(int instanceId);

        /// <summary>Rolls the part about its attachment axis by <paramref name="steps"/> × <see cref="AssemblySettings.RollStep"/>.</summary>
        EditResult Rotate(int instanceId, int steps, EditScope scope);

        /// <summary>Makes a connected part the root: the tree re-parents along the path, nothing moves, no number changes.</summary>
        EditResult MakeRoot(int instanceId);

        /// <summary>Takes the part out of its symmetry group.</summary>
        EditResult BreakSymmetry(int instanceId);

        /// <summary>Loads <paramref name="resource"/> to <paramref name="fraction"/> (0..1) of the part's capacity.</summary>
        EditResult SetFill(int instanceId, ResourceId resource, double fraction, EditScope scope);

        /// <summary>Sets an engine's thrust limit (its minimum throttle .. 1).</summary>
        EditResult SetThrustLimit(int instanceId, double limit, EditScope scope);

        /// <summary>Shows a part's deployables deployed or stowed in the hall (visual only; still one undo step).</summary>
        EditResult SetPreviewDeployed(int instanceId, bool deployed, EditScope scope);

        /// <summary>Renames the design (<see cref="DesignNames"/>: 1–<see cref="DesignNames.MaxLength"/> characters, trimmed).</summary>
        EditResult Rename(string name);
    }
}

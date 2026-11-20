using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The engineering column's and part panel's edits (vehicle-assembly UX §6, §8, §10), for the UI and scripted runs: the
    /// target, tweakables with a live preview while dragged, part moves the hall's pointer does not make, and manual staging.
    /// Every edit goes to Core's editors (one undo step each) and its result is recorded in
    /// <see cref="IAssemblyScreenModel.LastEdit"/>. Edits of a placed part apply to its symmetry set (UX §10).
    /// </summary>
    public interface IAssemblyScreenCommands
    {
        /// <summary>Selects target <paramref name="index"/> of <see cref="IAssemblyScreenModel.Targets"/>.</summary>
        void SelectTarget(int index);

        /// <summary>Selects a custom Δv target of <paramref name="deltaV"/> m/s.</summary>
        void SelectCustomTarget(double deltaV);

        /// <summary>Selects the target with this stable id (a craft file's); None when unknown.</summary>
        void SelectTargetById(string targetId);

        /// <summary>Shows the stage figures with <paramref name="resource"/> at <paramref name="fraction"/> (0..1) without committing (a slider drag).</summary>
        void PreviewFill(int instanceId, ResourceId resource, double fraction);

        /// <summary>Loads <paramref name="resource"/> to <paramref name="fraction"/> (the slider's release): one undo step.</summary>
        void SetFill(int instanceId, ResourceId resource, double fraction);

        /// <summary>Shows the stage figures with the thrust limit at <paramref name="limit"/> without committing.</summary>
        void PreviewThrustLimit(int instanceId, double limit);

        /// <summary>Sets the engine's thrust limit (the slider's release): one undo step.</summary>
        void SetThrustLimit(int instanceId, double limit);

        /// <summary>Drops a tweak preview; the figures are the design's again.</summary>
        void CancelPreview();

        /// <summary>Lifts the part's sub-assembly (and its symmetry siblings') to the floor.</summary>
        void Detach(int instanceId);

        /// <summary>Makes the part the root (nothing moves, no number changes).</summary>
        void MakeRoot(int instanceId);

        /// <summary>Deletes every loose part (the checklist's <c>[Delete loose]</c>).</summary>
        void DeleteLoose();

        /// <summary>Moves a staged item (its parts' symmetry set) into stage <paramref name="stageIndex"/>.</summary>
        void MoveToStage(int instanceId, int stageIndex);

        /// <summary>Moves a staged item into a new stage inserted at <paramref name="insertAt"/> (0..stage count).</summary>
        void MoveToNewStage(int instanceId, int insertAt);

        /// <summary>Takes a staged item (its parts' symmetry set) out of every stage, to the unstaged tray.</summary>
        void Unstage(int instanceId);

        /// <summary>Moves stage <paramref name="from"/> to position <paramref name="to"/>.</summary>
        void MoveStage(int from, int to);

        /// <summary>Removes stage <paramref name="stageIndex"/>; its parts go to the unstaged tray.</summary>
        void RemoveStage(int stageIndex);

        /// <summary>Sets one stage's read-out condition to choice <paramref name="choice"/> of <see cref="StageConditionChoices"/>.</summary>
        void SetStageCondition(int stageIndex, int choice);

        /// <summary>Sets every stage's condition to choice <paramref name="choice"/> (the header's selector).</summary>
        void SetAllStageConditions(int choice);

        /// <summary>Turns auto-staging back on.</summary>
        void ResetStagingToAuto();
    }
}

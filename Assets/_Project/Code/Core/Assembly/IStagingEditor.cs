namespace Spatium.Core.Assembly
{
    /// <summary>
    /// Manual staging (UX §6.1). Every move turns auto-staging off (<see cref="ResetToAuto"/> restores it); empty stages
    /// vanish. Conditions do not change the auto flag. Same history as <see cref="IVehicleDesignEditor"/>.
    /// </summary>
    public interface IStagingEditor : IVehicleDesignSource
    {
        /// <summary>Moves an activatable part (and, by scope, its symmetry siblings) into stage <paramref name="stageIndex"/>.</summary>
        EditResult MoveToStage(int instanceId, int stageIndex, EditScope scope);

        /// <summary>Moves the part into a new stage inserted at <paramref name="insertAt"/> (0..stage count).</summary>
        EditResult MoveToNewStage(int instanceId, int insertAt, EditScope scope);

        /// <summary>Takes the part out of every stage (to the unstaged tray).</summary>
        EditResult Unstage(int instanceId, EditScope scope);

        /// <summary>Moves stage <paramref name="from"/> to position <paramref name="to"/>.</summary>
        EditResult MoveStage(int from, int to);

        /// <summary>Inserts an empty stage at <paramref name="insertAt"/> (it vanishes again if nothing is moved into it by the next edit).</summary>
        EditResult AddStage(int insertAt);

        /// <summary>Removes stage <paramref name="stageIndex"/>; its parts go to the unstaged tray.</summary>
        EditResult RemoveStage(int stageIndex);

        /// <summary>Sets the read-out condition of one stage.</summary>
        EditResult SetStageCondition(int stageIndex, StageCondition condition);

        /// <summary>Sets every stage's read-out condition (the header's <c>[Auto v]</c>).</summary>
        EditResult SetAllStageConditions(StageCondition condition);

        /// <summary>Turns auto-staging back on and rebuilds the list by the auto rule.</summary>
        EditResult ResetToAuto();
    }
}

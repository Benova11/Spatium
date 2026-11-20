namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The staging edits as pure functions of a design (semantics on <see cref="IStagingEditor"/>), and the one rule that
    /// keeps a design's stage list consistent after any edit.
    /// </summary>
    public interface IStagingOperations
    {
        /// <summary>
        /// Brings <paramref name="design"/>'s staging up to date: with auto-staging on, the auto list (each stage keeping the
        /// condition its index had); with it off, ids of parts no longer in the design dropped and empty stages removed.
        /// </summary>
        VehicleDesign Normalise(VehicleDesign design);

        DesignEdit MoveToStage(VehicleDesign design, int instanceId, int stageIndex, EditScope scope);
        DesignEdit MoveToNewStage(VehicleDesign design, int instanceId, int insertAt, EditScope scope);
        DesignEdit Unstage(VehicleDesign design, int instanceId, EditScope scope);
        DesignEdit MoveStage(VehicleDesign design, int from, int to);
        DesignEdit AddStage(VehicleDesign design, int insertAt);
        DesignEdit RemoveStage(VehicleDesign design, int stageIndex);
        DesignEdit SetStageCondition(VehicleDesign design, int stageIndex, StageCondition condition);
        DesignEdit SetAllStageConditions(VehicleDesign design, StageCondition condition);
        DesignEdit ResetToAuto(VehicleDesign design);
    }
}

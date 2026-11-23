namespace Spatium.Core.Simulation
{
    /// <summary>
    /// A service holding something derived from the simulation state that a checkpoint restore makes stale (S5 T9, review C1): a cache
    /// keyed on a counter the restore rewinds (the plan revision, node ids), or memory of earlier steps. <see cref="ISimulationCheckpoints"/>
    /// calls every registered listener after each restore, between frames, once the state is back; the listener drops what it held and
    /// rebuilds it from the restored state on its next use, as after a load.
    /// </summary>
    public interface ICheckpointRestoreListener
    {
        /// <summary>The state was just restored from a checkpoint: forget everything derived from the state before it.</summary>
        void OnCheckpointRestored();
    }
}

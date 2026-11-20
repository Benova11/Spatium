namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The editor's one command history: every applied part, tweakable, staging, root and rename edit is one step. Unlimited
    /// within the session up to <see cref="AssemblySettings.UndoMemoryBudgetBytes"/> (estimated); beyond it the oldest steps
    /// are dropped. A new edit after an undo discards the redo branch. <see cref="IVehicleDesignEditor.Load"/> clears it.
    /// </summary>
    public interface IDesignUndo : IVehicleDesignSource
    {
        bool CanUndo { get; }
        bool CanRedo { get; }
        /// <summary>Steps kept that can be undone.</summary>
        int UndoCount { get; }
        EditResult Undo();
        EditResult Redo();
    }
}

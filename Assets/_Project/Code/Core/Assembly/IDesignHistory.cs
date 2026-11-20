namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The editor's command history as design values (each step is the design before and after one edit; designs share
    /// unchanged parts, so a step costs little), bounded by <see cref="AssemblySettings.UndoMemoryBudgetBytes"/>.
    /// </summary>
    public interface IDesignHistory
    {
        int UndoCount { get; }
        int RedoCount { get; }
        /// <summary>Records an applied edit from <paramref name="before"/> to <paramref name="after"/> (clears the redo branch).</summary>
        void Record(VehicleDesign before, VehicleDesign after);
        /// <summary>The design before the latest edit; false when there is none.</summary>
        bool TryUndo(out VehicleDesign design);
        /// <summary>The design after the latest undone edit; false when there is none.</summary>
        bool TryRedo(out VehicleDesign design);
        void Clear();
    }
}

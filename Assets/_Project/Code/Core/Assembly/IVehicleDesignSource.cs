namespace Spatium.Core.Assembly
{
    /// <summary>The design being edited, read-only (view models, analysis triggers, autosave).</summary>
    public interface IVehicleDesignSource
    {
        /// <summary>The current design (a new value after every applied edit, undo or redo).</summary>
        VehicleDesign Design { get; }
        /// <summary>Increments on every change of <see cref="Design"/> (poll it to know when to recompute).</summary>
        int Revision { get; }
    }
}

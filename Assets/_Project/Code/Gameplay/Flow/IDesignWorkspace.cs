using Spatium.Core.Assembly;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// The design last edited in the hall during this run, so <c>Assemble</c> on the entry screen reopens it. App-wide;
    /// written when the hall closes (any way out). Across runs the craft files' autosave takes over (UX §11).
    /// </summary>
    public interface IDesignWorkspace
    {
        /// <summary>True once a design has been edited this run.</summary>
        bool HasLastEdited { get; }

        /// <summary>The last edited design (only when <see cref="HasLastEdited"/>).</summary>
        VehicleDesign LastEdited { get; }

        /// <summary>Records <paramref name="design"/> as the last edited one.</summary>
        void Remember(VehicleDesign design);
    }
}

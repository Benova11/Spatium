using System.Collections.Generic;

namespace Spatium.Gameplay.Map
{
    /// <summary>The active vehicle's predicted trajectory, sampled for drawing. Refreshed on request.</summary>
    public interface IMapTrajectory
    {
        /// <summary>The patches; the first <see cref="PatchCount"/> are current.</summary>
        IReadOnlyList<IMapPatch> Patches { get; }

        int PatchCount { get; }

        /// <summary>Simulation time of the last refresh.</summary>
        double Time { get; }

        void Refresh();
    }
}

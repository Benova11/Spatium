using System.Collections.Generic;

namespace Spatium.Gameplay.Session
{
    /// <summary>The warp ladder's rungs (UX spec §4), lowest first — read by the HUD to draw them.</summary>
    public interface IWarpLadder
    {
        IReadOnlyList<double> Rungs { get; }

        /// <summary>How many of the lowest <see cref="Rungs"/> are physics warp (vehicles stay off rails); the rest are rails warp.</summary>
        int PhysicsRungCount { get; }
    }
}

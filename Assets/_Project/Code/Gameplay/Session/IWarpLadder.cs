using System.Collections.Generic;

namespace Spatium.Gameplay.Session
{
    /// <summary>The warp ladder's rungs (UX spec §4), lowest first — read by the HUD to draw them.</summary>
    public interface IWarpLadder
    {
        IReadOnlyList<double> Rungs { get; }
    }
}

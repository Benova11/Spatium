using System.Collections.Generic;

namespace Spatium.Gameplay.Map
{
    /// <summary>What the map's HUD overlay draws: markers, the focus name and the scale.</summary>
    public interface IMapReadModel
    {
        IReadOnlyList<MapMarker> Markers { get; }

        string FocusName { get; }

        /// <summary>Metres per screen pixel at the focus — for the scale bar.</summary>
        double MetresPerPixel { get; }

        /// <summary>The pixel size of the view the marker positions and <see cref="MetresPerPixel"/> refer to.</summary>
        UnityEngine.Vector2 ViewportPixels { get; }
    }
}

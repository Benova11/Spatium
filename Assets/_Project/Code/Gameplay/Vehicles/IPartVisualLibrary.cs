using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The loaded part prefabs, by part id. Filled by the session's preload step.</summary>
    public interface IPartVisualLibrary
    {
        bool TryGet(string partId, out GameObject prefab);

        /// <summary>Where the part frame's origin (the bounding cylinder's centre) sits above the prefab's pivot, metres.</summary>
        float CentreAbovePivot(string partId);
    }
}

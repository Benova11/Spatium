using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The loaded part prefabs, by part id. Filled by the session's preload step.</summary>
    public interface IPartVisualLibrary
    {
        bool TryGet(string partId, out GameObject prefab);
    }
}

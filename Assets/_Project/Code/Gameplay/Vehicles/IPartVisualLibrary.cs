using UnityEngine;

namespace Spatium.Gameplay.Vehicles
{
    /// <summary>The loaded part prefabs, by part id. Filled by the session's preload step.</summary>
    public interface IPartVisualLibrary
    {
        bool TryGet(string partId, out GameObject prefab);

        /// <summary>Where the part frame's origin (the bounding cylinder's centre) sits above the prefab's pivot, metres.</summary>
        float CentreAbovePivot(string partId);

        /// <summary>
        /// The art's scale along the part's axis (S8 T6): 1 for a catalogue part; a part that wears another's art (a sheet's sized part)
        /// is stretched by its own length over the template's.
        /// </summary>
        float AxialScale(string partId);
    }
}

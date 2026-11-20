using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>Where the presented design stands in the hall, for framing and the cut-away (scene metres). Read-only.</summary>
    public interface IDesignBounds
    {
        /// <summary>True when the hall holds no part.</summary>
        bool IsEmpty { get; }

        /// <summary>Bounds of the attached vehicle (the stand's top when empty).</summary>
        Bounds Vehicle { get; }

        /// <summary>Bounds of the selected part and its sub-assembly; false when nothing is selected.</summary>
        bool TryGetSelection(out Bounds bounds);
    }
}

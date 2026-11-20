using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>What the external camera looks at, in scene space, and which way is "up" there.</summary>
    public interface ICameraFocus
    {
        /// <summary>Scene position of the point the camera orbits.</summary>
        Vector3 FocusPoint { get; }

        /// <summary>Scene-space unit vector away from the body below (the local vertical).</summary>
        Vector3 LocalUp { get; }

        /// <summary>Scene-space unit vector towards the body's north along the local horizontal.</summary>
        Vector3 LocalNorth { get; }

        /// <summary>A sensible framing distance for the focused object, metres.</summary>
        float FramingDistance { get; }
    }
}

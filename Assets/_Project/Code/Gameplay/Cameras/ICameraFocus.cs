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

        /// <summary>The focused vehicle's reach: its farthest part from its centre of mass, metres (the chase framing's size).</summary>
        float Extent { get; }

        /// <summary>The reference body's limb below the local horizontal as seen from the focus, degrees (0 on the ground; NaN without one).</summary>
        float LimbDepressionDegrees { get; }
    }
}

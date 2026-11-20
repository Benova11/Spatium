using UnityEngine;

namespace Spatium.Services.Input
{
    /// <summary>Camera intents for one frame: orbit drag in pixels and zoom notches.</summary>
    public readonly struct CameraInputFrame
    {
        public CameraInputFrame(Vector2 orbitDelta, float zoomNotches, bool fastZoom)
        {
            OrbitDelta = orbitDelta;
            ZoomNotches = zoomNotches;
            FastZoom = fastZoom;
        }

        /// <summary>Pointer movement while the orbit button is held, pixels.</summary>
        public Vector2 OrbitDelta { get; }

        /// <summary>Wheel notches this frame; positive zooms in.</summary>
        public float ZoomNotches { get; }

        /// <summary>The fast-zoom modifier (Alt / Option) is held.</summary>
        public bool FastZoom { get; }
    }
}

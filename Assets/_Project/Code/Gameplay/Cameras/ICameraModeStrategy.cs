using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// One view in the flight camera's <c>V</c> cycle (rules §7: a registered strategy, the cycle's order is one table,
    /// <see cref="CameraModeTable"/>). The camera presenter asks the active strategy for its shot and lens each frame and never
    /// branches on which one it holds.
    /// </summary>
    public interface ICameraModeStrategy
    {
        CameraMode Mode { get; }

        /// <summary>Offered in the cycle now (DOWN below the ground height, COCKPIT with a crewed capsule). The first table entry always is.</summary>
        bool Available { get; }

        /// <summary>The projection this frame (the cockpit zooms its field of view).</summary>
        CameraLens Lens { get; }

        /// <summary>The camera became this view.</summary>
        void Enter();

        /// <summary>The pose this frame, from this frame's camera input.</summary>
        CameraShot Frame(in CameraFrameInput input);
    }

    /// <summary>A camera pose in scene space.</summary>
    public readonly struct CameraShot
    {
        public CameraShot(Vector3 position, Quaternion rotation)
        {
            Position = position;
            Rotation = rotation;
        }

        public Vector3 Position { get; }
        public Quaternion Rotation { get; }
    }

    /// <summary>Clip planes (m) and vertical field of view (degrees).</summary>
    public readonly struct CameraLens
    {
        public CameraLens(float near, float far, float fieldOfView)
        {
            Near = near;
            Far = far;
            FieldOfView = fieldOfView;
        }

        public float Near { get; }
        public float Far { get; }
        public float FieldOfView { get; }

        public bool Same(in CameraLens other) => Near == other.Near && Far == other.Far && FieldOfView == other.FieldOfView;
    }

    /// <summary>What a camera strategy reads in a frame: the frame time, the pointer drag and wheel, the recentre key and the view's height.</summary>
    public readonly struct CameraFrameInput
    {
        public CameraFrameInput(float frameSeconds, CameraInputFrame camera, bool recentre, float viewHeight)
        {
            FrameSeconds = frameSeconds;
            Camera = camera;
            Recentre = recentre;
            ViewHeight = viewHeight;
        }

        /// <summary>The scene camera's height, pixels (the chase framing's measure).</summary>
        public float ViewHeight { get; }

        public float FrameSeconds { get; }
        public CameraInputFrame Camera { get; }

        /// <summary><c>Backspace</c> this frame.</summary>
        public bool Recentre { get; }
    }
}

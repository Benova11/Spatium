using Spatium.Core.Math;

namespace Spatium.Gameplay.Sites
{
    /// <summary>A point fixed to a body's surface at one instant: its inertial position and its east/north/up axes.</summary>
    public readonly struct SurfaceSiteFrame
    {
        public SurfaceSiteFrame(Vector3d position, Vector3d east, Vector3d north, Vector3d up)
        {
            Position = position;
            East = east;
            North = north;
            Up = up;
        }

        /// <summary>Position in the body's inertial frame, metres.</summary>
        public Vector3d Position { get; }

        public Vector3d East { get; }

        public Vector3d North { get; }

        public Vector3d Up { get; }
    }
}

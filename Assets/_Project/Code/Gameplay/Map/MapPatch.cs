using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Prediction;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// <see cref="IMapPatch"/>'s storage, reused across refreshes (the points array is allocated once). Written only by
    /// <see cref="MapTrajectory"/>; consumers see the read-only interface.
    /// </summary>
    public sealed class MapPatch : IMapPatch
    {
        public MapPatch(int samples)
        {
            PointBuffer = new Vector3d[samples];
        }

        /// <summary>The writable samples, for the trajectory sampler.</summary>
        internal Vector3d[] PointBuffer { get; }

        public BodyId Body { get; internal set; }
        public IReadOnlyList<Vector3d> Points => PointBuffer;
        public int Count { get; internal set; }
        public bool Closed { get; internal set; }
        public TrajectoryPatchEnd End { get; internal set; }
        public bool HasApsides { get; internal set; }
        public Vector3d Periapsis { get; internal set; }
        public Vector3d Apoapsis { get; internal set; }
        public double PeriapsisAltitude { get; internal set; }
        public double ApoapsisAltitude { get; internal set; }
        public double PeriapsisTime { get; internal set; }
        public double ApoapsisTime { get; internal set; }
        public double Period { get; internal set; }
        public Vector3d EndPoint { get; internal set; }
        public double EndTime { get; internal set; }
    }
}

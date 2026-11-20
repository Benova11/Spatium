using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Prediction;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// One sampled trajectory patch, read-only: points in its body's inertial frame. Times are absolute simulation times
    /// (s since J2000), so they stay true between refreshes at any warp; subtract the frame's time for "time to".
    /// </summary>
    public interface IMapPatch
    {
        BodyId Body { get; }

        /// <summary>The sampled points; the first <see cref="Count"/> are valid.</summary>
        IReadOnlyList<Vector3d> Points { get; }

        int Count { get; }

        /// <summary>The patch is a whole closed orbit (draw it as a loop).</summary>
        bool Closed { get; }

        TrajectoryPatchEnd End { get; }

        /// <summary>The apsides below are meaningful (the patch the vehicle is on now, elliptic).</summary>
        bool HasApsides { get; }

        Vector3d Periapsis { get; }
        Vector3d Apoapsis { get; }

        /// <summary>Altitudes above the body's radius, m.</summary>
        double PeriapsisAltitude { get; }

        double ApoapsisAltitude { get; }

        /// <summary>The next periapsis passage after the refresh, simulation time.</summary>
        double PeriapsisTime { get; }

        /// <summary>The next apoapsis passage after the refresh, simulation time.</summary>
        double ApoapsisTime { get; }

        /// <summary>The orbital period when <see cref="HasApsides"/>, s (passages recur every period); NaN otherwise.</summary>
        double Period { get; }

        Vector3d EndPoint { get; }

        /// <summary>When the patch ends (impact, reference change, horizon), simulation time.</summary>
        double EndTime { get; }
    }
}

using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// One launch opportunity toward a target body (<see cref="ILaunchWindowCalculator"/>), an immutable value: the lift-off time at
    /// which a due-east launch puts the parking orbit's plane through the target's position at the arrival. SI, s since J2000.
    /// </summary>
    public readonly struct LaunchWindow
    {
        public LaunchWindow(BodyId body, BodyId target, double launchTime, double arrivalTime, double inclination, Vector3d planeNormal, double targetDeclination)
        {
            Body = body;
            Target = target;
            LaunchTime = launchTime;
            ArrivalTime = arrivalTime;
            Inclination = inclination;
            PlaneNormal = planeNormal;
            TargetDeclination = targetDeclination;
        }

        /// <summary>The launch site's body (the frame of <see cref="PlaneNormal"/>).</summary>
        public BodyId Body { get; }

        /// <summary>The body the plane is aimed at.</summary>
        public BodyId Target { get; }

        /// <summary>Lift-off, s since J2000.</summary>
        public double LaunchTime { get; }

        /// <summary>Lift-off plus the transit the window was asked for: when the target stands in the plane, s since J2000.</summary>
        public double ArrivalTime { get; }

        /// <summary>The parking orbit's inclination to the body's equator: the site's |latitude| for a due-east launch, rad.</summary>
        public double Inclination { get; }

        /// <summary>The parking orbit's unit normal (r × v) in the body's inertial frame: the site's local north at lift-off.</summary>
        public Vector3d PlaneNormal { get; }

        /// <summary>The target's declination above the body's equator at the arrival, rad.</summary>
        public double TargetDeclination { get; }
    }
}

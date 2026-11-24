using Spatium.Core.Math;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// What a vehicle near the ground needs to land (M4 brief §D read-outs; UX §7.2 and §12 "Surface"). SI units; speeds are
    /// relative to the turning surface; "up" is the local vertical at the centre of mass.
    /// </summary>
    public readonly struct SurfaceReadout
    {
        /// <summary>
        /// Below this horizontal surface speed <see cref="SurfaceHeading"/> has no direction, m/s (a numerical floor, not a tunable:
        /// under it the heading of a hovering vehicle would swing with every sensor-level wobble).
        /// </summary>
        public const double HeadingSpeedFloor = 1.0;

        public SurfaceReadout(
            double radarAltitude,
            double verticalSpeed,
            double horizontalSpeed,
            double forwardSpeed,
            double lateralSpeed,
            double timeToImpact,
            double stopHeight,
            double ignitionLatest,
            double hoverThrottle,
            double hoverTime,
            double staticMargin,
            double tipAngle,
            double impactSpeed,
            double tilt,
            double rigidTipLimit,
            Vector3d surfaceHeading,
            double stopDownrange = double.NaN,
            double stopLatitude = double.NaN,
            double stopLongitude = double.NaN,
            double stopDeltaVMargin = double.NaN,
            double stopGroundTime = double.NaN,
            double stopGroundSpeed = double.NaN)
        {
            StopGroundTime = stopGroundTime;
            StopGroundSpeed = stopGroundSpeed;
            StopDeltaVMargin = stopDeltaVMargin;
            StopDownrange = stopDownrange;
            StopLatitude = stopLatitude;
            StopLongitude = stopLongitude;
            RadarAltitude = radarAltitude;
            VerticalSpeed = verticalSpeed;
            HorizontalSpeed = horizontalSpeed;
            ForwardSpeed = forwardSpeed;
            LateralSpeed = lateralSpeed;
            TimeToImpact = timeToImpact;
            StopHeight = stopHeight;
            IgnitionLatest = ignitionLatest;
            HoverThrottle = hoverThrottle;
            HoverTime = hoverTime;
            StaticMargin = staticMargin;
            TipAngle = tipAngle;
            ImpactSpeed = impactSpeed;
            Tilt = tilt;
            RigidTipLimit = rigidTipLimit;
            SurfaceHeading = surfaceHeading;
        }

        /// <summary>The full-thrust stop's distance over the ground, m (UX return-and-entry §16); NaN when it cannot stop.</summary>
        public double StopDownrange { get; }

        /// <summary>The stop point: latitude of the ground below where the stop ends, rad (body-fixed); NaN when it cannot stop.</summary>
        public double StopLatitude { get; }

        /// <summary>The stop point's longitude, rad; NaN when it cannot stop.</summary>
        public double StopLongitude { get; }

        /// <summary>
        /// The current stage's Δv left over the Δv the full-thrust stop expends, m/s (UX return-and-entry §16: BRAKING's
        /// <c>dv margin</c>); −∞ when it cannot stop; NaN when the stop's integration gave no answer (<see cref="StopTrajectory.Known"/>).
        /// </summary>
        public double StopDeltaVMargin { get; }

        /// <summary>
        /// Seconds until the full-thrust stop's path reaches the ground still moving (S6 UX gate blocker 1: the warning's "impact in"); NaN when
        /// the stop ends above the ground or the path was not followed that far.
        /// </summary>
        public double StopGroundTime { get; }

        /// <summary>The surface speed at <see cref="StopGroundTime"/>, m/s (NaN with it).</summary>
        public double StopGroundSpeed { get; }

        /// <summary>
        /// How far above the ground below it the full-thrust stop ends: RDR − <see cref="StopHeight"/>, m (UX gate blocker 1: <c>STOP +9.8 km
        /// above terrain</c>); negative when full thrust cannot stop above the terrain (the one rule of the STOP warning), −∞ when it cannot stop;
        /// NaN when the stop is unknown (<see cref="StopHeight"/> NaN): no clearance, no warning.
        /// </summary>
        public double StopClearance => RadarAltitude - StopHeight;

        /// <summary>The lowest contact point (a deployed pad, else the hull) above the ground directly below it, m.</summary>
        public double RadarAltitude { get; }

        /// <summary>m/s, positive up.</summary>
        public double VerticalSpeed { get; }

        /// <summary>m/s.</summary>
        public double HorizontalSpeed { get; }

        /// <summary>The horizontal surface velocity along the vehicle's +Y (its forward, crew-side axis) projected level, m/s.</summary>
        public double ForwardSpeed { get; }

        /// <summary>…and along its +X (to the right of forward), m/s.</summary>
        public double LateralSpeed { get; }

        /// <summary>Ballistic (engine off) time until the radar altitude reaches 0: t = (v_z + √(v_z² + 2gh))/g, s.</summary>
        public double TimeToImpact { get; }

        /// <summary>
        /// <c>TTI</c> as shown (UX gate S6 re-run N4): the ballistic <paramref name="timeToImpact"/> only means something coasting down — no
        /// engine firing and the vertical speed <paramref name="verticalSpeed"/> (m/s, + up) negative; NaN (a dash) otherwise.
        /// </summary>
        public static double ShownTimeToImpact(double timeToImpact, bool engineFiring, double verticalSpeed) =>
            !engineFiring && verticalSpeed < 0 ? timeToImpact : double.NaN;

        /// <summary>
        /// Height lost nulling the surface velocity at full thrust from now, the net deceleration held against the surface velocity (the
        /// thrust carrying the weight), with the mass falling as it burns (<see cref="StopTrajectory"/>, UX return-and-entry §16: any regime,
        /// braking included); +∞ when full thrust cannot stop it; NaN when its integration ran out of steps (<see cref="StopTrajectory.Known"/>
        /// false: no answer, so no STOP row and no warning); 0 when the stop ends no lower than now, m.
        /// </summary>
        public double StopHeight { get; }

        /// <summary>
        /// Seconds of coasting left before a vertical full-thrust stop would end at the ground; 0 when
        /// already late; +∞ when full thrust cannot stop it; NaN while braking (a vertical coast-then-stop question; <see cref="StopBurn"/>).
        /// </summary>
        public double IgnitionLatest { get; }

        /// <summary>m·g/F_max: the throttle that holds a hover (above 1: cannot hover).</summary>
        public double HoverThrottle { get; }

        /// <summary>Hovering time on the current stage's propellant: (v_e/g)·ln(m/(m − m_p)), s.</summary>
        public double HoverTime { get; }

        /// <summary>The centre of mass's distance inside the pads' support polygon, seen along gravity, m (negative outside; NaN without three pads down).</summary>
        public double StaticMargin { get; }

        /// <summary>atan(margin/height): how much further it can lean before it tips, rad (NaN without three pads down).</summary>
        public double TipAngle { get; }
    
        /// <summary>
        /// The surface-relative speed at the impact point of <see cref="TimeToImpact"/>'s fall (the same propagation: engine off, the
        /// local g held over the fall, the horizontal speed kept): √(v_z² + 2gh + v_h²), m/s (NaN when there is no g to fall in).
        /// </summary>
        public double ImpactSpeed { get; }

        /// <summary>The vehicle's axis (+Z) from the local vertical at the centre of mass, rad.</summary>
        public double Tilt { get; }

        /// <summary>
        /// The tilt at which the centre of mass passes the support polygon's nearest edge on level ground, atan(margin/h) with "up" the
        /// vehicle's axis (<see cref="IStaticStability.RigidTipLimit"/>: the angle the touchdown report judges "tipped" by), rad (NaN
        /// without three pads down).
        /// </summary>
        public double RigidTipLimit { get; }

        /// <summary>
        /// The horizontal surface-relative velocity's direction (inertial unit vector), or zero below <see cref="HeadingSpeedFloor"/>.
        /// </summary>
        public Vector3d SurfaceHeading { get; }
    }
}

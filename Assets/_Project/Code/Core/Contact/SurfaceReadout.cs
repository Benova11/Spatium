namespace Spatium.Core.Contact
{
    /// <summary>
    /// What a vehicle near the ground needs to land (M4 brief §D read-outs; UX §7.2 and §12 "Surface"). SI units; speeds are
    /// relative to the turning surface; "up" is the local vertical at the centre of mass.
    /// </summary>
    public readonly struct SurfaceReadout
    {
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
            double tipAngle)
        {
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
        }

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
        /// Height lost stopping the descent at full thrust from now (brief §D "suicide burn"), with the mass falling as it burns and
        /// the thrust's vertical share F·cos(tilt) (<see cref="StopBurn"/>: the rocket equation's closed form); +∞ when full thrust
        /// cannot beat gravity; 0 when not descending; NaN while the horizontal speed exceeds the vertical one (braking), m.
        /// </summary>
        public double StopHeight { get; }

        /// <summary>
        /// Seconds of coasting left before a full-thrust stop (<see cref="StopHeight"/>'s burn) would end at the ground; 0 when
        /// already late; +∞ when full thrust cannot stop it; NaN while braking (as <see cref="StopHeight"/>).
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
    }
}

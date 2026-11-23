namespace Spatium.Core.Planning
{
    /// <summary>What the HUD's <c>next:</c> line under the warp ladder names (UX gate B3).</summary>
    public enum NextEventLineKind
    {
        /// <summary>No line.</summary>
        None = 0,

        /// <summary>A node's ignition.</summary>
        Node = 1,

        /// <summary>A sphere-of-influence change.</summary>
        ReferenceChange = 2,

        /// <summary>The next periapsis.</summary>
        Periapsis = 3,

        /// <summary>An unpowered impact on the ground.</summary>
        Impact = 4,

        /// <summary>The engage-by of EXEC's node.</summary>
        EngageBy = 5,

        /// <summary>A powered touchdown (full thrust can stop above the ground, review N6).</summary>
        Touchdown = 6,

        /// <summary>The entry interface on the current path.</summary>
        EntryInterface = 7,

        /// <summary>Under canopy: splashdown (or landing) at the present sink rate.</summary>
        Splashdown = 8,

        /// <summary>The next launch window on the pad (UX return-and-entry §5.3).</summary>
        LaunchWindow = 9,

        /// <summary>Into a body's shadow (M6; <c>next: eclipse (Moon) in …</c>; the body is the line's <see cref="NextEventLine.Body"/>).</summary>
        Eclipse = 10,

        /// <summary>Out of the shadow (<c>next: sunrise in …</c>).</summary>
        Sunrise = 11,

        /// <summary>Loss of signal (<c>next: LOS in …</c>; the occulting body, if one).</summary>
        SignalLoss = 12,

        /// <summary>Acquisition of signal (<c>next: AOS in …</c>).</summary>
        SignalAcquisition = 13,
    }

    /// <summary>
    /// The vehicle systems' times ahead for the <c>next:</c> line (M6; UX living-vehicle §3): shadow entry / sunrise and LOS / AOS (s from now, NaN
    /// for none: <c>Power.PowerReadout</c>, <c>Comms.CommsReadout</c>) with their bodies, and the next resource warp stop
    /// (<c>VehicleSystems.IVehicleSystems.NextStop</c>) for the line's second clause.
    /// </summary>
    public readonly struct SystemsAhead
    {
        public SystemsAhead(double shadowIn, double sunriseIn, Bodies.BodyId shadowBody, double losIn, double aosIn, Bodies.BodyId losBody, bool hasStop,
            VehicleSystems.SystemStop stop)
        {
            ShadowIn = shadowIn;
            SunriseIn = sunriseIn;
            ShadowBody = shadowBody;
            LosIn = losIn;
            AosIn = aosIn;
            LosBody = losBody;
            HasStop = hasStop;
            Stop = stop;
            Known = true;
        }

        /// <summary>False for <c>default</c> (no systems read-outs given: the line is Core's alone).</summary>
        public bool Known { get; }

        public static SystemsAhead None => new SystemsAhead(double.NaN, double.NaN, default, double.NaN, double.NaN, default, false, default);

        public double ShadowIn { get; }
        public double SunriseIn { get; }
        public Bodies.BodyId ShadowBody { get; }
        public double LosIn { get; }
        public double AosIn { get; }
        public Bodies.BodyId LosBody { get; }
        public bool HasStop { get; }
        public VehicleSystems.SystemStop Stop { get; }
    }

    /// <summary>The flight's state the <c>next:</c> line is chosen from (values, SI; NaN where unknown).</summary>
    public readonly struct NextEventLineInputs
    {
        public NextEventLineInputs(bool hasEvent, NextEvent next, double now, bool thrusting, bool ascentActive, bool poweredTouchdown,
            double timeToInterface, bool underCanopy, double heightAboveSurface, double verticalSpeed, SystemsAhead systems = default)
        {
            Systems = systems;
            HasEvent = hasEvent;
            Next = next;
            Now = now;
            Thrusting = thrusting;
            AscentActive = ascentActive;
            PoweredTouchdown = poweredTouchdown;
            TimeToInterface = timeToInterface;
            UnderCanopy = underCanopy;
            HeightAboveSurface = heightAboveSurface;
            VerticalSpeed = verticalSpeed;
        }

        /// <summary>Core's next event on the path exists (<see cref="INextEventQuery"/>).</summary>
        public bool HasEvent { get; }

        public NextEvent Next { get; }

        /// <summary>Simulation time now, s.</summary>
        public double Now { get; }

        /// <summary>The engines give thrust now (> 0).</summary>
        public bool Thrusting { get; }

        /// <summary>An ASCENT program (Earth or lunar) is flying.</summary>
        public bool AscentActive { get; }

        /// <summary>The landing column's STOP rule says full thrust stops above the ground (a powered touchdown, not an impact).</summary>
        public bool PoweredTouchdown { get; }

        /// <summary>Time to the entry interface on the current path, s; negative once past it, NaN without an entry.</summary>
        public double TimeToInterface { get; }

        /// <summary>A parachute set is out (reefed or full).</summary>
        public bool UnderCanopy { get; }

        /// <summary>Height above the surface below, m.</summary>
        public double HeightAboveSurface { get; }

        /// <summary>Vertical speed, m/s (negative descending).</summary>
        public double VerticalSpeed { get; }

        /// <summary>The vehicle systems' times ahead (M6); default: none.</summary>
        public SystemsAhead Systems { get; }
    }

    /// <summary>The <c>next:</c> line's choice: a kind and the time to it, s.</summary>
    public readonly struct NextEventLine
    {
        public NextEventLine(NextEventLineKind kind, double timeLeft, NextEvent source, Bodies.BodyId body = default, bool hasStop = false,
            VehicleSystems.SystemStop stop = default)
        {
            Kind = kind;
            TimeLeft = timeLeft;
            Source = source;
            Body = body;
            HasStop = hasStop;
            Stop = stop;
        }

        /// <summary>The body a systems line names (the shadow's, or the one hiding the stations); none otherwise.</summary>
        public Bodies.BodyId Body { get; }

        /// <summary>
        /// The second clause (UX living-vehicle §3: <c>· stop: battery empty in 1h 12m</c>): the next resource warp stop, when the line's own event
        /// is not one. Its time is <see cref="Stop"/>'s.
        /// </summary>
        public bool HasStop { get; }

        public VehicleSystems.SystemStop Stop { get; }

        public static NextEventLine None => new NextEventLine(NextEventLineKind.None, double.NaN, default);

        public NextEventLineKind Kind { get; }

        /// <summary>Time to the event, s (≥ 0).</summary>
        public double TimeLeft { get; }

        /// <summary>Core's event behind the line (its body and node); default for the entry interface and splashdown.</summary>
        public NextEvent Source { get; }
    }

    /// <summary>
    /// The <c>next:</c> line's one rule (UX gate B3), pure: what the HUD names after the warp ladder.
    /// <list type="number">
    /// <item>Under canopy: <c>splashdown est.</c> at the present sink rate (height over descent rate); none while not sinking.</item>
    /// <item>Before the entry interface, when the path enters the atmosphere no later than Core's next event, or that event is a periapsis or
    /// an impact (which lie inside the atmosphere): <c>entry interface</c>.</item>
    /// <item>Inside the atmosphere after the interface, chutes not out: none (a vacuum impact prediction is not what happens).</item>
    /// <item>An impact: none while an ASCENT flies; a <c>touchdown est.</c> when the STOP rule says full thrust stops above the ground; none
    /// while thrusting otherwise (a powered climb's conic falls back to the ground but the flight does not); else the impact.</item>
    /// <item>Otherwise Core's event as it is.</item>
    /// <item>M6: a shadow entry, sunrise, LOS or AOS (<see cref="SystemsAhead"/>) earlier than that line takes its place (never the canopy's or the
    /// entry interface's); the next resource warp stop rides along as the second clause.</item>
    /// </list>
    /// </summary>
    public static class NextEventLineRule
    {
        public static NextEventLine Select(in NextEventLineInputs f)
        {
            NextEventLine line = Core(in f);
            if (!f.Systems.Known)
            {
                return line;
            }

            line = Earlier(line, f.Systems.ShadowIn, NextEventLineKind.Eclipse, f.Systems.ShadowBody);
            line = Earlier(line, f.Systems.SunriseIn, NextEventLineKind.Sunrise, default);
            line = Earlier(line, f.Systems.LosIn, NextEventLineKind.SignalLoss, f.Systems.LosBody);
            line = Earlier(line, f.Systems.AosIn, NextEventLineKind.SignalAcquisition, default);
            return f.Systems.HasStop ? new NextEventLine(line.Kind, line.TimeLeft, line.Source, line.Body, true, f.Systems.Stop) : line;
        }

        /// <summary>A systems event (M6) replaces the line when it comes first; it never displaces the canopy or the entry lines.</summary>
        static NextEventLine Earlier(NextEventLine line, double timeLeft, NextEventLineKind kind, Bodies.BodyId body)
        {
            bool held = line.Kind == NextEventLineKind.Splashdown || line.Kind == NextEventLineKind.EntryInterface;
            return !held && timeLeft >= 0 && (line.Kind == NextEventLineKind.None || timeLeft < line.TimeLeft)
                ? new NextEventLine(kind, timeLeft, default, body)
                : line;
        }

        static NextEventLine Core(in NextEventLineInputs f)
        {
            if (f.UnderCanopy)
            {
                return f.VerticalSpeed < 0 && f.HeightAboveSurface >= 0
                    ? new NextEventLine(NextEventLineKind.Splashdown, f.HeightAboveSurface / -f.VerticalSpeed, default)
                    : NextEventLine.None;
            }

            if (f.TimeToInterface > 0)
            {
                bool before = !f.HasEvent || f.Now + f.TimeToInterface <= f.Next.EventTime
                              || f.Next.Kind == NextEventKind.Periapsis || f.Next.Kind == NextEventKind.Impact;
                if (before)
                {
                    return new NextEventLine(NextEventLineKind.EntryInterface, f.TimeToInterface, default);
                }
            }
            else if (f.TimeToInterface <= 0)
            {
                // Past the interface (NaN compares false: no entry on this path).
                return NextEventLine.None;
            }

            if (!f.HasEvent)
            {
                return NextEventLine.None;
            }

            double left = System.Math.Max(0.0, f.Next.EventTime - f.Now);
            switch (f.Next.Kind)
            {
                case NextEventKind.Impact:
                    if (f.AscentActive)
                    {
                        return NextEventLine.None;
                    }

                    if (f.PoweredTouchdown)
                    {
                        return new NextEventLine(NextEventLineKind.Touchdown, left, f.Next);
                    }

                    return f.Thrusting ? NextEventLine.None : new NextEventLine(NextEventLineKind.Impact, left, f.Next);
                case NextEventKind.NodeIgnition:
                    return new NextEventLine(NextEventLineKind.Node, left, f.Next);
                case NextEventKind.ReferenceChange:
                    return new NextEventLine(NextEventLineKind.ReferenceChange, left, f.Next);
                case NextEventKind.Periapsis:
                    return new NextEventLine(NextEventLineKind.Periapsis, left, f.Next);
                case NextEventKind.EngageBy:
                    return new NextEventLine(NextEventLineKind.EngageBy, left, f.Next);
                case NextEventKind.LaunchWindow:
                    return new NextEventLine(NextEventLineKind.LaunchWindow, left, f.Next);
                default:
                    return NextEventLine.None;
            }
        }
    }
}

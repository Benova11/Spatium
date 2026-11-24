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

        /// <summary>ASCENT flying: orbit insertion at the guidance's time-to-go (<c>next: orbit in …</c>, S6 UX gate SF4).</summary>
        Orbit = 14,

        /// <summary>Inside the atmosphere after the interface, chutes not out: the next set's barometric altitude at the present sink rate (<c>next: drogue est. in …</c>).</summary>
        Drogue = 15,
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
            double timeToInterface, bool underCanopy, double heightAboveSurface, double verticalSpeed, SystemsAhead systems = default,
            in PhaseAhead phase = default)
        {
            Phase = phase;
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

        /// <summary>The flight phase's own end (S6 UX gate SF4); default: none known.</summary>
        public PhaseAhead Phase { get; }
    }

    /// <summary>
    /// What the phase lines need (S6 UX gate SF4: the <c>next:</c> line by phase): ASCENT's time to orbit, DESCENT engaged, the next parachute
    /// set's deploy altitude, down (splashed or landed after an entry), and how long after a phase's end a resource stop still rides along.
    /// </summary>
    public readonly struct PhaseAhead
    {
        public PhaseAhead(double ascentTimeToGo, bool descentEngaged, double nextChuteAltitude, double altitude, bool down, double stopGrace)
        {
            AscentTimeToGo = ascentTimeToGo;
            DescentEngaged = descentEngaged;
            NextChuteAltitude = nextChuteAltitude;
            Altitude = altitude;
            Down = down;
            StopGrace = stopGrace;
            Known = true;
        }

        /// <summary>False for <c>default</c>: the rule's lines before SF4.</summary>
        public bool Known { get; }

        /// <summary>ASCENT's guidance time-to-go to insertion, s (NaN open loop or no ASCENT).</summary>
        public double AscentTimeToGo { get; }

        /// <summary>DESCENT is engaged (armed or flying).</summary>
        public bool DescentEngaged { get; }

        /// <summary>The next parachute set not yet out: its barometric deploy altitude, m (NaN: none left, or no chutes).</summary>
        public double NextChuteAltitude { get; }

        /// <summary>Altitude above the datum the barometric rule reads, m.</summary>
        public double Altitude { get; }

        /// <summary>Down after an entry (splashed or landed): no line.</summary>
        public bool Down { get; }

        /// <summary>During a phase line, a resource stop rides along only if its consequence comes before the phase's end plus this, s.</summary>
        public double StopGrace { get; }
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
    /// <item>S6 UX gate SF4, by phase (<see cref="PhaseAhead"/>): nothing once down; ASCENT <c>orbit in</c> (its time-to-go); DESCENT
    /// <c>touchdown est.</c> (height over sink rate); ENTRY <c>drogue est.</c> after the interface, then <c>splashdown est.</c> under canopy. A phase
    /// line is never displaced by a systems event, and the stop clause rides along only when its consequence comes before the phase's end plus
    /// <see cref="PhaseAhead.StopGrace"/>.</item>
    /// </list>
    /// </summary>
    public static class NextEventLineRule
    {
        public static NextEventLine Select(in NextEventLineInputs f)
        {
            if (f.Phase.Known && f.Phase.Down)
            {
                return NextEventLine.None;
            }

            NextEventLine line = PhaseLine(in f, out bool phase);
            if (!phase)
            {
                line = Core(in f);
            }

            if (!f.Systems.Known)
            {
                return line;
            }

            line = Earlier(line, f.Systems.ShadowIn, NextEventLineKind.Eclipse, f.Systems.ShadowBody);
            line = Earlier(line, f.Systems.SunriseIn, NextEventLineKind.Sunrise, default);
            line = Earlier(line, f.Systems.LosIn, NextEventLineKind.SignalLoss, f.Systems.LosBody);
            line = Earlier(line, f.Systems.AosIn, NextEventLineKind.SignalAcquisition, default);
            bool stop = f.Systems.HasStop;
            if (stop && f.Phase.Known && Held(line.Kind))
            {
                // A phase line: the stop rides along only when its consequence comes before the phase's end plus the grace.
                stop = f.Systems.Stop.ConsequenceTime - f.Now <= line.TimeLeft + f.Phase.StopGrace;
            }

            return stop ? new NextEventLine(line.Kind, line.TimeLeft, line.Source, line.Body, true, f.Systems.Stop) : line;
        }

        /// <summary>The phase lines (SF4): never displaced by a systems event.</summary>
        static bool Held(NextEventLineKind kind) =>
            kind == NextEventLineKind.Splashdown || kind == NextEventLineKind.EntryInterface || kind == NextEventLineKind.Orbit
            || kind == NextEventLineKind.Drogue || kind == NextEventLineKind.Touchdown;

        /// <summary>SF4: the line a flight phase names; <paramref name="phase"/> false when no phase decides (Core's events then).</summary>
        static NextEventLine PhaseLine(in NextEventLineInputs f, out bool phase)
        {
            phase = false;
            if (!f.Phase.Known || f.UnderCanopy)
            {
                return NextEventLine.None;
            }

            if (f.AscentActive)
            {
                phase = true;
                double toGo = f.Phase.AscentTimeToGo;
                return toGo >= 0 && !double.IsInfinity(toGo) ? new NextEventLine(NextEventLineKind.Orbit, toGo, default) : NextEventLine.None;
            }

            if (f.TimeToInterface <= 0)
            {
                // Past the interface, chutes not out: the next set's barometric altitude at the present sink rate.
                phase = true;
                double above = f.Phase.Altitude - f.Phase.NextChuteAltitude;
                return f.VerticalSpeed < 0 && above >= 0 ? new NextEventLine(NextEventLineKind.Drogue, above / -f.VerticalSpeed, default) : NextEventLine.None;
            }

            if (f.Phase.DescentEngaged && !(f.TimeToInterface > 0))
            {
                phase = true;
                return f.VerticalSpeed < 0 && f.HeightAboveSurface >= 0
                    ? new NextEventLine(NextEventLineKind.Touchdown, f.HeightAboveSurface / -f.VerticalSpeed, f.Next)
                    : NextEventLine.None;
            }

            return NextEventLine.None;
        }

        /// <summary>A systems event (M6) replaces the line when it comes first; it never displaces the canopy, entry or phase lines.</summary>
        static NextEventLine Earlier(NextEventLine line, double timeLeft, NextEventLineKind kind, Bodies.BodyId body)
        {
            bool held = Held(line.Kind);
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

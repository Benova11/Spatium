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

        /// <summary>
        /// Inside the atmosphere after the interface, chutes not out: the first set's barometric altitude, no time (UX gate S6 re-run C2: the
        /// entry predictor gives no time to it, and altitude over the sink rate is not one — <c>next: drogue at 7.0 km</c>).
        /// </summary>
        Drogue = 15,

        /// <summary>Under the first canopy with a set still packed: that set's barometric altitude (<c>next: mains at 3.0 km</c>).</summary>
        Mains = 16,

        /// <summary>A planned burn executing: its cut-off at the BURN read-out's time left (<c>next: cut-off in 4m 12s</c>; C2, RT 13).</summary>
        CutOff = 17,

        /// <summary>A parachute set is still packed but the recovery system is disarmed: no deploy is promised (<c>next: chutes DISARMED</c>, T19 SF2).</summary>
        ChutesDisarmed = 18,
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
    /// What the phase lines need (S6 UX gate SF4: the <c>next:</c> line by phase; re-run C2): ASCENT's time to orbit, DESCENT engaged and its
    /// guidance's time to touchdown, the next parachute set's deploy altitude, the canopy descent's time to the ground, a planned burn executing
    /// and its time left, landed (on a surface, not after an entry), down after an entry, and how long after a phase's end a resource stop
    /// still rides along.
    /// </summary>
    public readonly struct PhaseAhead
    {
        public PhaseAhead(double ascentTimeToGo, bool descentEngaged, double nextChuteAltitude, double altitude, bool down, double stopGrace,
            double touchdownIn = double.NaN, double canopyTimeToGround = double.NaN, bool burning = false, double burnTimeLeft = double.NaN,
            bool landed = false, bool chutesArmed = true)
        {
            ChutesArmed = chutesArmed;
            AscentTimeToGo = ascentTimeToGo;
            DescentEngaged = descentEngaged;
            NextChuteAltitude = nextChuteAltitude;
            Altitude = altitude;
            Down = down;
            StopGrace = stopGrace;
            TouchdownIn = touchdownIn;
            CanopyTimeToGround = canopyTimeToGround;
            Burning = burning;
            BurnTimeLeft = burnTimeLeft;
            Landed = landed;
            Known = true;
        }

        /// <summary>False for <c>default</c>: the rule's lines before SF4.</summary>
        public bool Known { get; }

        /// <summary>ASCENT's guidance time-to-go to insertion, s (NaN open loop or no ASCENT).</summary>
        public double AscentTimeToGo { get; }

        /// <summary>DESCENT is engaged (armed or flying).</summary>
        public bool DescentEngaged { get; }

        /// <summary>
        /// DESCENT's own time to touchdown (<c>Flight.DescentTimeToGo</c>: APPROACH's time-to-go to the low gate plus the terminal law's descent
        /// from it), s; NaN where the guidance has none (ARMED, BRAKING): the line then names the touchdown without a time.
        /// </summary>
        public double TouchdownIn { get; }

        /// <summary>The next parachute set not yet out: its barometric deploy altitude, m (NaN: none left, or no chutes).</summary>
        public double NextChuteAltitude { get; }

        /// <summary>
        /// Under canopy: the time to the ground at the sets' equilibrium descent rate in the air below (<c>Recovery.ParachuteDescent</c>), s; NaN
        /// unknown.
        /// </summary>
        public double CanopyTimeToGround { get; }

        /// <summary>The recovery system is armed (the barometric switch deploys the next set only then; default true).</summary>
        public bool ChutesArmed { get; }

        /// <summary>Altitude above the datum the barometric rule reads, m.</summary>
        public double Altitude { get; }

        /// <summary>Down after an entry (splashed or landed): no line.</summary>
        public bool Down { get; }

        /// <summary>A planned burn (a plan node) is executing.</summary>
        public bool Burning { get; }

        /// <summary>The executing burn's time left (the BURN read-out's), s; NaN until it is sensed.</summary>
        public double BurnTimeLeft { get; }

        /// <summary>Landed on a surface (not down after an entry): no event of its own, the resource stop always rides (C1).</summary>
        public bool Landed { get; }

        /// <summary>A resource stop rides along only if its consequence comes before the line's planned event plus this, s (SF4, N6).</summary>
        public double StopGrace { get; }
    }

    /// <summary>The <c>next:</c> line's choice: a kind and the time to it, s — or the altitude it comes at, m.</summary>
    public readonly struct NextEventLine
    {
        public NextEventLine(NextEventLineKind kind, double timeLeft, NextEvent source, Bodies.BodyId body = default, bool hasStop = false,
            VehicleSystems.SystemStop stop = default, double altitude = double.NaN)
        {
            Kind = kind;
            TimeLeft = timeLeft;
            Source = source;
            Body = body;
            HasStop = hasStop;
            Stop = stop;
            Altitude = altitude;
            HasAltitude = !double.IsNaN(altitude);
        }

        /// <summary>The body a systems line names (the shadow's, or the one hiding the stations); none otherwise.</summary>
        public Bodies.BodyId Body { get; }

        /// <summary>
        /// The second clause (UX living-vehicle §3: <c>· stop: battery empty in 1h 12m</c>): the next resource warp stop, when the line's own event
        /// is not one. Its time is <see cref="Stop"/>'s. With <see cref="Kind"/> None the clause is the whole line (landed: <c>stop: battery empty in 2h 22m</c>).
        /// </summary>
        public bool HasStop { get; }

        public VehicleSystems.SystemStop Stop { get; }

        public static NextEventLine None => new NextEventLine(NextEventLineKind.None, double.NaN, default);

        public NextEventLineKind Kind { get; }

        /// <summary>Time to the event, s (≥ 0); NaN when the simulation has no time for it (the line names it without one, or at <see cref="Altitude"/>).</summary>
        public double TimeLeft { get; }

        /// <summary>The line names an altitude, not a time (<c>next: drogue at 7.0 km</c>).</summary>
        public bool HasAltitude { get; }

        /// <summary>The altitude above the datum the event comes at, m (with <see cref="HasAltitude"/>).</summary>
        public double Altitude { get; }

        /// <summary>Core's event behind the line (its body and node); default for the entry interface and splashdown.</summary>
        public NextEvent Source { get; }

        /// <summary>This line with the resource stop's clause.</summary>
        public NextEventLine WithStop(VehicleSystems.SystemStop stop) =>
            new NextEventLine(Kind, TimeLeft, Source, Body, true, stop, HasAltitude ? Altitude : double.NaN);
    }

    /// <summary>
    /// The <c>next:</c> line's one rule (UX gate B3), pure: what the HUD names after the warp ladder. Never a time the simulation does not believe
    /// (UX gate S6 re-run C2): where no model gives one, the line names the event without a time, or the altitude it comes at.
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
    /// <item>By phase (<see cref="PhaseAhead"/>; SF4, re-run C1/C2/N6): after an entry, nothing; landed, the stop clause alone; under canopy
    /// <c>mains at</c> the next set's altitude while one is packed, else <c>splashdown est.</c> at the canopy's equilibrium descent; ASCENT
    /// <c>orbit in</c> (its time-to-go); a planned burn executing, <c>cut-off in</c> (BURN's time left); past the interface <c>drogue at</c> the
    /// first set's altitude; DESCENT <c>touchdown est.</c> at its guidance's time to touchdown (none in BRAKING). A phase line is never displaced
    /// by a systems event. The stop clause rides along only when its consequence comes before the line's planned event (the phase's or Core's,
    /// not a systems event) plus <see cref="PhaseAhead.StopGrace"/> — a timeless event counts as now — or when there is no planned event.</item>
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

            NextEventLine planned = line;
            line = Earlier(line, f.Systems.ShadowIn, NextEventLineKind.Eclipse, f.Systems.ShadowBody);
            line = Earlier(line, f.Systems.SunriseIn, NextEventLineKind.Sunrise, default);
            line = Earlier(line, f.Systems.LosIn, NextEventLineKind.SignalLoss, f.Systems.LosBody);
            line = Earlier(line, f.Systems.AosIn, NextEventLineKind.SignalAcquisition, default);
            bool stop = f.Systems.HasStop;
            if (stop && f.Phase.Known && planned.Kind != NextEventLineKind.None)
            {
                // N6: the stop rides along only when its consequence comes before the planned event plus the grace; the SYSTEMS row carries it otherwise.
                double end = planned.TimeLeft >= 0 && !double.IsInfinity(planned.TimeLeft) ? planned.TimeLeft : 0.0;
                stop = f.Systems.Stop.ConsequenceTime - f.Now <= end + f.Phase.StopGrace;
            }

            return stop ? line.WithStop(f.Systems.Stop) : line;
        }

        /// <summary>The phase lines (SF4): never displaced by a systems event.</summary>
        static bool Held(NextEventLineKind kind) =>
            kind == NextEventLineKind.Splashdown || kind == NextEventLineKind.EntryInterface || kind == NextEventLineKind.Orbit
            || kind == NextEventLineKind.Drogue || kind == NextEventLineKind.Touchdown || kind == NextEventLineKind.Mains
            || kind == NextEventLineKind.CutOff || kind == NextEventLineKind.ChutesDisarmed;

        /// <summary>A time worth naming: finite and not past; NaN otherwise (the line then names its event without one).</summary>
        static double Time(double seconds) => seconds >= 0 && !double.IsInfinity(seconds) ? seconds : double.NaN;

        /// <summary>The line at an altitude, when the vehicle is still above it; none otherwise.</summary>
        static NextEventLine At(NextEventLineKind kind, double altitude, double now) =>
            altitude >= 0 && now >= altitude ? new NextEventLine(kind, double.NaN, default, default, false, default, altitude) : NextEventLine.None;

        /// <summary>SF4: the line a flight phase names; <paramref name="phase"/> false when no phase decides (Core's events then).</summary>
        static NextEventLine PhaseLine(in NextEventLineInputs f, out bool phase)
        {
            phase = false;
            if (!f.Phase.Known)
            {
                return NextEventLine.None;
            }

            if (f.Phase.Landed)
            {
                // C1: landed, no event of the flight's own — the stop clause alone (a systems event may still be named).
                phase = true;
                return NextEventLine.None;
            }

            if (f.UnderCanopy)
            {
                // C2 (b), (c): under the drogues the mains' altitude; under the mains the descent at the canopy's equilibrium rate.
                phase = true;
                if (!double.IsNaN(f.Phase.NextChuteAltitude) && !f.Phase.ChutesArmed)
                {
                    return new NextEventLine(NextEventLineKind.ChutesDisarmed, double.NaN, default);
                }

                return !double.IsNaN(f.Phase.NextChuteAltitude)
                    ? At(NextEventLineKind.Mains, f.Phase.NextChuteAltitude, f.Phase.Altitude)
                    : new NextEventLine(NextEventLineKind.Splashdown, Time(f.Phase.CanopyTimeToGround), default);
            }

            if (f.AscentActive)
            {
                phase = true;
                double toGo = f.Phase.AscentTimeToGo;
                return toGo >= 0 && !double.IsInfinity(toGo) ? new NextEventLine(NextEventLineKind.Orbit, toGo, default) : NextEventLine.None;
            }

            if (f.Phase.Burning)
            {
                // C2 (RT 13): a planned burn in progress — its end, not an event the burn is about to remove.
                phase = true;
                return new NextEventLine(NextEventLineKind.CutOff, Time(f.Phase.BurnTimeLeft), default);
            }

            if (f.TimeToInterface <= 0)
            {
                // C2 (a): past the interface, chutes not out — the first set's altitude (the entry predictor gives no time to it).
                phase = true;
                if (!double.IsNaN(f.Phase.NextChuteAltitude) && !f.Phase.ChutesArmed)
                {
                    return new NextEventLine(NextEventLineKind.ChutesDisarmed, double.NaN, default);
                }

                return At(NextEventLineKind.Drogue, f.Phase.NextChuteAltitude, f.Phase.Altitude);
            }

            if (f.Phase.DescentEngaged && !(f.TimeToInterface > 0))
            {
                // C2 (d): the guidance's own time to touchdown from APPROACH on; in BRAKING the touchdown without one (never height over sink rate).
                phase = true;
                return new NextEventLine(NextEventLineKind.Touchdown, Time(f.Phase.TouchdownIn), f.Next);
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

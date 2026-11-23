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
    }

    /// <summary>The flight's state the <c>next:</c> line is chosen from (values, SI; NaN where unknown).</summary>
    public readonly struct NextEventLineInputs
    {
        public NextEventLineInputs(bool hasEvent, NextEvent next, double now, bool thrusting, bool ascentActive, bool poweredTouchdown,
            double timeToInterface, bool underCanopy, double heightAboveSurface, double verticalSpeed)
        {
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
    }

    /// <summary>The <c>next:</c> line's choice: a kind and the time to it, s.</summary>
    public readonly struct NextEventLine
    {
        public NextEventLine(NextEventLineKind kind, double timeLeft, NextEvent source)
        {
            Kind = kind;
            TimeLeft = timeLeft;
            Source = source;
        }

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
    /// </list>
    /// </summary>
    public static class NextEventLineRule
    {
        public static NextEventLine Select(in NextEventLineInputs f)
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

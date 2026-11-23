namespace Spatium.Gameplay.Hud
{
    /// <summary>Alert levels (UX spec §2.5), lowest first. Shown with a word and a shape, never colour alone.</summary>
    public enum AlertLevel
    {
        Advisory,
        Caution,
        Warning,
    }

    /// <summary>What an alert is about. The UI's text table is the one place each kind becomes words.</summary>
    public enum AlertKind
    {
        ImpactPredicted,
        PeriapsisInAtmosphere,
        PropellantDepleted,
        WarpLimited,
        SphereOfInfluenceEntered,
        SphereOfInfluenceLeft,
        VehicleDestroyed,
        SpeedFrameSwitched,
        AscentEngaged,
        AscentDisengaged,

        /// <summary>The ascent program reached orbit and disengaged itself. Values: apoapsis, periapsis altitude (m).</summary>
        AscentComplete,

        /// <summary>
        /// The ascent program let go with its ascent stages (up to the payload marker) spent short of orbit; it never fires the payload's.
        /// Subject: body. Values: apoapsis, periapsis altitude (m).
        /// </summary>
        AscentStagesSpent,

        /// <summary>The ascent program cut off and the orbit was not its target (an overshoot or short). Subject: body. Values: apoapsis, periapsis altitude (m).</summary>
        AscentOrbitMissed,

        /// <summary>
        /// EXEC or DESCENT engaged (the ascent keeps <see cref="AscentEngaged"/>). Code: the program (<c>FlightProgramId</c>).
        /// </summary>
        ProgramEngaged,

        /// <summary>
        /// A program let go (any outcome the ascent's own alerts do not word). Code: program × 1000 + <c>ProgramOutcome</c>. Values:
        /// the report's two numbers. Subject: the reference body.
        /// </summary>
        ProgramEnded,

        /// <summary>
        /// A program refused to engage. Code: program × 1000 + <c>ProgramRefusalKind</c>. Values: the refusal's two numbers. Subject:
        /// the reference body. Subject2: the refusal's index (node or stage), as text.
        /// </summary>
        ProgramRefused,

        /// <summary>q·α above the caution threshold. Subject: body. Values: dynamic pressure (Pa), angle of attack (rad).</summary>
        AerodynamicLoad,

        /// <summary>The dynamic-pressure peak has passed. Value: the peak (Pa).</summary>
        MaxQPassed,

        /// <summary>A separation dropped a piece without engines (a fairing). Subject: the part's name.</summary>
        Jettisoned,

        /// <summary>A stage's engine shut down. Subject: stage (<c>S2</c>). Value: restarts left (−1 unlimited).</summary>
        EngineShutdown,

        /// <summary>A stage's engine relit. Subject: stage. Value: restarts left (−1 unlimited).</summary>
        EngineRelit,

        /// <summary>A throttle-up asked a shut-down engine with no restarts left to relight. Subject: stage.</summary>
        EngineRestartUnavailable,

        /// <summary>A connection's load near its limit. Subject: connection label. Subject2: load component. Value: load / limit.</summary>
        StructuralLoad,

        /// <summary>A connection broke. Subject: the part's label. Subject2: the load component (or <c>overload</c>).</summary>
        StructuralFailure,

        /// <summary>
        /// Airless descent (planning UX §7.3): full thrust cannot stop above the terrain (STOP ≥ RDR). Subject: body. Values: time to
        /// impact (s), ballistic impact speed (m/s). Replaces the impact warning below the surface-frame ceiling.
        /// </summary>
        StopUnsafe,

        /// <summary>Legs stowed close to the ground (UX §7.1). Subject: body. Value: radar altitude (m).</summary>
        LegsStowed,

        /// <summary>
        /// A touchdown finished (UX §7.6). Code: <see cref="TouchdownAlertCode"/> (outcome, first cause, the leg and its cause). Values:
        /// the cause's measured value and its limit (sink/horizontal m/s, slope or tilt rad); for a landing within limits the sink and
        /// horizontal speeds. Subject: body. Subject2: the label of a part that broke during the touchdown (then a warning), or empty.
        /// </summary>
        Touchdown,

        /// <summary>The vehicle leans past its support polygon (UX §7.6). Subject: body. Values: tilt, tip angle (rad).</summary>
        Tipping,

        /// <summary>A redesignation was refused (UX §7.5). Code: <c>RedesignationOutcome</c>. Values: the move asked for, the reach (m).</summary>
        Redesignation,

        /// <summary>
        /// The next node's engage-by has passed with EXEC not engaged (UX return-and-entry §4). Values: the turn time (s), the time to
        /// ignition (s).
        /// </summary>
        EngageTooLate,
    }

    /// <summary>
    /// One alert as data: the physical cause (kind), its subject (body or stage, e.g. <c>Earth</c>, <c>S1</c>) and the
    /// values the text quotes, in SI. <see cref="Serial"/> changes whenever a different alert becomes current.
    /// </summary>
    public readonly struct HudAlert
    {
        public HudAlert(int serial, AlertKind kind, AlertLevel level, bool sticky, string subject, string subject2, double value, double value2, int code)
        {
            Code = code;
            Serial = serial;
            Kind = kind;
            Level = level;
            Sticky = sticky;
            Subject = subject;
            Subject2 = subject2;
            Value = value;
            Value2 = value2;
        }

        public int Serial { get; }
        public AlertKind Kind { get; }
        public AlertLevel Level { get; }

        /// <summary>Stays until the situation is resolved (e.g. vehicle lost).</summary>
        public bool Sticky { get; }

        public string Subject { get; }
        public string Subject2 { get; }
        public double Value { get; }
        public double Value2 { get; }

        /// <summary>A kind-specific code (for <see cref="AlertKind.WarpLimited"/>: the <c>WarpLimitReason</c>).</summary>
        public int Code { get; }
    }

    /// <summary>The alert line's source (UX spec §2.5): the most severe, most recent alert and how many others are active.</summary>
    public interface IAlertFeed
    {
        bool HasAlert { get; }

        HudAlert Current { get; }

        /// <summary>Other active alerts (the <c>+2</c> badge).</summary>
        int OthersCount { get; }

        /// <summary>The highest level among active alerts; meaningful only when <see cref="HasAlert"/>.</summary>
        AlertLevel HighestLevel { get; }

        /// <summary>Is an alert of this kind active (shown or behind the badge)? Read-outs colour themselves with it.</summary>
        bool IsActive(AlertKind kind);
    }
}

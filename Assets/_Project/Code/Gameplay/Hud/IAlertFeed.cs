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
        /// Airless descent (planning UX §7.3): full thrust cannot stop above the terrain (STOP ≥ RDR). Subject: body. Values: time until the
        /// full-thrust path meets the ground (s) and its speed there (m/s) — S6 UX gate blocker 1. Replaces the impact warning below the
        /// surface-frame ceiling.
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

        /// <summary>Sensed acceleration above the crew's limit now (UX return-and-entry §12). Values: g now, the limit (m/s²).</summary>
        CrewLimitHigh,

        /// <summary>A run over the crew limit ended (§12). Values: its peak (m/s²), its duration (s), value3 the limit (m/s²).</summary>
        CrewLimitExceeded,

        /// <summary>A parachute set tore (§10.2). Subject: the set's name. Values: q at deployment, the q limit (Pa).</summary>
        ChuteTorn,

        /// <summary>Mains still packed below their band (§10.2). Value: the band's floor (m).</summary>
        MainsNotDeployed,

        /// <summary>The barometric rule holds the mains over their q limit (§10.2). Values: q, the limit (Pa), value3 the wait (s).</summary>
        MainsHeld,

        /// <summary>A stage still covers the heat shield close to the interface (§8.2). Subject: the stage. Value: time to the interface (s).</summary>
        StageAttached,

        /// <summary>The interface crossed with a stage over the shield (§8.2). Subject: the stage.</summary>
        EnteringStageAttached,

        /// <summary>The heat shield off the airflow in the air (§8.2). Value: the angle (rad).</summary>
        ShieldOffAirflow,

        /// <summary>Parachutes disarmed inside the interface (§8.2).</summary>
        ChutesDisarmed,

        /// <summary>Back out of the atmosphere after entering (§12 skip-out). Subject: body. Values: apoapsis altitude (m), time to the next entry (s).</summary>
        SkippedOut,

        /// <summary>Climbing, lift up would skip out (§9.2's skip cue, S5 T8). Subject: body. Value: the bank guidance commands (rad).</summary>
        SkipCue,

        /// <summary>Climbing, the bank flown would leave the air (§9.2, S5 T8). Subject: body. Values: the exit speed (m/s), time to the next entry (s).</summary>
        ExitPredicted,

        /// <summary>
        /// A recoverable vehicle came down (§10.3). Code: <c>TouchdownOutcome</c> × 10 + <c>SurfaceKind</c>. Subject: body. Values: sink rate
        /// (m/s), then the peak g (m/s², within limits on water) or the hull's limit (m/s); value3/value4 latitude, longitude (rad).
        /// </summary>
        Splashdown,

        /// <summary>The current path enters outside the corridor (§7.4). Code: <c>EntryCorridorFit</c>. Subject: body. Values: γ, the limit crossed (rad).</summary>
        EntryOutsideCorridor,

        /// <summary>
        /// A TEI node was proposed (UX §7.5, gate S10). Subject: the stage that flies it. Values: value2 its Δv, value3 the TEI budget, value4
        /// the stage's Δv (m/s); caution over budget.
        /// </summary>
        ReturnPlanned,

        /// <summary>A checkpoint was restored (gate S11: <c>Restored - 10 min before burn 1 (Moon)</c>). Code: <c>CheckpointKind</c>. Subject: body. Value: its index.</summary>
        CheckpointRestored,

        // Saves (living-vehicle UX §11; S6 T6b). Worded by the UI's save alert table.
        /// <summary>A save was loaded (<c>Loaded quicksave - T+ 3d 01:49, Orbit 108 x 112 km (Moon)</c>). Subject: the save's name in words.
        /// Subject2: its situation in words. Value: its MET (s). Code: 1 when the save was updated from an earlier format.</summary>
        FlightLoaded,
        /// <summary><c>F9</c> armed (caution, held for its 2 s window). Subject: the save's name in words. Values: its MET, the flight since (s).</summary>
        QuickloadArmed,
        /// <summary><c>F9</c> with no save of this flight to load.</summary>
        QuickloadNone,
        /// <summary>A save the player asked for was not written. Code: <c>SaveRefusal</c>.</summary>
        SaveRefused,

        // The living vehicle (UX living-vehicle §4, §5; S6 T6). Worded by the UI's systems alert table; values SI.
        /// <summary>The bus dies inside a lead (hold). Code: <c>PowerShortfall</c>. Values: time to the bus's death (s); edge-on the Sun's angle off
        /// the wings (rad), load above generation the load (W), capsule alone the time to the interface (s); value3 the generation (W).</summary>
        BatteryLow,
        /// <summary>The bus is dead (hold, warning). Value: the floor (state of charge, 0..1).</summary>
        BusDead,
        /// <summary>The bus restarted. Value: the restart level (0..1).</summary>
        BusRestored,
        /// <summary>An appendage torn off above its load limit. Code: 0 a wing, 1 the antenna. Subject: its name. Values: the acceleration (m/s²), the generation now (W).</summary>
        AppendageLost,
        /// <summary>A deploy refused. Code: family (0 wings, 1 antenna) × 10 + <c>DeployRefusal</c>. Values: the acceleration, the limit (m/s²).</summary>
        DeployRefused,
        /// <summary>A supply runs out inside a lead (hold). Code: 0 O₂, 1 water, 2 LiOH. Values: time to empty (s); the rate that follows (Pa/s; water: time to impairment, s).</summary>
        ConsumableLow,
        /// <summary>Food runs out (advisory, once). Value: time to empty (s).</summary>
        FoodLow,
        /// <summary>CO₂ removal stopped. Code: 0 the bus, 1 LiOH. Value: the CO₂ rise (Pa/s).</summary>
        RemovalStopped,
        /// <summary>Cabin CO₂ at a warning level (hold). Code: the level's index. Values: the level (Pa), time to incapacitation (s), value3 the incapacitation level (Pa).</summary>
        CabinCarbonDioxide,
        /// <summary>A supply exhausted. Code: 0 O₂ (values: cabin O₂ Pa, its fall Pa/s), 1 water (values: impairment after, loss after, s).</summary>
        SupplyExhausted,
        /// <summary>Cabin O₂ at the impaired level (hold, warning). Values: the level (Pa), time to incapacitation (s).</summary>
        CabinOxygenLow,
        /// <summary>Crew impaired by thirst (warning). Values: time to the loss, time without water so far (s).</summary>
        CrewImpaired,
        /// <summary>A reserve store opened. Code: 0 O₂, 1 water, 2 LiOH. Values: its kg, how long it lasts (s).</summary>
        ReserveOpened,
        /// <summary>
        /// An RCS host low (hold). Subject: the host (<c>S11 RETURN</c>). Code: 0 at the caution fraction, 1 the warning one, 2 empty, 3 the caution
        /// inside the entry (bank control). Values: the fraction crossed (Core's), kg left, value3 time to empty (s), value4 the hold rate (kg/s).
        /// </summary>
        RcsLow,
        /// <summary>The dead-band changed. Subject: the host. Values: the dead-band (rad), its rate (kg/s), value3 the previous dead-band (rad), value4 its rate.</summary>
        DeadBandChanged,
        /// <summary>The dead-band empties the host before the next planned event (hold). Subject: the host. Values: time to empty (s), time to the event (s); code 0 EI, 1 a node.</summary>
        DeadBandEmpties,
        /// <summary>Loss / acquisition of signal (advisory, the first per body). Code: 0 LOS behind a body, 1 LOS no station, 2 AOS. Subject: the body or station. Value: AOS in (s) / light time (s).</summary>
        SignalChange,
    }

    /// <summary>
    /// One alert as data: the physical cause (kind), its subject (body or stage, e.g. <c>Earth</c>, <c>S1</c>) and the
    /// values the text quotes, in SI. <see cref="Serial"/> changes whenever a different alert becomes current.
    /// </summary>
    public readonly struct HudAlert
    {
        public HudAlert(int serial, AlertKind kind, AlertLevel level, bool sticky, string subject, string subject2, double value, double value2, int code,
            double value3 = double.NaN, double value4 = double.NaN)
        {
            Value3 = value3;
            Value4 = value4;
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

        /// <summary>A third and fourth quoted value (a splashdown's position), NaN when unused.</summary>
        public double Value3 { get; }

        public double Value4 { get; }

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

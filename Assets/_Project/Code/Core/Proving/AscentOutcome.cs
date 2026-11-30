namespace Spatium.Core.Proving
{
    /// <summary>How a headless ascent ended (<see cref="AscentOutcome.Kind"/>).</summary>
    public enum AscentOutcomeKind
    {
        /// <summary>The program completed: the target orbit, engines stopped.</summary>
        ReachedOrbit = 0,

        /// <summary>The vehicle was still on the pad when the flight ended (it never lifted off, or the program refused).</summary>
        NeverLeftPad = 1,

        /// <summary>A connection failed under load (which joint, at what dynamic pressure: <see cref="AscentOutcome.Break"/>).</summary>
        BrokeUp = 2,

        /// <summary>The stages could not give the Δv the orbit needs (<see cref="AscentOutcome.Shortfall"/>), or it came down short of orbit.</summary>
        FellShort = 3,

        /// <summary>Powered guidance never converged on a solution after the hand-over or an ignition.</summary>
        GuidanceDidNotConverge = 4,

        /// <summary>The engines stopped with an orbit that is not the target's (an overshoot, or off the target beyond the tolerance).</summary>
        MissedOrbit = 5,

        /// <summary>The flight ran out of time (the runner's limit) with nothing decided.</summary>
        TimedOut = 6,
    }

    /// <summary>The connection that failed first (names as the structure reports them), when, how and at what dynamic pressure.</summary>
    public readonly struct AscentBreak
    {
        public AscentBreak(double time, string parent, string child, Structure.LoadComponent component, double dynamicPressure)
        {
            Time = time;
            Parent = parent;
            Child = child;
            Component = component;
            DynamicPressure = dynamicPressure;
        }

        /// <summary>From lift-off, s.</summary>
        public double Time { get; }

        public string Parent { get; }
        public string Child { get; }
        public Structure.LoadComponent Component { get; }

        /// <summary>The dynamic pressure the step it failed, Pa.</summary>
        public double DynamicPressure { get; }

        public override string ToString() => $"{Parent} → {Child} failed in {Component} at T+{Time:F0} s, q {DynamicPressure / 1000:F1} kPa";
    }

    /// <summary>
    /// Where a headless ascent ended (immutable, SI): the vehicle's state vector in <see cref="Body"/>'s inertial frame at
    /// <see cref="Time"/> (simulation time, s) — what <c>IAssetRecorder.FromState</c> takes to record the orbit it was left on.
    /// <see cref="Known"/> is false when there was no vehicle left to read (it broke up).
    /// </summary>
    public readonly struct AscentEndState
    {
        public AscentEndState(Bodies.BodyId body, Orbits.StateVector state, double time)
        {
            Body = body;
            State = state;
            Time = time;
            Known = true;
        }

        public bool Known { get; }
        public Bodies.BodyId Body { get; }
        public Orbits.StateVector State { get; }

        /// <summary>Simulation time of <see cref="State"/>, s.</summary>
        public double Time { get; }
    }

    /// <summary>
    /// What one headless ascent did (immutable, SI; no wall-clock figure: the same flight gives the same record on any thread), with the
    /// vehicle's <see cref="LaunchFacts"/> the reasons quote.
    /// </summary>
    public sealed class AscentOutcome
    {
        public AscentOutcome(AscentOutcomeKind kind, string reason, double apoapsisAltitude, double periapsisAltitude, double inclination,
            double residualDeltaV, double shortfall, double maxDynamicPressure, double maxDynamicPressureAltitude, double maxUtilisation,
            string worstJoint, AscentBreak? breakup, AscentLosses losses, long steps, double flightTime, LaunchFacts facts, int engineOutPart, AscentEndState end,
            AscentTimeline timeline = null)
        {
            Timeline = timeline ?? AscentTimeline.Empty;
            End = end;
            Kind = kind;
            Reason = reason;
            ApoapsisAltitude = apoapsisAltitude;
            PeriapsisAltitude = periapsisAltitude;
            Inclination = inclination;
            ResidualDeltaV = residualDeltaV;
            Shortfall = shortfall;
            MaxDynamicPressure = maxDynamicPressure;
            MaxDynamicPressureAltitude = maxDynamicPressureAltitude;
            MaxUtilisation = maxUtilisation;
            WorstJoint = worstJoint;
            Break = breakup;
            Losses = losses;
            Steps = steps;
            FlightTime = flightTime;
            Facts = facts;
            EngineOutPart = engineOutPart;
        }

        public AscentOutcomeKind Kind { get; }

        /// <summary>The plain reason ("reached 200 × 201 km …", "broke up: …", "fell short by 120 m/s …").</summary>
        public string Reason { get; }

        public bool ReachedOrbit => Kind == AscentOutcomeKind.ReachedOrbit;

        /// <summary>The orbit at the end, m over the reference radius (−radius … when it is suborbital).</summary>
        public double ApoapsisAltitude { get; }

        public double PeriapsisAltitude { get; }

        /// <summary>To the body's equator, rad.</summary>
        public double Inclination { get; }

        /// <summary>The Δv left on the stages the ascent may still fire (up to the payload marker), m/s.</summary>
        public double ResidualDeltaV { get; }

        /// <summary>How much Δv was missing when it fell short (the guidance's v_go less what was left), m/s; 0 otherwise.</summary>
        public double Shortfall { get; }

        public double MaxDynamicPressure { get; }
        public double MaxDynamicPressureAltitude { get; }

        /// <summary>The largest connection utilisation over the flight (1 = a limit reached).</summary>
        public double MaxUtilisation { get; }

        /// <summary>The connection that came closest ("parent → child").</summary>
        public string WorstJoint { get; }

        /// <summary>The first failure, when the vehicle broke up.</summary>
        public AscentBreak? Break { get; }

        public AscentLosses Losses { get; }

        /// <summary>Fixed steps flown.</summary>
        public long Steps { get; }

        /// <summary>From lift-off to the end, s.</summary>
        public double FlightTime { get; }

        /// <summary>The vehicle's stages on the pad (thrust-to-weight, the upper stage's masses).</summary>
        public LaunchFacts Facts { get; }

        /// <summary>The part whose engine was shut down (an engine-out flight); −1 for none.</summary>
        public int EngineOutPart { get; }

        /// <summary>The vehicle's body-relative state vector and the time when the flight ended (the true orbit it was left on, node and phase included).</summary>
        public AscentEndState End { get; }

        /// <summary>When the flight's events happened (lift-off, max-q, each separation, the end).</summary>
        public AscentTimeline Timeline { get; }

        public override string ToString() => $"{Kind}: {Reason}";
    }

    /// <summary>One separation of a flight: when (from lift-off, s) and the part that let go (a stage's joint, the fairing).</summary>
    public readonly struct AscentSeparation
    {
        public AscentSeparation(double time, int partInstanceId)
        {
            Time = time;
            PartInstanceId = partInstanceId;
        }

        public double Time { get; }
        public int PartInstanceId { get; }
    }

    /// <summary>
    /// When a headless ascent's events happened (immutable, s; S8 T6: the webcast's timeline of a flight flown again live): how long after
    /// the program engaged it left the pad, then from lift-off: the largest dynamic pressure, each separation in order, the propulsion
    /// lost (NaN when none was) and the end.
    /// </summary>
    public sealed class AscentTimeline
    {
        public static readonly AscentTimeline Empty = new AscentTimeline(double.NaN, double.NaN, System.Array.Empty<AscentSeparation>(), double.NaN, 0);

        public AscentTimeline(double liftOffDelay, double maxDynamicPressureTime, System.Collections.Generic.IReadOnlyList<AscentSeparation> separations,
            double propulsionLostTime, double endTime)
        {
            LiftOffDelay = liftOffDelay;
            MaxDynamicPressureTime = maxDynamicPressureTime;
            Separations = separations ?? System.Array.Empty<AscentSeparation>();
            PropulsionLostTime = propulsionLostTime;
            EndTime = endTime;
        }

        /// <summary>From the program's engagement to lift-off, s (NaN when it never left the pad).</summary>
        public double LiftOffDelay { get; }

        /// <summary>From lift-off, s (NaN when it never flew).</summary>
        public double MaxDynamicPressureTime { get; }

        public System.Collections.Generic.IReadOnlyList<AscentSeparation> Separations { get; }

        /// <summary>From lift-off, s; NaN when no propulsion loss was planned or it never came to it.</summary>
        public double PropulsionLostTime { get; }

        /// <summary>From lift-off to the flight's end, s.</summary>
        public double EndTime { get; }

        /// <summary>The time of the separation of part <paramref name="partInstanceId"/>, s from lift-off; NaN when it never separated.</summary>
        public double SeparationOf(int partInstanceId)
        {
            for (int i = 0; i < Separations.Count; i++)
            {
                if (Separations[i].PartInstanceId == partInstanceId)
                {
                    return Separations[i].Time;
                }
            }

            return double.NaN;
        }
    }
}

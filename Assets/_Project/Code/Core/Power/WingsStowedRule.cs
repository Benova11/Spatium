using Spatium.Core.Vehicles;

namespace Spatium.Core.Power
{
    /// <summary>Why the solar wings are stowed by plan (UX gate S6 blocker 2): none, or the powered phase that needs them stowed.</summary>
    public enum StowedPhase
    {
        None = 0,

        /// <summary>ASCENT engaged, or the mission's planned stowed span from lift-off.</summary>
        Ascent = 1,

        /// <summary>DESCENT engaged, in flight.</summary>
        Descent = 2,

        /// <summary>A plan node igniting within the look-ahead (or burning) whose burn peaks above the wings' limit.</summary>
        Burn = 3,
    }

    /// <summary>
    /// Stowed wings expected by plan: the phase, its peak acceleration and the wings' limit (m/s²), and when the phase ends (s). On the surface
    /// with nothing expected (<see cref="Landed"/>), the wings may come out and must be stowed again before lift-off (UX gate S6 re-run C1).
    /// </summary>
    public readonly struct StowedExpectation
    {
        public StowedExpectation(StowedPhase phase, double peakAcceleration, double loadLimit, double phaseEnd, bool landed = false)
        {
            Phase = phase;
            PeakAcceleration = peakAcceleration;
            LoadLimit = loadLimit;
            PhaseEnd = phaseEnd;
            Landed = landed;
        }

        public static StowedExpectation None => default;

        public StowedPhase Phase { get; }
        public double PeakAcceleration { get; }
        public double LoadLimit { get; }
        public double PhaseEnd { get; }
        public bool Expected => Phase != StowedPhase.None;

        /// <summary>Landed with no lift-off within the look-ahead: stowed is not expected; deploy them and stow before lift-off.</summary>
        public bool Landed { get; }
    }

    /// <summary>
    /// What <see cref="WingsStowedRule.Expect"/> decides from (values, SI; NaN where none): the flight program engaged and whether it is live
    /// (armed, active or holding), whether the vehicle is landed, the powered phase's peak acceleration (m/s²) and remaining burn (s) — every
    /// stage to burnout —, the mission's planned stowed span's end (s), the next plan node's ignition (s), peak (m/s²) and burn (s), now (s),
    /// the look-ahead (s) and the wings' load limit (m/s²; not positive: no wings).
    /// </summary>
    public readonly struct StowedInputs
    {
        public StowedInputs(Flight.FlightProgramId program, bool programLive, bool landed, double phasePeak, double phaseBurn, double stowedUntil,
            double nodeIgnition, double nodePeak, double nodeBurn, double now, double lookAhead, double loadLimit)
        {
            Program = program;
            ProgramLive = programLive;
            Landed = landed;
            PhasePeak = phasePeak;
            PhaseBurn = phaseBurn;
            StowedUntil = stowedUntil;
            NodeIgnition = nodeIgnition;
            NodePeak = nodePeak;
            NodeBurn = nodeBurn;
            Now = now;
            LookAhead = lookAhead;
            LoadLimit = loadLimit;
        }

        public Flight.FlightProgramId Program { get; }
        public bool ProgramLive { get; }
        public bool Landed { get; }
        public double PhasePeak { get; }
        public double PhaseBurn { get; }
        public double StowedUntil { get; }
        public double NodeIgnition { get; }
        public double NodePeak { get; }
        public double NodeBurn { get; }
        public double Now { get; }
        public double LookAhead { get; }
        public double LoadLimit { get; }
    }

    /// <summary>
    /// The one home of "stowed is expected" (UX gate S6 blocker 2; living-vehicle §5.1): a powered phase whose acceleration peaks above the wings' load
    /// limit needs them stowed — ASCENT or DESCENT engaged, the planned stowed span from lift-off, or a plan node igniting within the look-ahead (or
    /// burning). While it is expected the battery's drain is no caution unless the bus would drop before the phase ends plus a grace; after it (the
    /// cut-off with the wings still stowed) the ordinary rule speaks at once. SI. Pure and allocation-free.
    /// </summary>
    public static class WingsStowedRule
    {
        /// <summary>
        /// The peak acceleration of a burn of <paramref name="deltaV"/> (m/s; +∞: every stage to burnout) on <paramref name="stages"/>[0..count)
        /// in firing order at full thrust — thrust over the lowest mass each stage reaches — and its burn time (s). Stages that cannot fire are skipped.
        /// </summary>
        public static double PeakAcceleration(StageSummary[] stages, int count, double deltaV, out double burnTime)
        {
            double peak = 0, left = deltaV;
            burnTime = 0;
            for (int i = 0; i < count && left > 0; i++)
            {
                StageSummary s = stages[i];
                if (!(s.Thrust > 0) || !(s.DeltaV > 0) || !(s.MassAtBurnout > 0))
                {
                    continue;
                }

                if (left >= s.DeltaV || !(s.ExhaustVelocity > 0) || !(s.MassFlow > 0))
                {
                    peak = System.Math.Max(peak, s.Thrust / s.MassAtBurnout);
                    burnTime += s.BurnTime;
                    left -= s.DeltaV;
                    continue;
                }

                double end = s.MassAtIgnition * System.Math.Exp(-left / s.ExhaustVelocity);
                peak = System.Math.Max(peak, s.Thrust / end);
                burnTime += (s.MassAtIgnition - end) / s.MassFlow;
                left = 0;
            }

            return peak;
        }

        /// <summary>
        /// Whether stowed is expected now. A live ASCENT (Earth or lunar: <see cref="Flight.FlightProgramId.SurfaceAscent"/> stows them as the
        /// Earth ascent does) or DESCENT in flight, peaking above the limit; a plan node igniting within the look-ahead (or burning) that does;
        /// the planned span from lift-off. Landed, only a lift-off within the look-ahead keeps them stowed — an engaged ASCENT (it lifts off on
        /// engagement) or such a node: a program merely selected, or a DESCENT finished, is not one (UX gate S6 re-run C1) — and the
        /// expectation says <see cref="StowedExpectation.Landed"/>.
        /// </summary>
        public static StowedExpectation Expect(in StowedInputs f)
        {
            if (!(f.LoadLimit > 0))
            {
                return StowedExpectation.None;
            }

            StowedPhase engaged = Engaged(in f);
            if (engaged != StowedPhase.None && f.PhasePeak > f.LoadLimit)
            {
                return new StowedExpectation(engaged, f.PhasePeak, f.LoadLimit, f.Now + System.Math.Max(0.0, f.PhaseBurn));
            }

            if (f.NodeIgnition - f.Now <= f.LookAhead && f.NodeIgnition + f.NodeBurn >= f.Now && f.NodePeak > f.LoadLimit)
            {
                return new StowedExpectation(StowedPhase.Burn, f.NodePeak, f.LoadLimit, f.NodeIgnition + f.NodeBurn);
            }

            if (!f.Landed && f.Now < f.StowedUntil && f.PhasePeak > f.LoadLimit)
            {
                return new StowedExpectation(StowedPhase.Ascent, f.PhasePeak, f.LoadLimit, f.StowedUntil);
            }

            return f.Landed ? new StowedExpectation(StowedPhase.None, 0.0, f.LoadLimit, double.NaN, true) : StowedExpectation.None;
        }

        /// <summary>The powered phase a live program flies: ASCENT (either), or DESCENT while not landed; none otherwise.</summary>
        static StowedPhase Engaged(in StowedInputs f)
        {
            if (!f.ProgramLive)
            {
                return StowedPhase.None;
            }

            if (f.Program == Flight.FlightProgramId.Ascent || f.Program == Flight.FlightProgramId.SurfaceAscent)
            {
                return StowedPhase.Ascent;
            }

            return f.Program == Flight.FlightProgramId.Descent && !f.Landed ? StowedPhase.Descent : StowedPhase.None;
        }

        /// <summary>While stowed is expected, the power caution stands only when the bus drops (<paramref name="emptyAt"/>, s) before the phase ends plus <paramref name="grace"/>.</summary>
        public static bool CautionWhileExpected(in StowedExpectation expectation, double emptyAt, double grace) =>
            emptyAt <= expectation.PhaseEnd + grace;
    }
}

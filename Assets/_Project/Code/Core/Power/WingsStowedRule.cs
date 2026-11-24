using Spatium.Core.Vehicles;

namespace Spatium.Core.Power
{
    /// <summary>Why the solar wings are stowed by plan (UX gate S6 blocker 2): none, or the powered phase that needs them stowed.</summary>
    public enum StowedPhase
    {
        None = 0,

        /// <summary>ASCENT engaged (or selected), or the mission's planned stowed span from lift-off.</summary>
        Ascent = 1,

        /// <summary>DESCENT engaged (or selected).</summary>
        Descent = 2,

        /// <summary>A plan node igniting within the look-ahead (or burning) whose burn peaks above the wings' limit.</summary>
        Burn = 3,
    }

    /// <summary>Stowed wings expected by plan: the phase, its peak acceleration and the wings' limit (m/s²), and when the phase ends (s).</summary>
    public readonly struct StowedExpectation
    {
        public StowedExpectation(StowedPhase phase, double peakAcceleration, double loadLimit, double phaseEnd)
        {
            Phase = phase;
            PeakAcceleration = peakAcceleration;
            LoadLimit = loadLimit;
            PhaseEnd = phaseEnd;
        }

        public static StowedExpectation None => default;

        public StowedPhase Phase { get; }
        public double PeakAcceleration { get; }
        public double LoadLimit { get; }
        public double PhaseEnd { get; }
        public bool Expected => Phase != StowedPhase.None;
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
        /// Whether stowed is expected now. <paramref name="engaged"/>: Ascent / Descent when that program is engaged or selected, else None;
        /// <paramref name="phasePeak"/> and <paramref name="phaseBurn"/> its peak (m/s²) and remaining burn (s); <paramref name="stowedUntil"/> the
        /// mission's planned stowed span's end (s; NaN none); <paramref name="nodeIgnition"/>, <paramref name="nodePeak"/>, <paramref name="nodeBurn"/>
        /// the next plan node's (NaN ignition: none); <paramref name="loadLimit"/> the wings' (m/s²; not positive: no wings).
        /// </summary>
        public static StowedExpectation Expect(StowedPhase engaged, double phasePeak, double phaseBurn, double stowedUntil, double nodeIgnition,
            double nodePeak, double nodeBurn, double now, double lookAhead, double loadLimit)
        {
            if (!(loadLimit > 0))
            {
                return StowedExpectation.None;
            }

            if ((engaged == StowedPhase.Ascent || engaged == StowedPhase.Descent) && phasePeak > loadLimit)
            {
                return new StowedExpectation(engaged, phasePeak, loadLimit, now + System.Math.Max(0.0, phaseBurn));
            }

            if (nodeIgnition - now <= lookAhead && nodeIgnition + nodeBurn >= now && nodePeak > loadLimit)
            {
                return new StowedExpectation(StowedPhase.Burn, nodePeak, loadLimit, nodeIgnition + nodeBurn);
            }

            if (now < stowedUntil && phasePeak > loadLimit)
            {
                return new StowedExpectation(StowedPhase.Ascent, phasePeak, loadLimit, stowedUntil);
            }

            return StowedExpectation.None;
        }

        /// <summary>While stowed is expected, the power caution stands only when the bus drops (<paramref name="emptyAt"/>, s) before the phase ends plus <paramref name="grace"/>.</summary>
        public static bool CautionWhileExpected(in StowedExpectation expectation, double emptyAt, double grace) =>
            emptyAt <= expectation.PhaseEnd + grace;
    }
}

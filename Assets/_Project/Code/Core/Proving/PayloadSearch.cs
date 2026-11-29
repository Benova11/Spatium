using System;
using System.Collections.Generic;

namespace Spatium.Core.Proving
{
    /// <summary>One flight of a payload search: whether it reached the orbit, the Δv left, and its last ascent stage's masses and exhaust velocity.</summary>
    public readonly struct PayloadTrial
    {
        public PayloadTrial(double payload, bool reached, double residualDeltaV, double upperIgnitionMass, double upperBurnoutMass, double exhaustVelocity)
        {
            Payload = payload;
            Reached = reached;
            ResidualDeltaV = residualDeltaV;
            UpperIgnitionMass = upperIgnitionMass;
            UpperBurnoutMass = upperBurnoutMass;
            ExhaustVelocity = exhaustVelocity;
        }

        public double Payload { get; }
        public bool Reached { get; }

        /// <summary>m/s (meaningful when <see cref="Reached"/>).</summary>
        public double ResidualDeltaV { get; }

        /// <summary>The last ascent stage at lift-off (this payload aboard), kg …</summary>
        public double UpperIgnitionMass { get; }

        public double UpperBurnoutMass { get; }

        /// <summary>… and its exhaust velocity, m/s.</summary>
        public double ExhaustVelocity { get; }
    }

    /// <summary>Flies the design at a payload (a payload search's probe).</summary>
    public interface IPayloadTrials
    {
        PayloadTrial Fly(double payload);
    }

    /// <summary>A payload search's answer: the largest payload a flight took to the orbit, its flight, and every trial in order.</summary>
    public sealed class PayloadSearchResult
    {
        public PayloadSearchResult(PayloadTrial best, IReadOnlyList<PayloadTrial> trials)
        {
            Best = best;
            Trials = trials;
        }

        /// <summary>The heaviest trial that reached the orbit (<see cref="PayloadTrial.Reached"/> false: none did).</summary>
        public PayloadTrial Best { get; }

        public IReadOnlyList<PayloadTrial> Trials { get; }
    }

    /// <summary>
    /// The payload a design really carries, by flying (S7 T1; pure, deterministic): f(P) = the Δv left at orbit with payload P, root wanted.
    /// <list type="number">
    /// <item>Fly the start payload. A flight that reaches the orbit with Δv f left steps by the rocket equation on its last ascent stage
    /// (v_e, masses m_i and m_b at ignition and burnout with the payload aboard): the extra ΔP that spends f there solves
    /// v_e ln((m_i + ΔP)/(m_b + ΔP)) = v_e ln(m_i/m_b) − f, i.e. with k = (m_i/m_b)·e^(−f/v_e), ΔP = (m_i − k m_b)/(k − 1). It ignores what
    /// the heavier payload costs the stages below (so it overshoots a little); the steps after it are secants.</item>
    /// <item>Then secant steps on the two latest flights that reached the orbit, and bisection between the heaviest that reached it and the
    /// lightest that did not (a failed flight has no Δv left to interpolate on) whenever a secant would leave that bracket.</item>
    /// <item>Done when the heaviest success's Δv left is worth under half the tolerance in payload (by the rocket-equation step), or the
    /// bracket is narrower than the tolerance (a fraction of the payload), or after the most flights allowed.</item>
    /// </list>
    /// A start payload that does not reach the orbit is halved until one does (or the flights run out).
    /// </summary>
    public static class PayloadSearch
    {
        public static PayloadSearchResult Run(IPayloadTrials trials, double start, double tolerance, int maxFlights)
        {
            if (!(start > 0)) throw new ArgumentOutOfRangeException(nameof(start));
            if (!(tolerance > 0)) throw new ArgumentOutOfRangeException(nameof(tolerance));
            var flown = new List<PayloadTrial>();
            PayloadTrial good = default, bad = default, previous = default;
            bool hasGood = false, hasBad = false, hasPrevious = false;
            double next = start;
            while (flown.Count < maxFlights)
            {
                PayloadTrial trial = trials.Fly(next);
                flown.Add(trial);
                if (trial.Reached)
                {
                    if (!hasGood || trial.Payload > good.Payload)
                    {
                        good = trial;
                        hasGood = true;
                    }
                }
                else if (!hasBad || trial.Payload < bad.Payload)
                {
                    bad = trial;
                    hasBad = true;
                }

                if (!hasGood)
                {
                    next = 0.5 * trial.Payload;
                    continue;
                }

                double step = RocketEquationStep(good);
                step = double.IsNaN(step) ? 0 : step;
                if (step <= 0.5 * tolerance * good.Payload || (hasBad && bad.Payload - good.Payload <= tolerance * good.Payload))
                {
                    break;
                }

                if (trial.Reached && hasPrevious && System.Math.Abs(trial.ResidualDeltaV - previous.ResidualDeltaV) > 1e-9)
                {
                    next = trial.Payload - trial.ResidualDeltaV * (trial.Payload - previous.Payload) / (trial.ResidualDeltaV - previous.ResidualDeltaV);
                }
                else
                {
                    next = double.IsPositiveInfinity(step) ? 2 * good.Payload : good.Payload + step;
                }

                if (hasBad && (next <= good.Payload || next >= bad.Payload))
                {
                    next = 0.5 * (good.Payload + bad.Payload);
                }
                else if (next <= good.Payload)
                {
                    next = double.IsPositiveInfinity(step) ? 2 * good.Payload : good.Payload + step;
                }

                if (trial.Reached)
                {
                    previous = trial;
                    hasPrevious = true;
                }
            }

            return new PayloadSearchResult(hasGood ? good : default, flown);
        }

        /// <summary>
        /// The payload change that changes the last ascent stage's Δv by −<paramref name="deltaV"/> (the rocket equation, the stage's masses at
        /// lift-off in <paramref name="facts"/>): positive Δv left → a heavier payload; negative (a shortfall) → a lighter one, kg. NaN without a stage.
        /// </summary>
        public static double PayloadFor(LaunchFacts facts, double deltaV) =>
            Change(facts.UpperStageExhaustVelocity, facts.UpperStageIgnitionMass, facts.UpperStageBurnoutMass, deltaV);

        /// <summary>The extra payload that would spend <paramref name="trial"/>'s Δv left on its last ascent stage (the rocket equation), kg; 0 with none left.</summary>
        public static double RocketEquationStep(in PayloadTrial trial) =>
            trial.ResidualDeltaV > 0 ? Change(trial.ExhaustVelocity, trial.UpperIgnitionMass, trial.UpperBurnoutMass, trial.ResidualDeltaV) : 0;

        /// <summary>ΔP with v_e ln((m_i + ΔP)/(m_b + ΔP)) = v_e ln(m_i/m_b) − Δv: k = (m_i/m_b)·e^(−Δv/v_e), ΔP = (m_i − k m_b)/(k − 1); NaN without a stage.</summary>
        static double Change(double ve, double mi, double mb, double deltaV)
        {
            if (!(ve > 0) || !(mi > mb) || !(mb > 0))
            {
                return double.NaN;
            }

            double k = mi / mb * System.Math.Exp(-deltaV / ve);
            return k > 1 ? (mi - k * mb) / (k - 1) : double.PositiveInfinity;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Random;

namespace Spatium.Company.Flight
{
    /// <summary>
    /// How much one flight differs from its nominal (immutable, m/s of speed to spare): three independent parts, each a triangular
    /// variation of the given half-width — what is known once it has left the pad (the booster's thrust), once it has staged (the
    /// booster's efficiency and mass), and only at orbit (the upper stage). A scenario's tunable; the composition root supplies it.
    /// </summary>
    public sealed class FlightVariationSettings
    {
        public FlightVariationSettings(double liftoffHalfWidthMs, double boosterHalfWidthMs, double upperHalfWidthMs, double reserveSharePerMs, int shortfallSamples,
            uint shortfallSampleSeed)
        {
            if (shortfallSamples < 1) throw new ArgumentOutOfRangeException(nameof(shortfallSamples));
            LiftoffHalfWidthMs = liftoffHalfWidthMs;
            BoosterHalfWidthMs = boosterHalfWidthMs;
            UpperHalfWidthMs = upperHalfWidthMs;
            ReserveSharePerMs = reserveSharePerMs;
            ShortfallSamples = shortfallSamples;
            ShortfallSampleSeed = shortfallSampleSeed;
        }

        public double LiftoffHalfWidthMs { get; }
        public double BoosterHalfWidthMs { get; }
        public double UpperHalfWidthMs { get; }

        /// <summary>The reserve share one m/s of speed to spare is worth when the nominal does not say (a nominal with nothing to spare).</summary>
        public double ReserveSharePerMs { get; }

        /// <summary>The fixed sample a shortfall chance is counted on, and its stream's seed (the same answer every call).</summary>
        public int ShortfallSamples { get; }

        public uint ShortfallSampleSeed { get; }
    }

    /// <summary>One flight's variation, as it becomes known: after lift-off, after staging, at orbit (cumulative, m/s of speed to spare).</summary>
    public readonly struct FlightVariationDraw
    {
        public FlightVariationDraw(double afterLiftoffMs, double afterStagingMs, double atOrbitMs)
        {
            AfterLiftoffMs = afterLiftoffMs;
            AfterStagingMs = afterStagingMs;
            AtOrbitMs = atOrbitMs;
        }

        public double AfterLiftoffMs { get; }
        public double AfterStagingMs { get; }
        public double AtOrbitMs { get; }
    }

    /// <summary>The uncertainty of a flight around its nominal: the one home of the draw a resolver makes and of the shortfall chance read-outs quote.</summary>
    public interface IFlightVariation
    {
        /// <summary>Draws one flight's variation (six numbers from <paramref name="random"/>, in a fixed order).</summary>
        FlightVariationDraw Draw(IRandomSequence random);

        /// <summary>The chance the variation leaves a flight with <paramref name="speedToSpareMs"/> nominally to spare short of orbit (0–1), on a fixed sample.</summary>
        double ShortfallChance(double speedToSpareMs);
    }

    public sealed class FlightVariation : IFlightVariation
    {
        readonly FlightVariationSettings _settings;
        readonly IKeyedRandom _random;

        public FlightVariation(FlightVariationSettings settings, IKeyedRandom random)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public FlightVariationDraw Draw(IRandomSequence r)
        {
            var liftoff = Triangular(r) * _settings.LiftoffHalfWidthMs;
            var staging = liftoff + Triangular(r) * _settings.BoosterHalfWidthMs;
            return new FlightVariationDraw(liftoff, staging, staging + Triangular(r) * _settings.UpperHalfWidthMs);
        }

        public double ShortfallChance(double speedToSpareMs)
        {
            var r = _random.Sequence(_settings.ShortfallSampleSeed);
            var fails = 0;
            for (var i = 0; i < _settings.ShortfallSamples; i++)
                if (speedToSpareMs + Draw(r).AtOrbitMs < 0)
                    fails++;
            return (double)fails / _settings.ShortfallSamples;
        }

        /// <summary>−1…1, peaked at 0 (the sum of two uniforms, as the paper game's).</summary>
        static double Triangular(IRandomSequence r)
        {
            var a = r.Next();
            var b = r.Next();
            return a + b - 1;
        }
    }

    /// <summary>
    /// The draws every resolver makes on a flight's risks, in one place (the paper game's order): each first-time item in beat order on
    /// its own chance, then one draw on the routine parts' combined chance, the part picked by weight and a cause drawn for it.
    /// </summary>
    public static class FlightRiskDraws
    {
        public static FlightFailure Draw(IRandomSequence r, FlightRiskProfile risks)
        {
            var failure = FlightFailure.None;
            foreach (var item in InBeatOrder(risks.FirstTime))
            {
                var x = r.Next();
                if (failure.Kind == FlightFailureKind.None && x < item.Chance)
                    failure = new FlightFailure(FlightFailureKind.FirstTimeItem, item.Beat, item.Part, FirstCause(item), item.EngineId, item.Key);
            }

            var routine = risks.Routine;
            var total = CombinedChance(routine);
            var x2 = r.Next();
            var x3 = r.Next();
            if (failure.Kind == FlightFailureKind.None && x2 < total && routine.Count > 0)
            {
                var pick = routine[routine.Count - 1];
                double acc = 0;
                for (var k = 0; k < routine.Count; k++)
                {
                    acc += routine[k].Chance;
                    if (x3 * total < acc)
                    {
                        pick = routine[k];
                        break;
                    }
                }
                var cause = pick.Causes.Count > 1 ? pick.Causes[(int)Math.Floor(r.Next() * pick.Causes.Count)] : FirstCause(pick);
                failure = new FlightFailure(FlightFailureKind.Routine, pick.Beat, pick.Part, cause, pick.EngineId, pick.Key);
            }
            return failure;
        }

        /// <summary>The failure of a flight that broke nothing and still ended <paramref name="shortByMs"/> short.</summary>
        public static FlightFailure Shortfall(double shortByMs) => new FlightFailure(FlightFailureKind.Shortfall, FlightBeat.Orbit, "upper stage",
            "it ran out of propellant " + Math.Floor(shortByMs + 0.5).ToString(CultureInfo.InvariantCulture) + " m/s short of the orbit", string.Empty, "shortfall");

        static string FirstCause(FlightRisk risk) => risk.Causes.Count > 0 ? risk.Causes[0] : string.Empty;

        static double CombinedChance(IReadOnlyList<FlightRisk> risks)
        {
            double q = 1;
            for (var i = 0; i < risks.Count; i++)
                q *= 1 - risks[i].Chance;
            return 1 - q;
        }

        /// <summary>A stable sort by beat (the paper's <c>Array.sort</c> is stable).</summary>
        static List<FlightRisk> InBeatOrder(IReadOnlyList<FlightRisk> risks)
        {
            var order = new List<KeyValuePair<int, FlightRisk>>();
            for (var i = 0; i < risks.Count; i++)
                order.Add(new KeyValuePair<int, FlightRisk>(i, risks[i]));
            order.Sort((a, b) =>
            {
                var c = a.Value.Beat.CompareTo(b.Value.Beat);
                return c != 0 ? c : a.Key.CompareTo(b.Key);
            });
            var list = new List<FlightRisk>(order.Count);
            foreach (var kv in order)
                list.Add(kv.Value);
            return list;
        }
    }

    /// <summary>
    /// The resolver for flights on proven numbers: the flight's nominal (<see cref="FlightRequest.Nominal"/> — the proof record's curve
    /// at this payload, as the plan read it) plus its own variation drawn from its seed (<see cref="IFlightVariation"/>), then its risks.
    /// Pure and deterministic: the same request gives the same resolution. It flies nothing; the watched first flight shows the proven
    /// program, and this says how that flight's day went.
    /// </summary>
    public sealed class ProvenFlightResolver : IFlightResolver
    {
        readonly IFlightVariation _variation;
        readonly FlightVariationSettings _settings;
        readonly IKeyedRandom _random;

        public ProvenFlightResolver(IFlightVariation variation, FlightVariationSettings settings, IKeyedRandom random)
        {
            _variation = variation ?? throw new ArgumentNullException(nameof(variation));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public FlightResolution Resolve(FlightRequest request)
        {
            var r = _random.Sequence(request.Seed);
            var nominal = request.Nominal;
            var draw = _variation.Draw(r);
            // What a m/s is worth in reserve: the nominal's own ratio (both come from the same curve); the tunable when it has nothing to spare.
            var sharePerMs = nominal.SpeedToSpareMs > 0 && nominal.ReserveFraction > 0 ? nominal.ReserveFraction / nominal.SpeedToSpareMs : _settings.ReserveSharePerMs;
            var actual = nominal.SpeedToSpareMs + draw.AtOrbitMs;
            var failure = FlightRiskDraws.Draw(r, request.Risks);
            if (failure.Kind == FlightFailureKind.None && actual < 0)
                failure = FlightRiskDraws.Shortfall(-actual);
            return new FlightResolution(failure, nominal, actual, nominal.ReserveFraction + draw.AtOrbitMs * sharePerMs,
                nominal.ReserveFraction + draw.AfterLiftoffMs * sharePerMs, nominal.ReserveFraction + draw.AfterStagingMs * sharePerMs);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Company.Random;

namespace Spatium.Company.Flight.StandIn
{
    /// <summary>
    /// The stand-in <see cref="IFlightResolver"/>, ported from the paper game's <c>fly</c>: draw the flight's variation, fly it on the
    /// rocket equation, draw each first-time item in beat order, then one routine draw on the combined chance (picking the part by
    /// weight and a cause), and finally a shortfall if the variation left it short. The draw order is the paper's, so a paper seed
    /// gives the paper's outcome.
    /// </summary>
    public sealed class PaperFlightResolver : IFlightResolver
    {
        const double KgPerT = 1000.0;

        readonly IPaperRocketModel _model;
        readonly IFlightEstimator _estimator;
        readonly IKeyedRandom _random;

        public PaperFlightResolver(IPaperRocketModel model, IFlightEstimator estimator, IKeyedRandom random)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _estimator = estimator ?? throw new ArgumentNullException(nameof(estimator));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public FlightResolution Resolve(FlightRequest request)
        {
            var r = _random.Sequence(request.Seed);
            var sheet = request.Sheet;
            var payloadT = request.PayloadKg / KgPerT;
            var disp = _model.DrawDispersion(r);
            var actual = _model.Perform(sheet, payloadT, request.DestinationId, disp);
            var nominal = _estimator.Estimate(sheet, request.DestinationId, request.PayloadKg);
            var afterLiftoff = _model.Perform(sheet, payloadT, request.DestinationId, new PaperDispersion(disp.Thrust1, 1, 1, 1, 1, 1));
            var afterStaging = _model.Perform(sheet, payloadT, request.DestinationId, new PaperDispersion(disp.Thrust1, disp.Isp1, disp.Mass1, 1, 1, 1));

            var failure = FlightFailure.None;
            foreach (var item in InBeatOrder(request.Risks.FirstTime))
            {
                var x = r.Next();
                if (failure.Kind == FlightFailureKind.None && x < item.Chance)
                    failure = new FlightFailure(FlightFailureKind.FirstTimeItem, item.Beat, item.Part, FirstCause(item), item.EngineId, item.Key);
            }

            var routine = request.Risks.Routine;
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

            if (failure.Kind == FlightFailureKind.None && actual.MarginMs < 0)
            {
                var shortBy = Math.Floor(-actual.MarginMs + 0.5).ToString(CultureInfo.InvariantCulture);
                failure = new FlightFailure(FlightFailureKind.Shortfall, FlightBeat.Orbit, "upper stage",
                    "it ran out of propellant " + shortBy + " m/s short of the orbit", string.Empty, "shortfall");
            }

            return new FlightResolution(failure, nominal, actual.MarginMs, actual.ReserveFraction, afterLiftoff.ReserveFraction, afterStaging.ReserveFraction);
        }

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
            var list = new List<FlightRisk>(risks);
            var order = new List<KeyValuePair<int, FlightRisk>>();
            for (var i = 0; i < list.Count; i++)
                order.Add(new KeyValuePair<int, FlightRisk>(i, list[i]));
            order.Sort((a, b) =>
            {
                var c = a.Value.Beat.CompareTo(b.Value.Beat);
                return c != 0 ? c : a.Key.CompareTo(b.Key);
            });
            list.Clear();
            foreach (var kv in order)
                list.Add(kv.Value);
            return list;
        }
    }
}

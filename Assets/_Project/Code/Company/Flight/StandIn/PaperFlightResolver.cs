using System;
using Spatium.Company.Random;

namespace Spatium.Company.Flight.StandIn
{
    /// <summary>
    /// The stand-in <see cref="IFlightResolver"/>, ported from the paper game's <c>fly</c>: draw the flight's variation, fly it on the
    /// rocket equation, draw its risks (<see cref="FlightRiskDraws"/>: each first-time item in beat order, then one routine draw on the
    /// combined chance), and finally a shortfall if the variation left it short. The draw order is the paper's, so a paper seed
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

            var failure = FlightRiskDraws.Draw(r, request.Risks);
            if (failure.Kind == FlightFailureKind.None && actual.MarginMs < 0)
                failure = FlightRiskDraws.Shortfall(-actual.MarginMs);

            return new FlightResolution(failure, nominal, actual.MarginMs, actual.ReserveFraction, afterLiftoff.ReserveFraction, afterStaging.ReserveFraction);
        }
    }
}

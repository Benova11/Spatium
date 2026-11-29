using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Spatium.Company.Flight;

namespace Spatium.Gameplay.Company.Proving
{
    /// <summary>
    /// An estimator whose answers are remembered (a decorator; the composition root wraps <see cref="SheetFlightEstimator"/> in it): the
    /// company's read models ask the same questions on every refresh, and a payload search on the hall estimate costs tens of
    /// milliseconds. The estimator is pure, so a remembered answer is the answer; the memory is emptied when it is full or the inner
    /// estimator's data identity changes. Safe from any thread.
    /// </summary>
    public sealed class RememberedFlightEstimator : IFlightEstimator
    {
        /// <summary>Answers kept at most.</summary>
        const int Remembered = 16384;

        readonly IFlightEstimator _inner;
        readonly Dictionary<string, double> _payloads = new Dictionary<string, double>();
        readonly Dictionary<string, FlightEstimate> _estimates = new Dictionary<string, FlightEstimate>();
        string _modelId = string.Empty;

        public RememberedFlightEstimator(IFlightEstimator inner)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        public string ModelId => _inner.ModelId;

        public bool Proves(string destinationId) => _inner.Proves(destinationId);

        public string BuildProblem(FlightSheet sheet) => _inner.BuildProblem(sheet);

        public FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg)
        {
            string key = Key(sheet, destinationId, payloadKg);
            lock (_estimates)
            {
                Forget();
                if (_estimates.TryGetValue(key, out FlightEstimate known))
                {
                    return known;
                }
            }

            FlightEstimate estimate = _inner.Estimate(sheet, destinationId, payloadKg);
            lock (_estimates)
            {
                _estimates[key] = estimate;
            }

            return estimate;
        }

        public double MaxPayloadKg(FlightSheet sheet, string destinationId) => Payload("max", sheet, destinationId, 0, () => _inner.MaxPayloadKg(sheet, destinationId));

        public double PayloadWithMarginKg(FlightSheet sheet, string destinationId, double speedToSpareMs) =>
            Payload("margin", sheet, destinationId, speedToSpareMs, () => _inner.PayloadWithMarginKg(sheet, destinationId, speedToSpareMs));

        /// <summary>Not remembered: it is the remembered estimate and a fixed sample.</summary>
        public double ShortfallChance(FlightSheet sheet, string destinationId, double payloadKg, double neededSpeedToSpareMs) =>
            _inner.ShortfallChance(sheet, destinationId, payloadKg, neededSpeedToSpareMs);

        double Payload(string question, FlightSheet sheet, string destinationId, double margin, Func<double> ask)
        {
            string key = question + Key(sheet, destinationId, margin);
            lock (_estimates)
            {
                Forget();
                if (_payloads.TryGetValue(key, out double known))
                {
                    return known;
                }
            }

            double payload = ask();
            lock (_estimates)
            {
                _payloads[key] = payload;
            }

            return payload;
        }

        /// <summary>Under the lock: empties the memory when it is full or was made on other data.</summary>
        void Forget()
        {
            string modelId = _inner.ModelId;
            if (_payloads.Count + _estimates.Count < Remembered && modelId == _modelId)
            {
                return;
            }

            _payloads.Clear();
            _estimates.Clear();
            _modelId = modelId;
        }

        static string Key(FlightSheet sheet, string destinationId, double value)
        {
            var text = new StringBuilder(64).Append('|').Append(destinationId).Append('|').Append(sheet.FairingId);
            foreach (StageSheet s in sheet.Stages)
            {
                text.Append('|').Append(s.EngineId).Append('*').Append(s.EngineCount.ToString(CultureInfo.InvariantCulture)).Append(':')
                    .Append(s.TankSteps.ToString(CultureInfo.InvariantCulture));
            }

            return text.Append('|').Append(BitConverter.DoubleToInt64Bits(value).ToString(CultureInfo.InvariantCulture)).ToString();
        }
    }
}

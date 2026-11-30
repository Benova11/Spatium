using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Flight;
using Spatium.Company.Random;

namespace Spatium.Tests.EditMode.Company.Support.RealNumbers
{
    /// <summary>One sheet of the recorded table (<see cref="RecordedSheets"/>): its masses and thrusts as built and the speed it has left in orbit by payload.</summary>
    public sealed class RecordedSheet
    {
        public RecordedSheet(string boosterEngine, int boosterEngines, int boosterTankSteps, string upperEngine, int upperTankSteps, double stackMassKg,
            double seaLevelThrustN, double boosterPropellantKg, double upperInertKg, double upperPropellantKg, double upperVacuumThrustN, double upperIspS,
            double fairingKg, IReadOnlyList<int> lowOrbitReserveMs, IReadOnlyList<int> polarReserveMs)
        {
            BoosterEngine = boosterEngine;
            BoosterEngines = boosterEngines;
            BoosterTankSteps = boosterTankSteps;
            UpperEngine = upperEngine;
            UpperTankSteps = upperTankSteps;
            StackMassKg = stackMassKg;
            SeaLevelThrustN = seaLevelThrustN;
            BoosterPropellantKg = boosterPropellantKg;
            UpperInertKg = upperInertKg;
            UpperPropellantKg = upperPropellantKg;
            UpperVacuumThrustN = upperVacuumThrustN;
            UpperIspS = upperIspS;
            FairingKg = fairingKg;
            LowOrbitReserveMs = lowOrbitReserveMs;
            PolarReserveMs = polarReserveMs;
        }

        public string BoosterEngine { get; }
        public int BoosterEngines { get; }
        public int BoosterTankSteps { get; }
        public string UpperEngine { get; }
        public int UpperTankSteps { get; }

        /// <summary>The rocket on the pad without its payload, kg.</summary>
        public double StackMassKg { get; }

        public double SeaLevelThrustN { get; }
        public double BoosterPropellantKg { get; }
        public double UpperInertKg { get; }
        public double UpperPropellantKg { get; }
        public double UpperVacuumThrustN { get; }
        public double UpperIspS { get; }
        public double FairingKg { get; }

        /// <summary>Speed left at 200 km due east from the site, m/s, at each whole step of payload from zero.</summary>
        public IReadOnlyList<int> LowOrbitReserveMs { get; }

        /// <summary>The same to 200 km at 90°.</summary>
        public IReadOnlyList<int> PolarReserveMs { get; }
    }

    /// <summary>Which recorded curve a destination is flown on.</summary>
    public enum RecordedCurve
    {
        LowOrbit = 0,
        Polar = 1,
    }

    /// <summary>
    /// A destination as the recorded rocket reaches it: the recorded ascent it starts with, the burn it needs after that, and the
    /// destination whose proven payload calibrates it (itself when it has one).
    /// </summary>
    public sealed class RecordedDestination
    {
        public RecordedDestination(string id, RecordedCurve curve, double burnAfterOrbitMs, string calibratedById)
        {
            Id = id;
            Curve = curve;
            BurnAfterOrbitMs = burnAfterOrbitMs;
            CalibratedById = calibratedById;
        }

        public string Id { get; }
        public RecordedCurve Curve { get; }
        public double BurnAfterOrbitMs { get; }
        public string CalibratedById { get; }
    }

    /// <summary>The recorded rocket's own tunables (test support; one home): the table, the destinations, the lift-off floor, the stand-in's flight variation.</summary>
    public sealed class RecordedRocketTunables
    {
        public RecordedRocketTunables(IReadOnlyList<RecordedSheet> sheets, double payloadStepKg, IReadOnlyList<double> boosterTankLengthM,
            IReadOnlyList<double> upperTankLengthM, IReadOnlyList<RecordedDestination> destinations, double liftoffFloor, double padGravity,
            IReadOnlyList<double> variationHalfWidthsMs, int shortfallSamples, uint shortfallSampleSeed, int payloadIterations)
        {
            Sheets = sheets;
            PayloadStepKg = payloadStepKg;
            BoosterTankLengthM = boosterTankLengthM;
            UpperTankLengthM = upperTankLengthM;
            Destinations = destinations;
            LiftoffFloor = liftoffFloor;
            PadGravity = padGravity;
            VariationHalfWidthsMs = variationHalfWidthsMs;
            ShortfallSamples = shortfallSamples;
            ShortfallSampleSeed = shortfallSampleSeed;
            PayloadIterations = payloadIterations;
        }

        public IReadOnlyList<RecordedSheet> Sheets { get; }
        public double PayloadStepKg { get; }
        public IReadOnlyList<double> BoosterTankLengthM { get; }
        public IReadOnlyList<double> UpperTankLengthM { get; }
        public IReadOnlyList<RecordedDestination> Destinations { get; }

        /// <summary>The lowest lift-off thrust-to-weight flown: the lower edge of the hall estimate's fit (<c>SheetEstimateSettings.MinimumThrustToWeight</c>).</summary>
        public double LiftoffFloor { get; }

        /// <summary>The pad's gravity, m/s² (μ/R² of the Earth: what the estimate weighs the rocket with).</summary>
        public double PadGravity { get; }

        /// <summary>
        /// One flight's variation in the speed it has left, m/s: three triangular draws with these half-widths, learned after lift-off,
        /// after staging and in the upper stage's burn. <b>Not from the simulation</b> (its flights do not vary yet): chosen so 40 m/s to
        /// spare falls short about one flight in six, as the paper game's variation does (UX spec §3).
        /// </summary>
        public IReadOnlyList<double> VariationHalfWidthsMs { get; }

        public int ShortfallSamples { get; }
        public uint ShortfallSampleSeed { get; }
        public int PayloadIterations { get; }
    }

    /// <summary>Where the recorded rocket's tunables come from.</summary>
    public interface IRecordedRocketTunablesSource
    {
        RecordedRocketTunables Load();
    }

    /// <summary>
    /// The recorded table with the year-one destinations. Low orbit and polar are the recorded ascents. High orbit is the low-orbit
    /// ascent plus the transfer burn from a 200 km circular orbit to a 35 786 km apogee: √(μ(2/r₁ − 1/a)) − √(μ/r₁) with μ = 3.986 004
    /// 418 × 10¹⁴ m³/s², r₁ = 6 571 km, a = 24 367.5 km — 2 457 m/s (vis-viva; no flight has proven it).
    /// </summary>
    public sealed class RecordedRocketData : IRecordedRocketTunablesSource
    {
        const double EarthMu = 3.986004418e14, EarthRadius = 6371000.0, OrbitAltitude = 200000.0, HighApogeeAltitude = 35786000.0;

        public static double TransferBurnMs
        {
            get
            {
                double r1 = EarthRadius + OrbitAltitude, a = 0.5 * (r1 + EarthRadius + HighApogeeAltitude);
                return Math.Sqrt(EarthMu * (2 / r1 - 1 / a)) - Math.Sqrt(EarthMu / r1);
            }
        }

        public RecordedRocketTunables Load() => new RecordedRocketTunables(RecordedSheets.All, RecordedSheets.PayloadStepKg, RecordedSheets.BoosterTankLengthM,
            RecordedSheets.UpperTankLengthM,
            new[]
            {
                new RecordedDestination("leo", RecordedCurve.LowOrbit, 0, "leo"),
                new RecordedDestination("polar", RecordedCurve.Polar, 0, "polar"),
                new RecordedDestination("high", RecordedCurve.LowOrbit, TransferBurnMs, "leo"),
            },
            liftoffFloor: 1.03, padGravity: EarthMu / (EarthRadius * EarthRadius), variationHalfWidthsMs: new[] { 60.0, 60.0, 40.0 }, shortfallSamples: 300,
            shortfallSampleSeed: 12345, payloadIterations: 40);
    }

    /// <summary>The recorded rocket's arithmetic: look a sheet up, read its recorded curve, apply the proof's calibration.</summary>
    public interface IRecordedRocketModel
    {
        /// <summary>The estimate for a sheet, destination and payload, with <paramref name="variationMs"/> added to the speed it has left (0 = nominal).</summary>
        FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg, double variationMs);

        double MaxPayloadKg(FlightSheet sheet, string destinationId, double speedToSpareMs);

        /// <summary>The recorded sheet, or null when the table has none (an engine count the thrust structure does not take, a tank the parts do not make).</summary>
        RecordedSheet Find(FlightSheet sheet);
    }

    /// <summary>
    /// <b>Test/support composition, not the game's flight side.</b> Reads the recorded table (linear between whole tonnes), and shifts
    /// each recorded ascent by the difference between the hall estimate and the proof on the scenario's starting rocket
    /// (<see cref="StartingDesign.ReferencePayloads"/>: the estimate says 11.77 t and 9.28 t where the flown proof says 11.44 t and 8.58 t —
    /// 54 and 138 m/s), so the starting rocket carries exactly what was proven and every other sheet is the estimate less the same
    /// allowance. A sheet the table does not hold cannot fly.
    /// </summary>
    public sealed class RecordedRocketModel : IRecordedRocketModel
    {
        const double G0 = 9.80665;

        /// <summary>The speed "to spare" of a sheet the parts cannot build, m/s.</summary>
        const double CannotFlyMs = -99999;

        readonly RecordedRocketTunables _t;
        readonly Dictionary<string, RecordedSheet> _sheets = new Dictionary<string, RecordedSheet>();
        readonly Dictionary<string, double> _calibrationMs = new Dictionary<string, double>();

        public RecordedRocketModel(RecordedRocketTunables tunables, StartingDesign anchor)
        {
            _t = tunables ?? throw new ArgumentNullException(nameof(tunables));
            if (anchor == null)
                throw new ArgumentNullException(nameof(anchor));
            foreach (var s in _t.Sheets)
                _sheets[Key(s.BoosterEngine, s.BoosterEngines, s.BoosterTankSteps, s.UpperEngine, 1, s.UpperTankSteps)] = s;
            var start = _sheets[Key(anchor.Sheet.Booster.EngineId, anchor.Sheet.Booster.EngineCount, anchor.Sheet.Booster.TankSteps, anchor.Sheet.Upper.EngineId,
                anchor.Sheet.Upper.EngineCount, anchor.Sheet.Upper.TankSteps)];
            foreach (var proven in anchor.ReferencePayloads)
                _calibrationMs[proven.DestinationId] = Recorded(start, Destination(proven.DestinationId).Curve, proven.PayloadKg);
        }

        public RecordedSheet Find(FlightSheet sheet)
        {
            if (sheet.Stages.Count != 2)
                return null;
            var b = sheet.Stages[0];
            var u = sheet.Stages[1];
            return _sheets.TryGetValue(Key(b.EngineId, b.EngineCount, b.TankSteps, u.EngineId, u.EngineCount, u.TankSteps), out var found) ? found : null;
        }

        public FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg, double variationMs)
        {
            var s = Find(sheet);
            if (s == null)
                return new FlightEstimate(CannotFlyMs, -1, 0, _t.LiftoffFloor, 0);
            var d = Destination(destinationId);
            var calibration = _calibrationMs.TryGetValue(d.CalibratedById, out var c) ? c : 0;
            var spare = Recorded(s, d.Curve, payloadKg) - calibration - d.BurnAfterOrbitMs + variationMs;
            var liftoff = s.SeaLevelThrustN / ((s.StackMassKg + payloadKg) * _t.PadGravity);
            var upper = s.UpperVacuumThrustN / ((s.UpperInertKg + s.UpperPropellantKg + payloadKg + s.FairingKg) * G0);
            // The upper stage's propellant still aboard when it has that much speed to spare (negative: what it lacked).
            var left = (s.UpperInertKg + payloadKg) * (Math.Exp(spare / (s.UpperIspS * G0)) - 1);
            return new FlightEstimate(spare, left / s.UpperPropellantKg, liftoff, _t.LiftoffFloor, upper);
        }

        public double MaxPayloadKg(FlightSheet sheet, string destinationId, double speedToSpareMs)
        {
            var s = Find(sheet);
            if (s == null || Estimate(sheet, destinationId, 0, 0).SpeedToSpareMs < speedToSpareMs)
                return 0;
            double lo = 0, hi = _t.PayloadStepKg * (s.LowOrbitReserveMs.Count + 4);
            for (var i = 0; i < _t.PayloadIterations; i++)
            {
                var m = 0.5 * (lo + hi);
                if (Estimate(sheet, destinationId, m, 0).SpeedToSpareMs >= speedToSpareMs)
                    lo = m;
                else
                    hi = m;
            }
            var liftoffLimit = s.SeaLevelThrustN / (_t.LiftoffFloor * _t.PadGravity) - s.StackMassKg;
            return Math.Max(0, Math.Min(lo, liftoffLimit));
        }

        /// <summary>The recorded speed left at a payload: linear between the recorded steps, the last slope beyond them.</summary>
        double Recorded(RecordedSheet s, RecordedCurve curve, double payloadKg)
        {
            var points = curve == RecordedCurve.LowOrbit ? s.LowOrbitReserveMs : s.PolarReserveMs;
            var x = Math.Max(0, payloadKg) / _t.PayloadStepKg;
            var i = Math.Min((int)Math.Floor(x), points.Count - 2);
            return points[i] + (points[i + 1] - points[i]) * (x - i);
        }

        RecordedDestination Destination(string id)
        {
            foreach (var d in _t.Destinations)
                if (d.Id == id)
                    return d;
            throw new ArgumentException($"The recorded rocket has no destination '{id}'.");
        }

        static string Key(string e1, int n1, int s1, string e2, int n2, int s2) => e1 + "|" + n1 + "|" + s1 + "|" + e2 + "|" + n2 + "|" + s2;
    }

    /// <summary>One flight's variation, m/s: what it learns after lift-off, after staging and in the upper burn.</summary>
    public readonly struct RecordedVariation
    {
        public RecordedVariation(double afterLiftoff, double afterStaging, double upperBurn)
        {
            AfterLiftoff = afterLiftoff;
            AfterStaging = afterStaging;
            UpperBurn = upperBurn;
        }

        public double AfterLiftoff { get; }
        public double AfterStaging { get; }
        public double UpperBurn { get; }
        public double Total => AfterLiftoff + AfterStaging + UpperBurn;
    }

    /// <summary>Draws a flight's variation from its sequence (three triangular draws).</summary>
    public interface IRecordedVariation
    {
        RecordedVariation Draw(IRandomSequence random);
    }

    public sealed class TriangularVariation : IRecordedVariation
    {
        readonly IReadOnlyList<double> _halfWidths;

        public TriangularVariation(RecordedRocketTunables tunables)
        {
            _halfWidths = (tunables ?? throw new ArgumentNullException(nameof(tunables))).VariationHalfWidthsMs;
        }

        public RecordedVariation Draw(IRandomSequence r) => new RecordedVariation(Tri(r) * _halfWidths[0], Tri(r) * _halfWidths[1], Tri(r) * _halfWidths[2]);

        /// <summary>−1…1, peaked at 0.</summary>
        static double Tri(IRandomSequence r)
        {
            var a = r.Next();
            var b = r.Next();
            return a + b - 1;
        }
    }

    /// <summary>
    /// <b>Test/support composition:</b> the stand-in <see cref="IFlightEstimator"/> that speaks the simulation's numbers — payloads from the
    /// recorded hall-estimate table calibrated to the flown proofs (<see cref="RecordedRocketModel"/>), not the paper game's rocket
    /// equation. It "proves" every destination (the rig's <c>EstimateProofSource</c> reports it as the proof); the game itself gets the
    /// simulation's hall estimate and Prove behind the same contracts (S8 T1).
    /// </summary>
    public sealed class RecordedFlightEstimator : IFlightEstimator
    {
        readonly IRecordedRocketModel _model;
        readonly double[] _sample;

        public RecordedFlightEstimator(IRecordedRocketModel model, RecordedRocketTunables tunables, IRecordedVariation variation, IKeyedRandom random)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            if (tunables == null)
                throw new ArgumentNullException(nameof(tunables));
            // A fixed sample of the variation, so the read-out is the same every call.
            var r = random.Sequence(tunables.ShortfallSampleSeed);
            _sample = new double[tunables.ShortfallSamples];
            for (var i = 0; i < _sample.Length; i++)
                _sample[i] = variation.Draw(r).Total;
        }

        public string ModelId => "recorded-1";

        public bool Proves(string destinationId) => true;

        public string BuildProblem(FlightSheet sheet) => string.Empty;

        public FlightEstimate Estimate(FlightSheet sheet, string destinationId, double payloadKg) => _model.Estimate(sheet, destinationId, payloadKg, 0);

        public double MaxPayloadKg(FlightSheet sheet, string destinationId) => _model.MaxPayloadKg(sheet, destinationId, 0);

        public double PayloadWithMarginKg(FlightSheet sheet, string destinationId, double speedToSpareMs) =>
            Math.Min(_model.MaxPayloadKg(sheet, destinationId, 0), _model.MaxPayloadKg(sheet, destinationId, speedToSpareMs));

        public double ShortfallChance(FlightSheet sheet, string destinationId, double payloadKg, double neededSpeedToSpareMs)
        {
            var nominal = _model.Estimate(sheet, destinationId, payloadKg, 0).SpeedToSpareMs;
            var fails = 0;
            foreach (var v in _sample)
                if (nominal + v < neededSpeedToSpareMs)
                    fails++;
            return (double)fails / _sample.Length;
        }
    }

    /// <summary>
    /// <b>Test/support composition:</b> the stand-in <see cref="IFlightResolver"/> on the recorded rocket. One flight from its seed: its
    /// variation, then each first-time item in beat order, then one routine draw on the combined chance (the part picked by weight, then
    /// a cause), then a shortfall if the variation left it short — the same order of questions as the paper stand-in, on real numbers.
    /// </summary>
    public sealed class RecordedFlightResolver : IFlightResolver
    {
        readonly IRecordedRocketModel _model;
        readonly IRecordedVariation _variation;
        readonly IKeyedRandom _random;

        public RecordedFlightResolver(IRecordedRocketModel model, IRecordedVariation variation, IKeyedRandom random)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _variation = variation ?? throw new ArgumentNullException(nameof(variation));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public FlightResolution Resolve(FlightRequest request)
        {
            var r = _random.Sequence(request.Seed);
            var v = _variation.Draw(r);
            FlightEstimate At(double variationMs) => _model.Estimate(request.Sheet, request.DestinationId, request.PayloadKg, variationMs);
            var nominal = At(0);
            var actual = At(v.Total);

            var failure = FlightFailure.None;
            var firstTime = new List<FlightRisk>(request.Risks.FirstTime);
            firstTime.Sort((a, b) => a.Beat != b.Beat ? a.Beat.CompareTo(b.Beat) : string.CompareOrdinal(a.Key, b.Key));
            foreach (var item in firstTime)
            {
                var x = r.Next();
                if (failure.Kind == FlightFailureKind.None && x < item.Chance)
                    failure = new FlightFailure(FlightFailureKind.FirstTimeItem, item.Beat, item.Part, FirstCause(item), item.EngineId, item.Key);
            }

            var routine = request.Risks.Routine;
            double none = 1;
            foreach (var part in routine)
                none *= 1 - part.Chance;
            var total = 1 - none;
            var happens = r.Next();
            var which = r.Next();
            var why = r.Next();
            if (failure.Kind == FlightFailureKind.None && routine.Count > 0 && happens < total)
            {
                var pick = routine[routine.Count - 1];
                double sum = 0;
                foreach (var part in routine)
                {
                    sum += part.Chance;
                    if (which * total < sum)
                    {
                        pick = part;
                        break;
                    }
                }
                var cause = pick.Causes.Count > 0 ? pick.Causes[Math.Min(pick.Causes.Count - 1, (int)Math.Floor(why * pick.Causes.Count))] : string.Empty;
                failure = new FlightFailure(FlightFailureKind.Routine, pick.Beat, pick.Part, cause, pick.EngineId, pick.Key);
            }

            if (failure.Kind == FlightFailureKind.None && actual.SpeedToSpareMs < 0)
                failure = new FlightFailure(FlightFailureKind.Shortfall, FlightBeat.Orbit, "upper stage",
                    "it ran out of propellant " + Math.Floor(-actual.SpeedToSpareMs + 0.5).ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    " m/s short of the orbit", string.Empty, "shortfall");

            return new FlightResolution(failure, nominal, actual.SpeedToSpareMs, actual.ReserveFraction, At(v.AfterLiftoff).ReserveFraction,
                At(v.AfterLiftoff + v.AfterStaging).ReserveFraction);
        }

        static string FirstCause(FlightRisk risk) => risk.Causes.Count > 0 ? risk.Causes[0] : string.Empty;
    }

    /// <summary>
    /// <b>Test/support composition:</b> the stand-in <see cref="IDesignCostInputs"/> on the recorded rocket: the propellant each tank
    /// step holds (as built) and the tank lengths the steps stand for.
    /// </summary>
    public sealed class RecordedDesignCostInputs : IDesignCostInputs
    {
        readonly RecordedRocketTunables _t;
        readonly Dictionary<int, double> _boosterPropellantKg = new Dictionary<int, double>();
        readonly Dictionary<int, double> _upperPropellantKg = new Dictionary<int, double>();

        public RecordedDesignCostInputs(RecordedRocketTunables tunables)
        {
            _t = tunables ?? throw new ArgumentNullException(nameof(tunables));
            foreach (var s in _t.Sheets)
            {
                _boosterPropellantKg[s.BoosterTankSteps] = s.BoosterPropellantKg;
                _upperPropellantKg[s.UpperTankSteps] = s.UpperPropellantKg;
            }
        }

        public DesignBill Bill(FlightSheet sheet)
        {
            var engines = new List<EngineTally>();
            var stages = new StageTanks[sheet.Stages.Count];
            for (var i = 0; i < sheet.Stages.Count; i++)
            {
                var s = sheet.Stages[i];
                var lengths = i == 0 ? _t.BoosterTankLengthM : _t.UpperTankLengthM;
                var propellant = i == 0 ? _boosterPropellantKg : _upperPropellantKg;
                var step = Math.Max(1, Math.Min(lengths.Count, s.TankSteps));
                stages[i] = new StageTanks(propellant[step], lengths[step - 1], 0);
                var found = engines.FindIndex(e => e.EngineId == s.EngineId);
                if (found < 0)
                    engines.Add(new EngineTally(s.EngineId, s.EngineCount));
                else
                    engines[found] = new EngineTally(s.EngineId, engines[found].Count + s.EngineCount);
            }
            return new DesignBill(engines, stages, sheet.FairingId);
        }
    }
}

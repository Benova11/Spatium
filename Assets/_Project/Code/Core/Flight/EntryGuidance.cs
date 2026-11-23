using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>One predictor–corrector solve: the bank magnitude σ₀, the range and peak acceleration it predicts, the predictions it took.</summary>
    public readonly struct EntrySolution
    {
        public EntrySolution(double bank, double predictedRange, double peakAcceleration, bool exited, int predictions, int steps)
        {
            Bank = bank;
            PredictedRange = predictedRange;
            PeakAcceleration = peakAcceleration;
            Exited = exited;
            Predictions = predictions;
            Steps = steps;
        }

        /// <summary>σ₀, rad in [0, max].</summary>
        public double Bank { get; }

        public double PredictedRange { get; }
        public double PeakAcceleration { get; }
        public bool Exited { get; }
        public int Predictions { get; }

        /// <summary>RK4 steps over all its predictions (the cost).</summary>
        public int Steps { get; }
    }

    /// <summary>The longitudinal entry guidance (M5 brief §D): the bank magnitude that flies the range to go.</summary>
    public interface IEntryGuidance
    {
        /// <summary>σ₀ for <paramref name="rangeToGo"/> from <paramref name="start"/>, with the estimates, warm-started at <paramref name="warmBank"/>.</summary>
        EntrySolution Solve(in EntryModelState start, double ballisticCoefficient, double liftToDrag, double rangeToGo, double warmBank);

        /// <summary>One prediction at a constant bank <paramref name="bank"/> (rad, magnitude) from <paramref name="start"/> (the skip cue, S5 T8).</summary>
        EntryModelResult FlyConstant(in EntryModelState start, double ballisticCoefficient, double liftToDrag, double bank);
    }

    /// <summary>
    /// The reference <see cref="IEntryGuidance"/>: a numerical predictor–corrector on the bank magnitude (Lu, "Entry Guidance: A Unified
    /// Method", JGCD 37(3), 2014; brief §D steps 2–3). z(σ₀) = s_pred(σ₀) − s_go, decreasing in σ₀ (lift down flies shorter); a secant from
    /// the warm start and a point <see cref="SecondPoint"/> away, at most <see cref="EntryGuidanceSettings.CorrectorIterations"/> more
    /// predictions, σ₀ clamped to [0, σ_max] — no root, the bound. A fixed count: ≤ 1 + iterations predictions per solve.
    /// </summary>
    public sealed class EntryGuidance : IEntryGuidance
    {
        /// <summary>The secant's second point from the warm start, rad (a numerical seed, not a tunable).</summary>
        const double SecondPoint = 10.0 * MathD.DegreesToRadians;

        readonly IEntryTrajectoryModel _model;
        readonly EntryGuidanceSettings _settings;

        public EntryGuidance(IEntryTrajectoryModel model, EntryGuidanceSettings settings)
        {
            _model = model;
            _settings = settings;
        }

        public EntrySolution Solve(in EntryModelState start, double ballisticCoefficient, double liftToDrag, double rangeToGo, double warmBank)
        {
            double max = _settings.MaxBank;
            double a = MathD.Clamp(warmBank, 0.0, max);
            EntryModelResult ra = Predict(in start, ballisticCoefficient, liftToDrag, a);
            int predictions = 1, steps = ra.Steps;
            double za = ra.Range - rangeToGo;
            double b = a + (za > 0 ? SecondPoint : -SecondPoint);
            b = b > max ? a - SecondPoint : b < 0 ? a + SecondPoint : b;
            EntryModelResult best = ra;
            double bestBank = a, bestMiss = System.Math.Abs(za);
            for (int i = 0; i < _settings.CorrectorIterations; i++)
            {
                b = MathD.Clamp(b, 0.0, max);
                EntryModelResult rb = Predict(in start, ballisticCoefficient, liftToDrag, b);
                predictions++;
                steps += rb.Steps;
                double zb = rb.Range - rangeToGo;
                if (System.Math.Abs(zb) < bestMiss)
                {
                    best = rb;
                    bestBank = b;
                    bestMiss = System.Math.Abs(zb);
                }

                if (zb == za || (b == 0 && zb < 0) || (b == max && zb > 0))
                {
                    break;
                }

                double next = b - zb * (b - a) / (zb - za);
                a = b;
                za = zb;
                b = double.IsNaN(next) ? a : next;
            }

            return new EntrySolution(bestBank, best.Range, best.PeakAcceleration, best.Exited, predictions, steps);
        }

        public EntryModelResult FlyConstant(in EntryModelState start, double ballisticCoefficient, double liftToDrag, double bank) =>
            _model.Predict(in start, new EntryModelVehicle(ballisticCoefficient, liftToDrag, bank, bank, bank));

        EntryModelResult Predict(in EntryModelState start, double ballisticCoefficient, double liftToDrag, double bank) =>
            _model.Predict(in start, new EntryModelVehicle(ballisticCoefficient, liftToDrag, bank, _settings.FinalBank, 0.0));
    }
}

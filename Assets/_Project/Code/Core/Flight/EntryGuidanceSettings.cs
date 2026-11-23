using System;
using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The ENTRY program's tunables (M5 brief §D "Guidance"; one home per number; the engine side maps them from the flight-control asset).
    /// Fixed counts and steps: the predictor's cost per solve is bounded (<see cref="MaxPredictorSteps"/> × (1 + <see cref="CorrectorIterations"/>)).
    /// </summary>
    public sealed class EntryGuidanceSettings
    {
        public EntryGuidanceSettings(double captureAcceleration, double estimateSettle, double estimateTimeConstant, double solvePeriod,
            double predictorStep, int maxPredictorSteps, int correctorIterations, double finalBank, double finalSpeed, double endAltitude,
            double maxBank, double accelerationLimit, double bankRate, double reversalDeadbandLow, double reversalDeadbandHigh, double exitPenalty,
            double spinRate, double shieldAlignment, double nominalBank, double backupSkipSpeed)
        {
            if (!(nominalBank > 0 && nominalBank < System.Math.PI) || !(backupSkipSpeed > 0)) throw new ArgumentOutOfRangeException(nameof(nominalBank));
            NominalBank = nominalBank;
            BackupSkipSpeed = backupSkipSpeed;
            if (!(captureAcceleration > 0)) throw new ArgumentOutOfRangeException(nameof(captureAcceleration));
            if (!(solvePeriod > 0) || !(predictorStep > 0)) throw new ArgumentOutOfRangeException(nameof(solvePeriod));
            if (maxPredictorSteps < 1 || correctorIterations < 1) throw new ArgumentOutOfRangeException(nameof(maxPredictorSteps));
            if (!(maxBank > 0 && maxBank <= System.Math.PI)) throw new ArgumentOutOfRangeException(nameof(maxBank));
            CaptureAcceleration = captureAcceleration;
            EstimateSettle = estimateSettle;
            EstimateTimeConstant = estimateTimeConstant;
            SolvePeriod = solvePeriod;
            PredictorStep = predictorStep;
            MaxPredictorSteps = maxPredictorSteps;
            CorrectorIterations = correctorIterations;
            FinalBank = finalBank;
            FinalSpeed = finalSpeed;
            EndAltitude = endAltitude;
            MaxBank = maxBank;
            AccelerationLimit = accelerationLimit;
            BankRate = bankRate;
            ReversalDeadbandLow = reversalDeadbandLow;
            ReversalDeadbandHigh = reversalDeadbandHigh;
            ExitPenalty = exitPenalty;
            SpinRate = spinRate;
            ShieldAlignment = shieldAlignment;
        }

        const double Degree = MathD.DegreesToRadians, G0 = PhysicalConstants.StandardGravity;

        /// <summary>
        /// Brief §D (Lu 2014 FNPEG-style): capture at 0.05 g; the estimates settle 5 s with τ 5 s; a solve every 1 s; RK4 at 1 s, at most 1,200
        /// steps; 4 secant iterations; σ_f 70° at V = 1 km/s (the bank profile's end and FINAL); the prediction flown on to 7 km (the drogue
        /// altitude: the ~20–30 km after 1 km/s included, not subtracted); σ₀ in [0°, 170°]; the 8 g limiter; command (and flown) bank rate
        /// 15°/s; the reversal dead-band 2° + 4°·(V − 2 km/s)/9 km/s (S5 T9, astrodynamics review A3: the 1° floor gave six reversals; 140 km of
        /// crossrange under 2° + 6° was inside its band, 2,000 km · sin 6°, not a bug); an exit counts as +5,000 km; SPIN a 20°/s body-axis
        /// roll rate (A2: fast against the ~60 s deceleration pulse); PREP's shield within 10° of the flow; the footprint's middle bank 65°
        /// (BACKUP's constant bank, the EMS procedure; the aim of an engage inside the interface without one); BACKUP's lift-down on a
        /// climb above 7.8 km/s (A2).
        /// </summary>
        public static EntryGuidanceSettings Default => new EntryGuidanceSettings(0.05 * G0, 5.0, 5.0, 1.0, 1.0, 1200, 4, 70 * Degree, 1000.0, 7000.0,
            170 * Degree, 8 * G0, 15 * Degree, 2 * Degree, 6 * Degree, 5_000_000.0, 20 * Degree, 10 * Degree, 65 * Degree, 7800.0);

        /// <summary>CAPTURE begins when the drag acceleration reaches this, m/s².</summary>
        public double CaptureAcceleration { get; }

        /// <summary>CAPTURE flies lift up this long while the estimates settle, s.</summary>
        public double EstimateSettle { get; }

        /// <summary>The estimates' first-order filter time constant, s.</summary>
        public double EstimateTimeConstant { get; }

        /// <summary>The predictor–corrector solves this often, s.</summary>
        public double SolvePeriod { get; }

        /// <summary>The predictor's RK4 step, s …</summary>
        public double PredictorStep { get; }

        /// <summary>… and its step bound per prediction.</summary>
        public int MaxPredictorSteps { get; }

        /// <summary>Secant iterations per solve (after the first prediction).</summary>
        public int CorrectorIterations { get; }

        /// <summary>σ_f: the bank profile's value at the final speed, rad.</summary>
        public double FinalBank { get; }

        /// <summary>The bank profile ends (and FINAL begins) at this air-relative speed, m/s.</summary>
        public double FinalSpeed { get; }

        /// <summary>The prediction ends at this altitude (the drogue altitude), m.</summary>
        public double EndAltitude { get; }

        /// <summary>σ₀'s upper bound, rad.</summary>
        public double MaxBank { get; }

        /// <summary>The g-limiter: above this sensed acceleration the bank moves toward lift-up, m/s².</summary>
        public double AccelerationLimit { get; }

        /// <summary>The bank command's rate limit, rad/s.</summary>
        public double BankRate { get; }

        /// <summary>The reversal dead-band on the heading error: this at ≤ 2 km/s …, rad</summary>
        public double ReversalDeadbandLow { get; }

        /// <summary>… this at 11 km/s, rad (linear in between).</summary>
        public double ReversalDeadbandHigh { get; }

        /// <summary>A predicted exit above the interface counts as this much extra range, m.</summary>
        public double ExitPenalty { get; }

        /// <summary>SPIN: the body-axis roll rate, rad/s.</summary>
        public double SpinRate { get; }

        /// <summary>The constant bank at the footprint's middle, rad: BACKUP holds it; an engage inside the interface with no aim aims where it lands.</summary>
        public double NominalBank { get; }

        /// <summary>BACKUP: climbing above this air-relative speed, the lift goes down (no skip-out), m/s.</summary>
        public double BackupSkipSpeed { get; }

        /// <summary>PREP: the shield counts as forward within this of the air-relative flow, rad.</summary>
        public double ShieldAlignment { get; }

        /// <summary>The reversal dead-band at air-relative speed <paramref name="speed"/>, rad.</summary>
        public double ReversalDeadband(double speed) =>
            ReversalDeadbandLow + (ReversalDeadbandHigh - ReversalDeadbandLow) * MathD.Clamp((speed - 2000.0) / 9000.0, 0.0, 1.0);
    }
}

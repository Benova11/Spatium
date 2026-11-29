using System;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// The one home of the hall estimate's allowances (immutable, SI; S7 T4): what <see cref="ISheetEstimate"/> charges an ascent beyond
    /// the rocket equation. An ascent to a circular orbit needs the orbit's speed less the site's rotation, plus the loss
    /// <para>L = <see cref="LossOffset"/> + <see cref="LossPerInverseThrustToWeight"/>/ψ₀ + <see cref="LossPerInverseThrustToWeightSquared"/>/ψ₀²
    /// + <see cref="HoldLossFactor"/>·H + <see cref="LossPerStagingSpeed"/>·Δv₁ + <see cref="LossPerInverseSecondStageThrustToWeight"/>/τ₂,</para>
    /// with ψ₀ the lift-off thrust-to-weight (the booster's climb out of the air: gravity, drag, steering), Δv₁ the booster's Δv (a booster
    /// that hands over faster leaves less climbing to do), τ₂ the second stage's thrust-to-weight at ignition (a short second burn has to
    /// be lofted), and H the <b>hold-altitude sum</b> over the upper stages' burns: below orbital speed a stage must aim the share
    /// sin θ = <see cref="HoldAltitudeShare"/>·g·(1 − v²/v_c²)/a of its acceleration a upward against the gravity its speed v does not
    /// yet cancel (v_c the orbit's speed; never more than all of it), and only cos θ of each step's Δv builds speed — the rest is H. The
    /// speed that sum starts from is the site's rotation plus Δv₁ less <see cref="BoosterSpeedLoss"/>.
    /// <para>The stages' Δv are taken as flown: the booster's exhaust velocity is its vacuum one less <see cref="BackPressureShare"/> of
    /// the gap to sea level; the fairing rides through the booster's burn and <see cref="FairingCarriedShare"/> of the second stage's
    /// propellant. An orbit at another altitude than <see cref="CalibrationAltitude"/> costs the difference of the climb's
    /// energy-equivalent speed √(μ(2/R − 1/r)) − √(μ/r) between the two.</para>
    /// <para><b>Calibration</b> (2026-11-29): a least-squares fit of the six loss coefficients to flown proofs of the autopilot spike's
    /// designs as the shipped generator builds them — 200 km due east from 28.5° N; 24 that fly (the Δv left in orbit) and 10 that fall
    /// short by under 600 m/s (the shortfall), the others refused outright; back-pressure 0.2 from the flown losses (0.16–0.31), fairing
    /// share 0.1 and hold share 0.8 fixed by hand. In sample the reserve is right to 40 m/s rms (83 at most); leaving each design out of
    /// its own fit, 50 m/s rms (122 at most). The fit covers ψ₀ 1.03–2.3, τ₂ 0.6–2.2 and Δv₁ 2.4–5.8 km/s (the ranges below: outside
    /// them each term is held at the edge), methalox stages on two diameters, two and three stages; it is an allowance, not a law —
    /// re-fit it when parts, the ascent program or the site change (the LongRun <c>SheetEstimateMissionTests</c> re-fly the comparison).</para>
    /// </summary>
    public sealed class SheetEstimateSettings
    {
        public SheetEstimateSettings(double lossOffset, double lossPerInverseThrustToWeight, double lossPerInverseThrustToWeightSquared, double holdLossFactor,
            double lossPerStagingSpeed, double lossPerInverseSecondStageThrustToWeight, double backPressureShare, double fairingCarriedShare, double holdAltitudeShare,
            double boosterSpeedLoss, double minimumThrustToWeight, double maximumThrustToWeight, double minimumSecondStageThrustToWeight,
            double maximumSecondStageThrustToWeight, double minimumStagingDeltaV, double maximumStagingDeltaV, double calibrationAltitude, double reserve, int burnSteps,
            double payloadTolerance)
        {
            if (backPressureShare < 0 || backPressureShare > 1) throw new ArgumentOutOfRangeException(nameof(backPressureShare));
            if (fairingCarriedShare < 0 || fairingCarriedShare > 1) throw new ArgumentOutOfRangeException(nameof(fairingCarriedShare));
            if (!(holdAltitudeShare >= 0)) throw new ArgumentOutOfRangeException(nameof(holdAltitudeShare));
            if (!(minimumThrustToWeight > 1) || !(maximumThrustToWeight > minimumThrustToWeight)) throw new ArgumentException("The lift-off T/W range needs 1 < min < max.");
            if (!(minimumSecondStageThrustToWeight > 0) || !(maximumSecondStageThrustToWeight > minimumSecondStageThrustToWeight)) throw new ArgumentException("The second-stage T/W range needs 0 < min < max.");
            if (!(maximumStagingDeltaV > minimumStagingDeltaV)) throw new ArgumentException("The staging Δv range needs min < max.");
            if (!(calibrationAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(calibrationAltitude));
            if (burnSteps < 1) throw new ArgumentOutOfRangeException(nameof(burnSteps));
            if (!(payloadTolerance > 0)) throw new ArgumentOutOfRangeException(nameof(payloadTolerance));
            LossOffset = lossOffset;
            LossPerInverseThrustToWeight = lossPerInverseThrustToWeight;
            LossPerInverseThrustToWeightSquared = lossPerInverseThrustToWeightSquared;
            HoldLossFactor = holdLossFactor;
            LossPerStagingSpeed = lossPerStagingSpeed;
            LossPerInverseSecondStageThrustToWeight = lossPerInverseSecondStageThrustToWeight;
            BackPressureShare = backPressureShare;
            FairingCarriedShare = fairingCarriedShare;
            HoldAltitudeShare = holdAltitudeShare;
            BoosterSpeedLoss = boosterSpeedLoss;
            MinimumThrustToWeight = minimumThrustToWeight;
            MaximumThrustToWeight = maximumThrustToWeight;
            MinimumSecondStageThrustToWeight = minimumSecondStageThrustToWeight;
            MaximumSecondStageThrustToWeight = maximumSecondStageThrustToWeight;
            MinimumStagingDeltaV = minimumStagingDeltaV;
            MaximumStagingDeltaV = maximumStagingDeltaV;
            CalibrationAltitude = calibrationAltitude;
            Reserve = reserve;
            BurnSteps = burnSteps;
            PayloadTolerance = payloadTolerance;
        }

        /// <summary>The calibration of 2026-11-29 (the type's summary): approve at no reserve, 200 burn steps, payload to 0.1 %.</summary>
        public static SheetEstimateSettings Default => new SheetEstimateSettings(
            lossOffset: 3237.0, lossPerInverseThrustToWeight: -4887.0, lossPerInverseThrustToWeightSquared: 4878.0, holdLossFactor: 1.120,
            lossPerStagingSpeed: -0.0878, lossPerInverseSecondStageThrustToWeight: -632.0, backPressureShare: 0.2, fairingCarriedShare: 0.1,
            holdAltitudeShare: 0.8, boosterSpeedLoss: 1100.0, minimumThrustToWeight: 1.03, maximumThrustToWeight: 2.3, minimumSecondStageThrustToWeight: 0.6,
            maximumSecondStageThrustToWeight: 2.2, minimumStagingDeltaV: 2400.0, maximumStagingDeltaV: 5800.0, calibrationAltitude: 200000.0, reserve: 0.0,
            burnSteps: 200, payloadTolerance: 0.001);

        /// <summary>m/s.</summary>
        public double LossOffset { get; }

        /// <summary>m/s per unit 1/ψ₀, and …</summary>
        public double LossPerInverseThrustToWeight { get; }

        /// <summary>… per unit 1/ψ₀².</summary>
        public double LossPerInverseThrustToWeightSquared { get; }

        /// <summary>What the hold-altitude sum is charged at (1: as summed).</summary>
        public double HoldLossFactor { get; }

        /// <summary>m/s of loss per m/s of the booster's Δv (negative: a credit).</summary>
        public double LossPerStagingSpeed { get; }

        /// <summary>m/s per unit 1/τ₂ (negative: a longer second burn is a credit; the hold-altitude sum is its price).</summary>
        public double LossPerInverseSecondStageThrustToWeight { get; }

        /// <summary>The share of the booster's vacuum-to-sea-level exhaust-velocity gap it loses over its burn, 0..1.</summary>
        public double BackPressureShare { get; }

        /// <summary>The share of the second stage's propellant burnt before the fairing goes, 0..1.</summary>
        public double FairingCarriedShare { get; }

        /// <summary>The share of the uncancelled gravity an upper stage's thrust must hold (under 1: the height and climb rate the booster left it).</summary>
        public double HoldAltitudeShare { get; }

        /// <summary>What the booster's Δv does not turn into the speed the hold-altitude sum starts from, m/s.</summary>
        public double BoosterSpeedLoss { get; }

        /// <summary>The lift-off thrust-to-weight range of the fit (outside it the terms are held at the edge), and …</summary>
        public double MinimumThrustToWeight { get; }

        public double MaximumThrustToWeight { get; }

        /// <summary>… the second stage's, and …</summary>
        public double MinimumSecondStageThrustToWeight { get; }

        public double MaximumSecondStageThrustToWeight { get; }

        /// <summary>… the booster Δv's, m/s.</summary>
        public double MinimumStagingDeltaV { get; }

        public double MaximumStagingDeltaV { get; }

        /// <summary>The orbit altitude the allowances were fitted at, m.</summary>
        public double CalibrationAltitude { get; }

        /// <summary>The Δv a design must have left at the orbit to be approved, m/s.</summary>
        public double Reserve { get; }

        /// <summary>Steps an upper stage's burn is summed in (fixed: the estimate is deterministic).</summary>
        public int BurnSteps { get; }

        /// <summary>The estimated payload is found within this share of itself.</summary>
        public double PayloadTolerance { get; }
    }
}

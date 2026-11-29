using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Proving;

namespace Spatium.Core.Sheets
{
    /// <summary>What the hall estimate says of a design (<see cref="SheetEstimateResult.Verdict"/>).</summary>
    public enum SheetVerdict
    {
        /// <summary>It reaches the orbit with the reserve the settings ask for.</summary>
        Flies = 0,

        /// <summary>Its thrust on the pad is not more than its weight.</summary>
        DoesNotLiftOff = 1,

        /// <summary>It falls short, and a stage after the first lights with less thrust than weight (the proof's own weak-stage figure).</summary>
        UpperStageTooWeak = 2,

        /// <summary>Its stages do not give the speed the orbit needs.</summary>
        NotEnoughSpeed = 3,

        /// <summary>The orbit's inclination is under the site's latitude: no direct ascent reaches it.</summary>
        OrbitNotReachable = 4,
    }

    /// <summary>One stage in an estimate (immutable, SI), bottom-up.</summary>
    public sealed class SheetStageEstimate
    {
        public SheetStageEstimate(double ignitionMass, double burnoutMass, double deltaV, double thrustToWeight, double holdLoss)
        {
            IgnitionMass = ignitionMass;
            BurnoutMass = burnoutMass;
            DeltaV = deltaV;
            ThrustToWeight = thrustToWeight;
            HoldLoss = holdLoss;
        }

        /// <summary>The vehicle when the stage lights and when it is empty, kg (the fairing gone where it goes).</summary>
        public double IgnitionMass { get; }

        public double BurnoutMass { get; }

        /// <summary>
        /// The stage's Δv as it is flown, m/s: the booster's with its back-pressure allowance, the second stage's with the fairing dropped
        /// part-way, the others' in vacuum.
        /// </summary>
        public double DeltaV { get; }

        /// <summary>Vacuum thrust over weight at ignition (g₀) — the proof's figure (<c>LaunchFacts.StageThrustToWeight</c>).</summary>
        public double ThrustToWeight { get; }

        /// <summary>What the stage is estimated to spend holding altitude before the orbit is reached, m/s (0 for the booster: its losses are the fitted ones).</summary>
        public double HoldLoss { get; }
    }

    /// <summary>
    /// The hall estimate of a design (immutable, SI): per stage the Δv and thrust-to-weight at ignition, what the ascent asks for and what
    /// is left (negative: short), the payload the same vehicle is estimated to carry to the orbit, and the verdict with its plain reason.
    /// </summary>
    public sealed class SheetEstimateResult
    {
        public SheetEstimateResult(IReadOnlyList<SheetStageEstimate> stages, double liftOffThrustToWeight, double deltaV, double reserve, double payload,
            SheetVerdict verdict, string reason, int weakestUpperStage)
        {
            Stages = stages ?? Array.Empty<SheetStageEstimate>();
            LiftOffThrustToWeight = liftOffThrustToWeight;
            DeltaV = deltaV;
            Reserve = reserve;
            Payload = payload;
            Verdict = verdict;
            Reason = reason;
            WeakestUpperStage = weakestUpperStage;
        }

        /// <summary>Bottom-up: the booster first.</summary>
        public IReadOnlyList<SheetStageEstimate> Stages { get; }

        /// <summary>Sea-level thrust over weight on the pad (the pad's gravity).</summary>
        public double LiftOffThrustToWeight { get; }

        /// <summary>The stages' Δv summed, m/s.</summary>
        public double DeltaV { get; }

        /// <summary>What the ascent is estimated to need of it, m/s (<see cref="DeltaV"/> − <see cref="Reserve"/>).</summary>
        public double Required => DeltaV - Reserve;

        /// <summary>The Δv left at the orbit, m/s; negative: the speed it ends short by.</summary>
        public double Reserve { get; }

        /// <summary>The payload this vehicle (its structure as built) is estimated to carry to the orbit, kg; 0 when it carries none.</summary>
        public double Payload { get; }

        public SheetVerdict Verdict { get; }
        public bool Flies => Verdict == SheetVerdict.Flies;

        /// <summary>"flies with about 320 m/s to spare", "upper stage too weak (thrust-to-weight 0.4 at ignition)", "not enough speed (short by about 300 m/s)".</summary>
        public string Reason { get; }

        /// <summary>The stage after the first with the lowest thrust-to-weight at ignition (0-based; −1 for a single stage).</summary>
        public int WeakestUpperStage { get; }

        public override string ToString() => Reason;
    }

    /// <summary>
    /// The assembly hall's estimate (S7 T4): pure and instant — no flight —, from a vehicle's mass statement alone. It knows upper stages:
    /// per-stage Δv with the fairing dropped where it is dropped, thrust-to-weight at each ignition, what a weak stage loses holding
    /// altitude, the payload to the orbit, and a verdict in plain words. The rule and its allowances: <see cref="SheetEstimateSettings"/>.
    /// </summary>
    public interface ISheetEstimate
    {
        SheetEstimateResult Estimate(SheetMassStatement vehicle, AscentTarget target, ILaunchSite site);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Assembly;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Proving;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>
    /// The reference <see cref="ISheetEstimate"/> (the rule and its allowances are stated on <see cref="SheetEstimateSettings"/>): the
    /// stages' Δv as flown by the rocket equation, the hold-altitude sum over the upper stages' burns in fixed steps, the loss from the
    /// settings' formula, and the reserve = Δv − (the orbit's speed + the climb allowance − the site's rotation along the launch azimuth,
    /// <see cref="AscentRequirement.RotationCredit"/>) − loss. The payload is the heaviest at which the reserve is still there
    /// (bisection on the same sum; the vehicle's structure as built).
    /// </summary>
    public sealed class SheetEstimate : ISheetEstimate
    {
        /// <summary>Bisection steps of the payload search at most (fixed: deterministic; 2⁻⁶⁰ of the bracket is far past the tolerance).</summary>
        const int PayloadSteps = 60;

        /// <summary>The payload search's bracket grows by doubling at most this many times (2⁴⁰ × the first guess).</summary>
        const int BracketDoublings = 40;

        readonly IBodyCatalog _bodies;
        readonly SheetEstimateSettings _settings;
        readonly double _weakStageThrustToWeight;

        /// <param name="weakStageThrustToWeight">
        /// The thrust-to-weight under which a stage after the first is named as the reason a design falls short (the proof's figure:
        /// <c>AscentTrimSettings.WeakStageThrustToWeight</c>, its home).
        /// </param>
        public SheetEstimate(IBodyCatalog bodies, SheetEstimateSettings settings, double weakStageThrustToWeight)
        {
            _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _weakStageThrustToWeight = weakStageThrustToWeight;
        }

        /// <summary>The orbit and the site as the sum needs them.</summary>
        readonly struct Ascent
        {
            public Ascent(double orbitSpeed, double orbitGravity, double padGravity, double startSpeed, double ideal)
            {
                OrbitSpeed = orbitSpeed;
                OrbitGravity = orbitGravity;
                PadGravity = padGravity;
                StartSpeed = startSpeed;
                Ideal = ideal;
            }

            /// <summary>√(μ/r), m/s.</summary>
            public double OrbitSpeed { get; }

            public double OrbitGravity { get; }
            public double PadGravity { get; }

            /// <summary>The site's rotation along the launch azimuth, m/s.</summary>
            public double StartSpeed { get; }

            /// <summary>What the ascent needs before its losses, m/s: the orbit's speed plus the climb allowance for its altitude, less the rotation.</summary>
            public double Ideal { get; }
        }

        /// <summary>One run of the sum.</summary>
        sealed class Run
        {
            public readonly List<SheetStageEstimate> Stages = new List<SheetStageEstimate>();
            public double LiftOffThrustToWeight, DeltaV, Reserve;
            public int WeakestUpperStage = -1;
            public double WeakestThrustToWeight = double.NaN;
        }

        public SheetEstimateResult Estimate(SheetMassStatement vehicle, AscentTarget target, ILaunchSite site)
        {
            if (vehicle == null) throw new ArgumentNullException(nameof(vehicle));
            CelestialBodyDefinition body = _bodies.Get(site.Body);
            double latitude = site.Location.Latitude;
            double azimuth = LaunchAzimuth.InertialForInclination(target.Inclination, latitude);
            if (double.IsNaN(azimuth) || vehicle.Stages.Count == 0)
            {
                return new SheetEstimateResult(null, 0, 0, 0, 0, SheetVerdict.OrbitNotReachable,
                    $"the orbit is not reached directly from this site (latitude {Number(latitude * MathD.RadiansToDegrees, "0.0")}°)", -1);
            }

            double mu = body.GravitationalParameter, radius = body.Radius;
            double orbit = radius + target.Altitude;
            double orbitSpeed = System.Math.Sqrt(mu / orbit);
            double climb = Climb(mu, radius, orbit) - Climb(mu, radius, radius + _settings.CalibrationAltitude);
            double rotation = AscentRequirement.RotationCredit(body, latitude, azimuth);
            var ascent = new Ascent(orbitSpeed, mu / (orbit * orbit), mu / (radius * radius), rotation, orbitSpeed + climb - rotation);

            Run run = Sum(vehicle, ascent);
            double payload = Payload(vehicle, ascent);
            SheetVerdict verdict = Verdict(run, out string reason);
            return new SheetEstimateResult(run.Stages, run.LiftOffThrustToWeight, run.DeltaV, run.Reserve, payload, verdict, reason, run.WeakestUpperStage);
        }

        /// <summary>The climb's energy-equivalent speed over the orbit's own: √(μ(2/R − 1/r)) − √(μ/r), m/s.</summary>
        static double Climb(double mu, double surface, double orbit) => System.Math.Sqrt(mu * (2 / surface - 1 / orbit)) - System.Math.Sqrt(mu / orbit);

        SheetVerdict Verdict(Run run, out string reason)
        {
            if (!(run.LiftOffThrustToWeight > 1))
            {
                reason = $"does not lift off (thrust-to-weight {Number(run.LiftOffThrustToWeight, "0.00")} on the pad)";
                return SheetVerdict.DoesNotLiftOff;
            }

            if (run.Reserve >= _settings.Reserve)
            {
                reason = $"flies with about {Number(Tens(run.Reserve), "0")} m/s to spare";
                return SheetVerdict.Flies;
            }

            if (run.WeakestUpperStage >= 0 && run.WeakestThrustToWeight < _weakStageThrustToWeight)
            {
                reason = $"upper stage too weak (thrust-to-weight {Number(run.WeakestThrustToWeight, "0.0#")} at ignition)";
                return SheetVerdict.UpperStageTooWeak;
            }

            reason = $"not enough speed (short by about {Number(System.Math.Max(10, Tens(_settings.Reserve - run.Reserve)), "0")} m/s)";
            return SheetVerdict.NotEnoughSpeed;
        }

        /// <summary>The heaviest payload the vehicle carries with the settings' reserve, kg (0 when it carries none).</summary>
        double Payload(SheetMassStatement vehicle, in Ascent ascent)
        {
            Ascent orbit = ascent;
            bool Carries(double payload)
            {
                Run run = Sum(vehicle.WithPayload(payload), orbit);
                return run.LiftOffThrustToWeight > 1 && run.Reserve >= _settings.Reserve;
            }

            if (!Carries(0))
            {
                return 0;
            }

            double low = 0, high = System.Math.Max(1.0, vehicle.PayloadMass);
            for (int i = 0; i < BracketDoublings && Carries(high); i++)
            {
                low = high;
                high *= 2;
            }

            for (int i = 0; i < PayloadSteps && high - low > _settings.PayloadTolerance * high; i++)
            {
                double mid = 0.5 * (low + high);
                if (Carries(mid)) low = mid; else high = mid;
            }

            return low;
        }

        Run Sum(SheetMassStatement vehicle, in Ascent ascent)
        {
            SheetEstimateSettings s = _settings;
            const double g0 = PhysicalConstants.StandardGravity;
            var run = new Run();
            int count = vehicle.Stages.Count;
            double fairing = vehicle.FairingMass;

            // The booster: its Δv with the back-pressure allowance; the speed it hands over.
            SheetStageMass booster = vehicle.Stages[0];
            double mass = vehicle.LiftOffMass;
            run.LiftOffThrustToWeight = LiftOff(booster, mass, ascent.PadGravity);
            double exhaust = g0 * (booster.VacuumIsp - s.BackPressureShare * (booster.VacuumIsp - booster.SeaLevelIsp));
            double boosterDeltaV = exhaust * System.Math.Log(mass / (mass - booster.Propellant));
            double speed = ascent.StartSpeed + boosterDeltaV - s.BoosterSpeedLoss;
            run.Stages.Add(new SheetStageEstimate(mass, mass - booster.Propellant, boosterDeltaV, booster.VacuumThrust / (mass * g0), 0));
            run.DeltaV = boosterDeltaV;

            bool reached = false;
            double holdSum = 0, secondStageThrustToWeight = s.MaximumSecondStageThrustToWeight;
            for (int k = 1; k < count; k++)
            {
                SheetStageMass stage = vehicle.Stages[k];
                bool carriesFairing = k == 1 && fairing > 0;
                double ignition = vehicle.MassFrom(k) + (carriesFairing ? fairing : 0);
                double thrustToWeight = stage.VacuumThrust / (ignition * g0);
                secondStageThrustToWeight = k == 1 ? thrustToWeight : secondStageThrustToWeight;
                if (run.WeakestUpperStage < 0 || thrustToWeight < run.WeakestThrustToWeight)
                {
                    run.WeakestUpperStage = k;
                    run.WeakestThrustToWeight = thrustToWeight;
                }

                exhaust = g0 * stage.VacuumIsp;
                double step = stage.Propellant / s.BurnSteps;
                double burnt = 0, deltaV = 0, hold = 0;
                mass = ignition;
                for (int i = 0; i < s.BurnSteps; i++)
                {
                    if (carriesFairing && burnt >= s.FairingCarriedShare * stage.Propellant)
                    {
                        mass -= fairing;
                        carriesFairing = false;
                    }

                    double stepDeltaV = exhaust * System.Math.Log(mass / (mass - step));
                    deltaV += stepDeltaV;
                    if (!reached)
                    {
                        // The share of the thrust that holds altitude: gravity not yet cancelled by the speed, over the acceleration.
                        double acceleration = stage.VacuumThrust / (mass - 0.5 * step);
                        double ratio = speed / ascent.OrbitSpeed;
                        double up = System.Math.Min(1.0, s.HoldAltitudeShare * ascent.OrbitGravity * System.Math.Max(0.0, 1 - ratio * ratio) / acceleration);
                        double gain = stepDeltaV * System.Math.Sqrt(1 - up * up);
                        if (speed + gain >= ascent.OrbitSpeed)
                        {
                            reached = true;
                            hold += gain > 0 ? (ascent.OrbitSpeed - speed) / gain * (stepDeltaV - gain) : 0;
                        }
                        else
                        {
                            speed += gain;
                            hold += stepDeltaV - gain;
                        }
                    }

                    mass -= step;
                    burnt += step;
                }

                if (carriesFairing)
                {
                    mass -= fairing;
                }

                run.Stages.Add(new SheetStageEstimate(ignition, mass, deltaV, thrustToWeight, s.HoldLossFactor * hold));
                run.DeltaV += deltaV;
                holdSum += hold;
            }

            double inverse = 1 / MathD.Clamp(run.LiftOffThrustToWeight, s.MinimumThrustToWeight, s.MaximumThrustToWeight);
            double loss = s.LossOffset + s.LossPerInverseThrustToWeight * inverse + s.LossPerInverseThrustToWeightSquared * inverse * inverse
                          + s.HoldLossFactor * holdSum
                          + s.LossPerStagingSpeed * MathD.Clamp(boosterDeltaV, s.MinimumStagingDeltaV, s.MaximumStagingDeltaV)
                          + s.LossPerInverseSecondStageThrustToWeight
                          / MathD.Clamp(secondStageThrustToWeight, s.MinimumSecondStageThrustToWeight, s.MaximumSecondStageThrustToWeight);
            run.Reserve = run.DeltaV - ascent.Ideal - loss;
            return run;
        }

        /// <summary>
        /// The one lift-off rule (<see cref="LiftOffThrustToWeight"/>; gate-4 S1) on the statement's figures: the booster is the first
        /// stage in firing order, its thrust the engines' at standard sea-level pressure (<see cref="SheetStageMass.SeaLevelThrust"/>),
        /// the mass it lifts everything on the pad, under the gravity at the body's reference radius. A proof reads the same rule off
        /// the built vehicle at the pad's own pressure and radius (<c>Proving.LaunchFacts</c>): the two agree within 0.1 % (tested).
        /// </summary>
        static double LiftOff(SheetStageMass booster, double liftOffMass, double padGravity)
        {
            var first = new StageSummary(0, string.Empty, false, 1.0, 0.0, 0.0, 0.0, StageEngineCondition.Ready, -1,
                thrust: booster.SeaLevelThrust, massAtIgnition: liftOffMass);
            return LiftOffThrustToWeight.Of(new[] { first }, 1, padGravity);
        }

        static double Tens(double value) => 10 * System.Math.Round(value / 10);

        static string Number(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
    }
}

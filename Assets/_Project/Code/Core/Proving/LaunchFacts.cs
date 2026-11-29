using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Headless;
using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Proving
{
    /// <summary>
    /// A vehicle's stages on the pad, as a proof quotes them (immutable, SI): the lift-off thrust-to-weight (the hall's rule,
    /// <see cref="Vehicles.LiftOffThrustToWeight"/>, on the pad's own pressure and gravity μ/r²), each ascent stage's ignition
    /// thrust-to-weight in firing order (vacuum thrust over the stage's mass at ignition × g₀, from the stage stack) and the last ascent
    /// stage's masses at ignition and burnout and exhaust velocity (the payload search's rocket equation); and the pad's latitude and eastward
    /// speed (the launch azimuth for an inclination).
    /// </summary>
    public sealed class LaunchFacts
    {
        readonly double[] _stageThrustToWeight;

        LaunchFacts(double liftOff, double[] stages, double upperIgnition, double upperBurnout, double upperExhaust, double latitude, double padEastSpeed,
            double mu, double radius)
        {
            BodyGravitationalParameter = mu;
            BodyRadius = radius;
            Latitude = latitude;
            PadEastSpeed = padEastSpeed;
            LiftOffThrustToWeight = liftOff;
            _stageThrustToWeight = stages;
            UpperStageIgnitionMass = upperIgnition;
            UpperStageBurnoutMass = upperBurnout;
            UpperStageExhaustVelocity = upperExhaust;
        }

        public double LiftOffThrustToWeight { get; }

        /// <summary>The pad's latitude, rad.</summary>
        public double Latitude { get; }

        /// <summary>The pad's speed with the body's rotation (eastward), m/s.</summary>
        public double PadEastSpeed { get; }

        /// <summary>The site body's μ, m³/s², and reference radius, m (a target orbit's speed).</summary>
        public double BodyGravitationalParameter { get; }

        public double BodyRadius { get; }

        /// <summary>The circular speed at <paramref name="altitude"/> over the site body, m/s.</summary>
        public double CircularSpeed(double altitude) => System.Math.Sqrt(BodyGravitationalParameter / (BodyRadius + altitude));

        /// <summary>The ascent's propulsive stages (up to the payload marker).</summary>
        public int StageCount => _stageThrustToWeight.Length;

        /// <summary>Stage <paramref name="stage"/>'s (0 = the first) vacuum thrust over its weight at ignition, g₀.</summary>
        public double StageThrustToWeight(int stage) => _stageThrustToWeight[stage];

        public double UpperStageIgnitionMass { get; }
        public double UpperStageBurnoutMass { get; }
        public double UpperStageExhaustVelocity { get; }

        /// <summary>
        /// The last ascent stage's whole Δv, m/s: v_e ln(m_i / m_b) — its one home (gate-4 S6): a reserve as a share of the stage is a
        /// speed over this. 0 when the stage holds no propellant.
        /// </summary>
        public double UpperStageDeltaV => UpperStageBurnoutMass > 0 && UpperStageIgnitionMass > UpperStageBurnoutMass
            ? UpperStageExhaustVelocity * System.Math.Log(UpperStageIgnitionMass / UpperStageBurnoutMass)
            : 0;

        /// <summary>The weakest stage after the first: its index (−1 for a single stage) and thrust-to-weight at ignition.</summary>
        public int WeakestUpperStage(out double thrustToWeight)
        {
            int weakest = -1;
            thrustToWeight = double.NaN;
            for (int k = 1; k < _stageThrustToWeight.Length; k++)
            {
                if (weakest < 0 || _stageThrustToWeight[k] < thrustToWeight)
                {
                    weakest = k;
                    thrustToWeight = _stageThrustToWeight[k];
                }
            }

            return weakest;
        }

        /// <summary>The facts of <paramref name="vehicle"/> standing on <paramref name="site"/>'s pad in <paramref name="world"/> (before it has stepped).</summary>
        public static LaunchFacts Read(IFlightWorld world, VehicleState vehicle, ILaunchSite site)
        {
            var stages = new StageSummary[8];
            int count = StageBuffer.Fill(world.Stages, vehicle.Id, ref stages);
            var twr = new List<double>();
            double ignition = double.NaN, burnout = double.NaN, exhaust = double.NaN;
            for (int k = 0; k < count; k++)
            {
                StageSummary stage = stages[k];
                if (!(stage.Thrust > 0) || !(stage.MassFlow > 0) || (!stage.Burning && stage.Activation > vehicle.AscentStageLimit))
                {
                    continue;
                }

                twr.Add(stage.Thrust / (stage.MassAtIgnition * PhysicalConstants.StandardGravity));
                ignition = stage.MassAtIgnition;
                burnout = stage.MassAtBurnout;
                exhaust = stage.ExhaustVelocity;
            }

            CelestialBodyDefinition body = world.Catalog.Get(site.Body);
            return new LaunchFacts(LiftOff(world, vehicle, body, ref stages), twr.ToArray(), ignition, burnout, exhaust, site.Location.Latitude,
                world.Frames.RotationVelocityAt(vehicle.ReferenceBody, vehicle.Position).Magnitude, body.GravitationalParameter, body.Radius);
        }

        /// <summary>
        /// The one lift-off rule (<see cref="Vehicles.LiftOffThrustToWeight"/>) on the pad's own conditions: the stage stack with every stage at the
        /// ambient pressure where the vehicle stands, under the gravity there (μ/r²).
        /// </summary>
        static double LiftOff(IFlightWorld world, VehicleState vehicle, CelestialBodyDefinition body, ref StageSummary[] stages)
        {
            double r = vehicle.Position.Magnitude;
            double pressure = world.Ambient.PressureAt(vehicle.ReferenceBody, vehicle.Position, world.Universe.Time);
            int count = StageBuffer.Fill(world.Stages, vehicle, new PadAmbient(pressure), ref stages);
            return Vehicles.LiftOffThrustToWeight.Of(stages, count, body.GravitationalParameter / (r * r));
        }

        /// <summary>Every stage at the pad's pressure (the lift-off rule's input).</summary>
        sealed class PadAmbient : IStageAmbient
        {
            readonly double _pressure;

            public PadAmbient(double pressure) => _pressure = pressure;

            public double PressureFor(int activation) => _pressure;
        }
    }

    /// <summary>Reads a vehicle's <see cref="LaunchFacts"/> on a pad without flying it (a world built, the vehicle placed, no step taken).</summary>
    public interface IPadReadout
    {
        LaunchFacts Read(FlightVehicle vehicle, ILaunchSite site);
    }

    /// <inheritdoc cref="IPadReadout"/>
    public sealed class PadReadout : IPadReadout
    {
        readonly IHeadlessWorldFactory _worlds;

        public PadReadout(IHeadlessWorldFactory worlds)
        {
            _worlds = worlds;
        }

        public LaunchFacts Read(FlightVehicle vehicle, ILaunchSite site)
        {
            IFlightWorld world = _worlds.Create(vehicle.Parts, NullStepProbe.Instance, new Simulation.NullSimulationEventSink());
            VehicleState state = world.Factory.Create(vehicle.Blueprint, world.Pads.OnPad(vehicle.Blueprint, site, world.Universe.Time));
            return LaunchFacts.Read(world, state, site);
        }
    }
}

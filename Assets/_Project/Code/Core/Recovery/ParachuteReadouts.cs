using Spatium.Core.Aerodynamics;
using Spatium.Core.Atmosphere;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Recovery
{
    /// <summary>
    /// The reference <see cref="IParachuteReadouts"/>. The envelope's time to inside (<see cref="ParachuteEnvelope.TimeToInside"/>) uses
    /// the present rates: ḣ = v·r̂; V̇ = (a_sensed + g)·v̂_air; Ṁ ≈ V̇/a (the speed of sound's own change neglected); q̇ = q·ḣ·d ln ρ/dh
    /// + ρ·V·V̇, with d ln ρ/dh by a central difference of the atmosphere over ±<see cref="DensitySlopeStep"/>.
    /// </summary>
    public sealed class ParachuteReadouts : IParachuteReadouts
    {
        /// <summary>Half-width of the density-gradient difference, m.</summary>
        public const double DensitySlopeStep = 50.0;

        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IFlightConditions _conditions;
        readonly IAtmosphereModel _atmosphere;
        readonly IMassProperties _mass;
        ParachuteSet[] _sets = new ParachuteSet[4];

        public ParachuteReadouts(UniverseState universe, IPartCatalog parts, IFlightConditions conditions, IAtmosphereModel atmosphere, IMassProperties mass)
        {
            _universe = universe;
            _parts = parts;
            _conditions = conditions;
            _atmosphere = atmosphere;
            _mass = mass;
        }

        public double TimeToGround(VehicleId id, double height)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return double.NaN;
            }

            int count = ParachuteSets.Collect(vehicle, _parts, ref _sets);
            double dragArea = 0;
            for (int i = 0; i < count; i++)
            {
                // The full canopy's area: a reefed stage is disreefed within seconds of a descent lasting minutes.
                dragArea += _sets[i].State.IsOut ? _sets[i].Definition.FullDragArea : 0.0;
            }

            if (!(dragArea > 0))
            {
                return double.NaN;
            }

            FlightConditions flight = _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            if (!flight.Air.HasAir)
            {
                return double.NaN;
            }

            double ground = _atmosphere.At(vehicle.ReferenceBody, flight.Altitude - System.Math.Max(0.0, height)).Density;
            return ParachuteDescent.TimeToGround(height, _mass.Get(vehicle).Mass, vehicle.Forces.GravityAcceleration.Magnitude, dragArea,
                flight.Air.Density, ground);
        }

        public bool AnyOut(VehicleId id)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return false;
            }

            int count = ParachuteSets.Collect(vehicle, _parts, ref _sets);
            for (int i = 0; i < count; i++)
            {
                if (_sets[i].State.State != ParachuteCanopyState.Packed)
                {
                    return true;
                }
            }

            return false;
        }

        public int Read(VehicleId id, ParachuteSetReadout[] into, out bool armed)
        {
            armed = false;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle))
            {
                return 0;
            }

            armed = vehicle.Recovery.Armed;
            int count = ParachuteSets.Collect(vehicle, _parts, ref _sets);
            if (count == 0)
            {
                return 0;
            }

            FlightConditions flight = _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude);
            double verticalSpeed = Vector3d.Dot(vehicle.Velocity, vehicle.Position.Normalized);
            double speedRate = 0, dynamicPressureRate = 0, machRate = 0;
            if (flight.Air.HasAir && flight.AirSpeed > 0)
            {
                Vector3d along = flight.AirVelocity / flight.AirSpeed;
                speedRate = Vector3d.Dot(vehicle.ProperAcceleration + vehicle.Forces.GravityAcceleration, along);
                double below = _atmosphere.At(vehicle.ReferenceBody, flight.Altitude - DensitySlopeStep).Density;
                double above = _atmosphere.At(vehicle.ReferenceBody, flight.Altitude + DensitySlopeStep).Density;
                double slope = below > 0 && above > 0 ? System.Math.Log(above / below) / (2 * DensitySlopeStep) : 0;
                dynamicPressureRate = flight.DynamicPressure * verticalSpeed * slope + flight.Air.Density * flight.AirSpeed * speedRate;
                machRate = flight.Air.SpeedOfSound > 0 ? speedRate / flight.Air.SpeedOfSound : 0;
            }

            double time = _universe.Time;
            for (int k = 0; k < count && k < into.Length; k++)
            {
                ParachuteModuleDefinition definition = _sets[k].Definition;
                ParachuteModuleState state = _sets[k].State;
                double fillLeft = state.IsOut ? System.Math.Max(0, state.StageStart + state.StageFillTime - time) : 0;
                into[k] = new ParachuteSetReadout(definition.Name, definition.Order, state.State, definition.Canopies, state.Load, fillLeft,
                    definition.Limits, definition.AutoDeployAltitude, ParachuteEnvelope.FirstViolation(definition.Limits, in flight),
                    ParachuteEnvelope.TimeToInside(definition.Limits, in flight, verticalSpeed, dynamicPressureRate, machRate),
                    new ParachuteSetShape(vehicle.Parts[_sets[k].PartIndex].InstanceId, definition.AttachPoint, definition.NominalDiameter, state.DragArea,
                        definition.FullDragArea, state.DeployDynamicPressure));
            }

            return count;
        }
    }
}

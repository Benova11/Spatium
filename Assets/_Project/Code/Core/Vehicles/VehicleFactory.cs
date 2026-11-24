using System;
using Spatium.Core.Math;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Builds <see cref="VehicleState"/>s from blueprints into the universe (parts, module states and assembly settings by
    /// <see cref="BlueprintAssembly"/>, then placed, given an id and announced).
    /// </summary>
    public sealed class VehicleFactory : IVehicleFactory
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IMassPropertiesRecorder _mass;
        readonly ISimulationEventSink _events;

        public VehicleFactory(UniverseState universe, IPartCatalog parts, IMassPropertiesRecorder mass, ISimulationEventSink events)
        {
            _universe = universe;
            _parts = parts;
            _mass = mass;
            _events = events;
        }

        public VehicleState Create(VehicleBlueprint blueprint, in VehiclePlacement placement)
        {
            if (blueprint == null) throw new ArgumentNullException(nameof(blueprint));
            VehicleState vehicle = BlueprintAssembly.Build(blueprint, _parts);
            vehicle.ReferenceBody = placement.ReferenceBody;
            vehicle.Attitude = placement.Attitude.Normalized;
            vehicle.AngularVelocity = placement.AngularVelocity;
            vehicle.Situation = placement.Situation;

            // The placement gives the vehicle-frame origin; the state is the centre of mass (recorded as built).
            Vector3d com = _mass.Record(vehicle).CentreOfMass;
            Vector3d comOffset = vehicle.Attitude.Rotate(com);
            Vector3d omegaInertial = vehicle.Attitude.Rotate(placement.AngularVelocity);
            vehicle.Position = placement.State.Position + comOffset;
            vehicle.Velocity = placement.State.Velocity + Vector3d.Cross(omegaInertial, comOffset);
            vehicle.PreviousReferencePosition = placement.State.Position;
            vehicle.PreviousAttitude = vehicle.Attitude;
            vehicle.Id = _universe.AllocateVehicleId();
            _universe.Vehicles.Add(vehicle);
            if (_universe.ActiveVehicleId.IsNone)
            {
                _universe.ActiveVehicleId = vehicle.Id;
            }

            _events.Publish(new VehicleCreated(_universe.Time, vehicle.Id, VehicleId.None));
            return vehicle;
        }
    }
}

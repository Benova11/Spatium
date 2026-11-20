using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Vehicles
{
    /// <summary>Where a new vehicle starts. <see cref="State"/> is the vehicle-frame origin (not the centre of mass), BCI.</summary>
    public readonly struct VehiclePlacement
    {
        public VehiclePlacement(BodyId referenceBody, StateVector state, QuaternionD attitude, Vector3d angularVelocity, Situation situation)
        {
            ReferenceBody = referenceBody;
            State = state;
            Attitude = attitude;
            AngularVelocity = angularVelocity;
            Situation = situation;
        }

        public BodyId ReferenceBody { get; }

        /// <summary>Position and velocity of the vehicle-frame origin, BCI.</summary>
        public StateVector State { get; }

        /// <summary>Vehicle → inertial rotation.</summary>
        public QuaternionD Attitude { get; }

        /// <summary>Angular velocity, rad/s, vehicle frame.</summary>
        public Vector3d AngularVelocity { get; }

        public Situation Situation { get; }
    }
}

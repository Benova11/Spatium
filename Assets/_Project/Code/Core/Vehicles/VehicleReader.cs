using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The read-only view of one <see cref="VehicleState"/>. Plain fields are passed through; mass-derived figures (mass,
    /// centre of mass, inertia, reference position) are served by <see cref="IMassProperties"/>, which recomputes a stale
    /// cache — so a vehicle just built, separated or loaded from its saved fields reads correctly before any step.
    /// </summary>
    public sealed class VehicleReader : IVehicleReader
    {
        readonly IMassProperties _mass;

        public VehicleReader(VehicleState vehicle, IMassProperties mass)
        {
            Vehicle = vehicle;
            _mass = mass;
        }

        /// <summary>The state this reader views.</summary>
        public VehicleState Vehicle { get; }

        public VehicleId Id => Vehicle.Id;
        public string Name => Vehicle.Name;
        public BodyId ReferenceBody => Vehicle.ReferenceBody;
        public Vector3d Position => Vehicle.Position;
        public Vector3d Velocity => Vehicle.Velocity;
        public StateVector State => Vehicle.State;
        public Vector3d ReferencePosition => Vehicle.ReferencePositionFor(_mass.Get(Vehicle));
        public Vector3d PreviousReferencePosition => Vehicle.PreviousReferencePosition;
        public QuaternionD Attitude => Vehicle.Attitude;
        public QuaternionD PreviousAttitude => Vehicle.PreviousAttitude;
        public Vector3d AngularVelocity => Vehicle.AngularVelocity;
        public Situation Situation => Vehicle.Situation;
        public double Mass => _mass.Get(Vehicle).Mass;
        public Vector3d CentreOfMass => _mass.Get(Vehicle).CentreOfMass;
        public Matrix3d Inertia => _mass.Get(Vehicle).Inertia;
        public double Throttle => Vehicle.Commands.Throttle;
        public int CurrentStage => Vehicle.CurrentStage;
        public int LastStageRequestCount => Vehicle.Commands.LastStageRequestCount;
        public int StageCount => Vehicle.Stages.Count;
        public Vector3d ProperAcceleration => Vehicle.ProperAcceleration;
        public Vector3d SensedDeltaV => Vehicle.SensedDeltaV;

        public Planning.NodeBurnRecord BurnRecord => Vehicle.BurnRecord;
        public int AscentStageLimit => Vehicle.AscentStageLimit;
        public Flight.IFlightProgramReader Program => Vehicle.Program;
        public Vector3d GravityAcceleration => Vehicle.Forces.GravityAcceleration;
        public DynamicPressurePeak MaxDynamicPressure => Vehicle.MaxDynamicPressure;
        public int StructuralBreaks => Vehicle.StructuralBreaks;
        public IReadOnlyList<IPartReader> Parts => Vehicle.Parts;
    }
}

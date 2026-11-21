using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Read-only view of a vehicle for views, UI and the engine side. Derived figures (TWR, Δv, burn time) come from
    /// <see cref="IVehicleTelemetry"/>, never computed by a consumer.
    /// </summary>
    public interface IVehicleReader
    {
        VehicleId Id { get; }
        string Name { get; }

        /// <summary>The body whose BCI frame the state is in.</summary>
        BodyId ReferenceBody { get; }

        /// <summary>Centre-of-mass position, m, BCI.</summary>
        Vector3d Position { get; }

        /// <summary>Centre-of-mass velocity, m/s, BCI.</summary>
        Vector3d Velocity { get; }

        /// <summary>Centre-of-mass state vector, BCI.</summary>
        StateVector State { get; }

        /// <summary>Position of the vehicle-frame origin (where part placements are measured from), m, BCI.</summary>
        Vector3d ReferencePosition { get; }

        /// <summary><see cref="ReferencePosition"/> at the start of the last step (render interpolation).</summary>
        Vector3d PreviousReferencePosition { get; }

        /// <summary>Vehicle → inertial rotation.</summary>
        QuaternionD Attitude { get; }

        /// <summary><see cref="Attitude"/> at the start of the last step (render interpolation).</summary>
        QuaternionD PreviousAttitude { get; }

        /// <summary>Angular velocity, rad/s, vehicle frame.</summary>
        Vector3d AngularVelocity { get; }

        Situation Situation { get; }

        /// <summary>Total mass, kg.</summary>
        double Mass { get; }

        /// <summary>Centre of mass, m, vehicle frame.</summary>
        Vector3d CentreOfMass { get; }

        /// <summary>Inertia tensor about the centre of mass, kg·m², vehicle frame.</summary>
        Matrix3d Inertia { get; }

        /// <summary>Commanded throttle, 0..1.</summary>
        double Throttle { get; }

        /// <summary>Index of the next stage to activate (= stages activated so far).</summary>
        int CurrentStage { get; }

        /// <summary>
        /// The stage-request count the vehicle has consumed (ControlInput.StageRequestCount): a controller
        /// asks for one more stage by sending this + 1. Counts successful activations only and carries over to the pieces
        /// of a separation, so a separated vehicle never replays requests.
        /// </summary>
        int LastStageRequestCount { get; }

        int StageCount { get; }

        /// <summary>Non-gravitational acceleration over the last step (what an accelerometer reads), m/s², BCI.</summary>
        Vector3d ProperAcceleration { get; }

        /// <summary>The integral of the proper acceleration so far, m/s, BCI (<see cref="VehicleState.SensedDeltaV"/>).</summary>
        Vector3d SensedDeltaV { get; }

        /// <summary>Where the current node burn began (<see cref="VehicleState.BurnRecord"/>).</summary>
        Planning.NodeBurnRecord BurnRecord { get; }

        /// <summary>The payload marker: the last activation a flight program may fire (<see cref="VehicleState.AscentStageLimit"/>).</summary>
        int AscentStageLimit { get; }

        /// <summary>Gravitational acceleration at the last step's start, m/s², BCI.</summary>
        Vector3d GravityAcceleration { get; }

        /// <summary>Max-Q so far: the highest dynamic pressure the vehicle has flown through, with its time and altitude.</summary>
        DynamicPressurePeak MaxDynamicPressure { get; }

        /// <summary>How many structural breaks have changed the vehicle's part set (<see cref="VehicleState.StructuralBreaks"/>).</summary>
        int StructuralBreaks { get; }

        /// <summary>The flight computer's state on the vehicle (<see cref="VehicleState.Program"/>).</summary>
        Flight.IFlightProgramReader Program { get; }

        /// <summary>The parts, parents before children.</summary>
        IReadOnlyList<IPartReader> Parts { get; }
    }
}

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's mass properties, computed from its parts. A read: <see cref="Get"/> and <see cref="AsBuilt"/> never write the vehicle
    /// (S6 fix-batch gate-4 S1: only the step writes state — the HUD reading a figure must not change the flight or its hash). The step
    /// records the properties its state point is built on through <see cref="IMassPropertiesRecorder"/>.
    /// </summary>
    public interface IMassProperties
    {
        /// <summary>The vehicle's current mass properties: the recorded ones while they are current, else computed (not stored).</summary>
        MassProperties Get(VehicleState vehicle);

        /// <summary>
        /// The properties the vehicle's state vector was last built on (<see cref="IMassPropertiesRecorder.Record"/>): the recorded value even
        /// when stale (propulsion has drained propellant this step but the position is still the step-start centre of mass); computed (not
        /// stored) if none was ever recorded.
        /// </summary>
        MassProperties AsBuilt(VehicleState vehicle);
    }

    /// <summary>
    /// The step's side of <see cref="IMassProperties"/> (S6 fix-batch gate-4 S1): records a vehicle's current mass properties on its state
    /// (<see cref="VehicleState.MassCache"/>) as the ones its state point is built on — what <see cref="IMassProperties.AsBuilt"/> answers
    /// until the next record. Called only where the step builds or re-references the state vector: the propulsion phase at the start of
    /// each step's forces, the state-point recentring (a drain, a separation's pieces), the surface hold and the vehicle factory. Never from a read-out.
    /// </summary>
    public interface IMassPropertiesRecorder : IMassProperties
    {
        /// <summary>Records the current properties if the recorded ones are stale (a no-op while they are current) and returns them.</summary>
        MassProperties Record(VehicleState vehicle);
    }
}

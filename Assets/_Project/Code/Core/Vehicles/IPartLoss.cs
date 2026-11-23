using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Destroys one part of a vehicle in flight (burned up, a shield burned through) through the existing break path: the part's
    /// connections are broken (<see cref="ISeparationService.Break"/>: momentum conserved, the pieces keep flying), and the piece
    /// that is the part alone is destroyed with a cause (<see cref="VehicleDestroyed"/>).
    /// </summary>
    public interface IPartLoss
    {
        /// <summary>
        /// Destroys part <paramref name="partInstanceId"/> of <paramref name="vehicle"/> at <paramref name="time"/>; <paramref name="shieldAngle"/>
        /// the vehicle's heat shield off the airflow then (rad; NaN without one), carried on <see cref="VehicleDestroyed.ShieldAngle"/>.
        /// </summary>
        void Destroy(UniverseState universe, VehicleState vehicle, int partInstanceId, DestructionCause cause, double time, double shieldAngle = double.NaN);
    }
}

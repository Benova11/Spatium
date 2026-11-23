namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// What any one activation of a vehicle does, judged on the vehicle as it stands now — the staging rules look one activation
    /// past the next (<c>Flight.IStagingRules</c>). Allocation-free once warm; main thread (shares <see cref="StageStack"/>'s scratch).
    /// </summary>
    public interface IStageActivations
    {
        /// <summary>
        /// What activation <paramref name="activation"/> of <paramref name="vehicle"/> does: ignites (and the slowest spool of what it
        /// lights), separates (and which propulsive stage it drops, whether an engine there is lit), releases clamps;
        /// <see cref="StageActivation.Index"/> −1 when the vehicle has no such activation left.
        /// </summary>
        StageActivation Describe(VehicleState vehicle, int activation);
    }
}

using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>Activates a vehicle's stages in order.</summary>
    public interface IStagingService
    {
        /// <summary>
        /// Activates the vehicle's next stage: releases its clamps (Prelaunch → Flying once no clamp holds), ignites its
        /// engines, then fires its decouplers (separations). Returns false when no stage is left.
        /// </summary>
        bool ActivateNextStage(UniverseState universe, VehicleState vehicle);

        /// <summary>
        /// Ignites the engines of a later activation <paramref name="activation"/> now, ahead of its turn (a lift-off: the upper stage
        /// lit with the stage below still attached); its turn later re-ignites nothing that is still lit. False when nothing lit.
        /// </summary>
        bool IgniteAhead(UniverseState universe, VehicleState vehicle, int activation);
    }
}

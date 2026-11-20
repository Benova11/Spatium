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
    }
}

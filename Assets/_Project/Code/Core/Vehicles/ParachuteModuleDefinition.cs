namespace Spatium.Core.Vehicles
{
    /// <summary>A parachute (data for the Aerodynamics phase, a later milestone).</summary>
    public sealed class ParachuteModuleDefinition : IPartModuleDefinition
    {
        public ParachuteModuleDefinition(double deployedDragArea, double maxDeploySpeed, double minDeployPressure)
        {
            DeployedDragArea = deployedDragArea;
            MaxDeploySpeed = maxDeploySpeed;
            MinDeployPressure = minDeployPressure;
        }

        /// <summary>Drag coefficient × area when fully deployed, m².</summary>
        public double DeployedDragArea { get; }

        /// <summary>Above this airspeed, m/s, deploying tears the canopy.</summary>
        public double MaxDeploySpeed { get; }

        /// <summary>Below this ambient pressure, Pa, the canopy does not open.</summary>
        public double MinDeployPressure { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}

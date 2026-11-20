namespace Spatium.Core.Vehicles
{
    /// <summary>A landing leg (data for the Contact phase, a later milestone).</summary>
    public sealed class LandingLegModuleDefinition : IPartModuleDefinition
    {
        public LandingLegModuleDefinition(double springStiffness, double damping, double stroke, double footReach)
        {
            SpringStiffness = springStiffness;
            Damping = damping;
            Stroke = stroke;
            FootReach = footReach;
        }

        /// <summary>Suspension stiffness, N/m.</summary>
        public double SpringStiffness { get; }

        /// <summary>Suspension damping, N·s/m.</summary>
        public double Damping { get; }

        /// <summary>Suspension travel, m.</summary>
        public double Stroke { get; }

        /// <summary>Foot distance from the part axis when deployed, m.</summary>
        public double FootReach { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}

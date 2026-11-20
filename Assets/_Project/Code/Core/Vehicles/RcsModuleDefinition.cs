namespace Spatium.Core.Vehicles
{
    /// <summary>A reaction-control thruster block (read by the RCS phase when it lands).</summary>
    public sealed class RcsModuleDefinition : IPartModuleDefinition
    {
        public RcsModuleDefinition(double thrust, double isp, ResourceId propellant)
        {
            Thrust = thrust;
            Isp = isp;
            Propellant = propellant;
        }

        /// <summary>Thrust per nozzle, N.</summary>
        public double Thrust { get; }

        /// <summary>Specific impulse, s.</summary>
        public double Isp { get; }

        public ResourceId Propellant { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}

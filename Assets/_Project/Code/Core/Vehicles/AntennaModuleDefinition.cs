namespace Spatium.Core.Vehicles
{
    /// <summary>An antenna (data for the Comms phase, a later milestone).</summary>
    public sealed class AntennaModuleDefinition : IPartModuleDefinition
    {
        public AntennaModuleDefinition(double range, double power)
        {
            Range = range;
            Power = power;
        }

        /// <summary>Range to a ground station at the reference data rate, m.</summary>
        public double Range { get; }

        /// <summary>Electrical draw while transmitting, W.</summary>
        public double Power { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}

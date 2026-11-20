namespace Spatium.Core.Vehicles
{
    /// <summary>A payload fairing (data for a later milestone: jettison, drag shielding).</summary>
    public sealed class FairingModuleDefinition : IPartModuleDefinition
    {
        public FairingModuleDefinition(double shellMass, double ejectionImpulse)
        {
            ShellMass = shellMass;
            EjectionImpulse = ejectionImpulse;
        }

        /// <summary>Mass of the shell halves shed at jettison, kg (part of the part's dry mass until then).</summary>
        public double ShellMass { get; }

        /// <summary>Impulse pushing each half away at jettison, N·s.</summary>
        public double EjectionImpulse { get; }

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }
}

namespace Spatium.Core.Vehicles
{
    /// <summary>A decoupler: cuts one connection when its stage fires and pushes the halves apart.</summary>
    public sealed class DecouplerModuleDefinition : IPartModuleDefinition
    {
        public DecouplerModuleDefinition(double ejectionImpulse, DecouplerSide staysWith)
        {
            EjectionImpulse = ejectionImpulse;
            StaysWith = staysWith;
        }

        /// <summary>Impulse, N·s, applied equal and opposite to the two halves along the connection axis.</summary>
        public double EjectionImpulse { get; }

        /// <summary>The side the decoupler part stays with.</summary>
        public DecouplerSide StaysWith { get; }

        public IPartModuleState CreateState() => new DecouplerModuleState();
    }
}

namespace Spatium.Core.Vehicles
{
    /// <summary>A tank of one resource. A part may carry several (e.g. a common-bulkhead LOX/RP-1 tank). Starts full.</summary>
    public sealed class TankModuleDefinition : IPartModuleDefinition
    {
        /// <summary>
        /// Ullage pressure of a launcher's propellant tank, Pa (2.5 bar: the 2–3.5 bar band of pump-fed stages; uncertain).
        /// The one home of the default.
        /// </summary>
        public const double DefaultUllagePressure = 2.5e5;

        public TankModuleDefinition(ResourceId resource, double capacity, double ullagePressure = DefaultUllagePressure)
        {
            Resource = resource;
            Capacity = capacity;
            UllagePressure = System.Math.Max(0, ullagePressure);
        }

        public ResourceId Resource { get; }

        /// <summary>Capacity, kg.</summary>
        public double Capacity { get; }

        /// <summary>
        /// Gauge pressure the tank is held at, Pa (0: unpressurised). It stiffens the part's barrel against buckling and
        /// preloads it in tension (<c>StructuralLimitRules</c>); held for the whole flight (no depressurisation is modelled).
        /// </summary>
        public double UllagePressure { get; }

        public IPartModuleState CreateState() => new TankModuleState(Capacity);
    }
}

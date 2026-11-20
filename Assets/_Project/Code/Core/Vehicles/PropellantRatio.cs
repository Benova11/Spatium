namespace Spatium.Core.Vehicles
{
    /// <summary>One propellant of an engine's mixture: its share of the total mass flow (the shares sum to 1).</summary>
    public readonly struct PropellantRatio
    {
        public PropellantRatio(ResourceId resource, double massFraction)
        {
            Resource = resource;
            MassFraction = massFraction;
        }

        public ResourceId Resource { get; }

        /// <summary>Fraction of the engine's mass flow drawn from this resource, 0..1.</summary>
        public double MassFraction { get; }
    }
}

namespace Spatium.Core.Vehicles
{
    /// <summary>A tank fill setting: the fraction 0..1 of a part's capacity of one resource that is loaded.</summary>
    public readonly struct ResourceFill
    {
        public ResourceFill(ResourceId resource, double fraction)
        {
            Resource = resource;
            Fraction = fraction;
        }

        public ResourceId Resource { get; }
        /// <summary>Loaded fraction of the part's capacity of <see cref="Resource"/>, 0..1.</summary>
        public double Fraction { get; }
    }
}

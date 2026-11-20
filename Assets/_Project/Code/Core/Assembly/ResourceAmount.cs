using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>A mass of one resource, kg.</summary>
    public readonly struct ResourceAmount
    {
        public ResourceAmount(ResourceId resource, double mass)
        {
            Resource = resource;
            Mass = mass;
        }

        public ResourceId Resource { get; }
        public double Mass { get; }
    }
}

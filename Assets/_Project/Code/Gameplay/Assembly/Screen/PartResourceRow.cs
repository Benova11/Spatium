using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>One resource a part holds (UX §10 Resources): its id, capacity and the loaded fraction, SI.</summary>
    public readonly struct PartResourceRow
    {
        public PartResourceRow(ResourceId resource, double capacity, double fill)
        {
            Resource = resource;
            Capacity = capacity;
            Fill = fill;
        }

        public ResourceId Resource { get; }

        /// <summary>kg.</summary>
        public double Capacity { get; }

        /// <summary>Loaded fraction, 0..1.</summary>
        public double Fill { get; }

        /// <summary>Loaded mass, kg.</summary>
        public double Mass => Capacity * Fill;
    }
}

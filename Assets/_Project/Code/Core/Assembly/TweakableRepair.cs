using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A tweakable value that was out of range and was replaced (a hand-edited or damaged craft file): which part, which value
    /// (a fill names its resource; the thrust limit has none), what was recorded and what is used.
    /// </summary>
    public readonly struct TweakableRepair
    {
        public TweakableRepair(int instanceId, ResourceId resource, double recorded, double applied)
        {
            InstanceId = instanceId;
            Resource = resource;
            Recorded = recorded;
            Applied = applied;
        }

        public int InstanceId { get; }
        /// <summary>The fill's resource; default for the thrust limit.</summary>
        public ResourceId Resource { get; }
        /// <summary>The value as recorded (may be NaN or infinite).</summary>
        public double Recorded { get; }
        /// <summary>The value used instead (NaN when the fill was dropped: the part has no such tank).</summary>
        public double Applied { get; }
        public bool IsThrustLimit => Resource.Equals(default(ResourceId));
    }
}

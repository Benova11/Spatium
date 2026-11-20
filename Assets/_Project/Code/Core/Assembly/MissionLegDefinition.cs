namespace Spatium.Core.Assembly
{
    /// <summary>One leg of a mission target's Δv budget (immutable data): a stable id, a display name and its Δv, m/s.</summary>
    public sealed class MissionLegDefinition
    {
        public MissionLegDefinition(string id, string name, double deltaV)
        {
            Id = id;
            Name = name;
            DeltaV = deltaV;
        }

        public string Id { get; }
        public string Name { get; }
        /// <summary>Vacuum-equivalent Δv the leg needs, including typical losses, m/s (0 for an aerodynamic leg).</summary>
        public double DeltaV { get; }
    }
}

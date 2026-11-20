using System;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// What the assembly hall opens with, passed through the game flow as plain data (immutable): a new design, a design
    /// (the immutable <see cref="VehicleDesign"/> value itself is the snapshot), or a copy of a blueprint. The hall's open
    /// command is the one place that reads <see cref="Kind"/>.
    /// </summary>
    public sealed class AssemblyRequest
    {
        AssemblyRequest(AssemblyOpenKind kind, VehicleDesign design, VehicleBlueprint blueprint, string name)
        {
            Kind = kind;
            Design = design;
            Blueprint = blueprint;
            Name = name ?? string.Empty;
        }

        /// <summary>What to open.</summary>
        public AssemblyOpenKind Kind { get; }

        /// <summary>The design to open (<see cref="AssemblyOpenKind.Design"/>; null otherwise).</summary>
        public VehicleDesign Design { get; }

        /// <summary>The blueprint to open a copy of (<see cref="AssemblyOpenKind.BlueprintCopy"/>; null otherwise).</summary>
        public VehicleBlueprint Blueprint { get; }

        /// <summary>The name the opened design gets (the copy's name, or the new design's); empty when the design keeps its own.</summary>
        public string Name { get; }

        /// <summary>An empty hall with a new design called <paramref name="name"/>.</summary>
        public static AssemblyRequest NewDesign(string name) => new AssemblyRequest(AssemblyOpenKind.NewDesign, null, null, name);

        /// <summary>The hall with <paramref name="design"/> as it is.</summary>
        public static AssemblyRequest Open(VehicleDesign design) =>
            new AssemblyRequest(AssemblyOpenKind.Design, design ?? throw new ArgumentNullException(nameof(design)), null, null);

        /// <summary>The hall with a copy of <paramref name="blueprint"/> called <paramref name="name"/> (e.g. <c>LV-1 copy</c>).</summary>
        public static AssemblyRequest OpenCopyOf(VehicleBlueprint blueprint, string name) =>
            new AssemblyRequest(AssemblyOpenKind.BlueprintCopy, null, blueprint ?? throw new ArgumentNullException(nameof(blueprint)), name);
    }
}

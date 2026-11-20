namespace Spatium.Gameplay.Flow
{
    /// <summary>What the assembly hall opens with (see <see cref="AssemblyRequest"/>).</summary>
    public enum AssemblyOpenKind
    {
        /// <summary>An empty hall: a new, untitled design.</summary>
        NewDesign = 0,

        /// <summary>A design as it was (the last edited one, or the "as launched" snapshot on a revert).</summary>
        Design = 1,

        /// <summary>A copy of a blueprint (a stock vehicle, or the vehicle of a stock flight on a revert).</summary>
        BlueprintCopy = 2,
    }
}

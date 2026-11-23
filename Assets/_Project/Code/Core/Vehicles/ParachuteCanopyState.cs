namespace Spatium.Core.Vehicles
{
    /// <summary>Where a parachute set is in its life (UX §10.1: packed, filling/reefed, full, torn, cut).</summary>
    public enum ParachuteCanopyState
    {
        /// <summary>In its bay.</summary>
        Packed,

        /// <summary>Out and filling, or held at its reefed area.</summary>
        Reefed,

        /// <summary>Disreefed: filling to or at its full area.</summary>
        Full,

        /// <summary>Torn by over-pressure (deployed or flown above its q or Mach limit): no drag.</summary>
        Torn,

        /// <summary>Released (a later set deployed, or on splashdown): no drag.</summary>
        Cut,
    }
}

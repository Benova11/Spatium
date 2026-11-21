namespace Spatium.Core.Planning
{
    /// <summary>Where a return meets its body's entry corridor (<see cref="Bodies.EntryCorridor"/>; brief §C, §F).</summary>
    public enum EntryCorridorFit
    {
        /// <summary>No return into an atmosphere (no return, airless, or the perigee stays above the atmosphere).</summary>
        None = 0,

        /// <summary>γ at the entry interface within [steep, shallow]: the free return.</summary>
        InCorridor = 1,

        /// <summary>Steeper than the corridor (undershoot: overload or impact).</summary>
        TooSteep = 2,

        /// <summary>Shallower than the corridor, or the perigee inside the atmosphere but above the interface (overshoot: skip-out).</summary>
        TooShallow = 3,
    }
}

namespace Spatium.Gameplay.Map
{
    /// <summary>What a map marker marks (flight-HUD UX §3.3, planning UX §3.3, §8).</summary>
    public enum MapMarkerKind
    {
        Vehicle,
        Body,
        Apoapsis,
        Periapsis,

        /// <summary>A patch point: the path changes reference body (<c>SOI Moon</c> / <c>SOI exit Moon</c>).</summary>
        ReferenceChange,
        Impact,

        /// <summary>A manoeuvre node (open square + crosshair).</summary>
        Node,

        /// <summary>Closest approach to the target on a path with no encounter (open diamond, <c>CA 1 812 km</c>).</summary>
        ClosestApproach,

        /// <summary>The relative ascending node to the target's plane (<c>REL AN</c>).</summary>
        AscendingNode,

        /// <summary>The relative descending node (<c>REL DN</c>).</summary>
        DescendingNode,

        /// <summary>The target as it will be at SOI entry or closest approach (<c>Moon at SOI entry, 2d 14h</c>).</summary>
        TargetGhost,

        /// <summary>The hovered point on a path (ghost dot; the hover card reads it).</summary>
        Hover,

        /// <summary>A reference-grid ring's distance label.</summary>
        GridRing,

        /// <summary>The target landing site on its body (planning UX §7.3). Value: the site's range from the vehicle, m.</summary>
        Site,
    }
}

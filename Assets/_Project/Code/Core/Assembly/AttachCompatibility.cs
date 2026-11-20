namespace Spatium.Core.Assembly
{
    /// <summary>Whether a part can attach at a node, and why not (the UX ghost's <c>compatibility</c>; stable values).</summary>
    public enum AttachCompatibility
    {
        Ok = 0,
        /// <summary>The node kinds do not pair (a stack part on an engine position, a radial part on a stack end).</summary>
        WrongKind = 1,
        /// <summary>Stack diameters differ by more than the tolerance: an adapter is needed (<see cref="IAdapterQuery"/>).</summary>
        WrongDiameter = 2,
        /// <summary>The node already holds an attachment of that facing.</summary>
        Occupied = 3,
        /// <summary>The parent node is on the sub-assembly being attached (it would hang from itself).</summary>
        Cycle = 4,
        /// <summary>One of the named nodes does not exist on its part.</summary>
        UnknownNode = 5,
        /// <summary>The part id is not in the catalog, or the parent instance is not in the design.</summary>
        UnknownPart = 6,
    }
}

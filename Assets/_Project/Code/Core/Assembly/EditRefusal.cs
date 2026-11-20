namespace Spatium.Core.Assembly
{
    /// <summary>Why the editor refused an operation (stable values; the UI owns the words).</summary>
    public enum EditRefusal
    {
        None = 0,
        /// <summary>The part id is not in the catalog.</summary>
        UnknownPart = 1,
        /// <summary>The named instance is not in the design.</summary>
        UnknownInstance = 2,
        /// <summary>A named node does not exist on its part.</summary>
        UnknownNode = 3,
        /// <summary>The node already holds an attachment of that facing.</summary>
        NodeOccupied = 4,
        /// <summary>The node kinds do not pair.</summary>
        WrongNodeKind = 5,
        /// <summary>Stack diameters differ: an adapter is needed.</summary>
        DiameterMismatch = 6,
        /// <summary>The target is on the sub-assembly being attached.</summary>
        WouldCreateCycle = 7,
        /// <summary>The vehicle would exceed <see cref="AssemblySettings.PartLimit"/>.</summary>
        PartLimitReached = 8,
        /// <summary>The design already has a root (add the first part only to an empty hall).</summary>
        RootExists = 9,
        /// <summary>Symmetry above ×1 needs a radial node; counts are 1, 2, 3, 4, 6 or 8.</summary>
        InvalidSymmetry = 10,
        /// <summary>A symmetry copy's position is taken.</summary>
        SymmetryPositionOccupied = 11,
        /// <summary>The node is not an engine position, or no position of its ring is free.</summary>
        NoFreeEnginePosition = 12,
        /// <summary>A stage index or move is out of range.</summary>
        InvalidStage = 13,
        /// <summary>A value is out of range (a fill outside 0..1, a thrust limit outside its range, an empty name).</summary>
        InvalidValue = 14,
        /// <summary>The part is not an activatable part (it has nothing to do in a stage).</summary>
        NotStageable = 15,
        /// <summary>The part is already the root.</summary>
        AlreadyRoot = 16,
        /// <summary>The part is not attached (detach needs an attached part).</summary>
        NotAttached = 17,
        /// <summary>Nothing to undo or redo.</summary>
        HistoryEmpty = 18,
        /// <summary>The operation changes nothing.</summary>
        NoChange = 19,
        /// <summary>The part is loose while the vehicle has a root (attach it first; only a connected part can become the root).</summary>
        NotConnected = 20,
    }
}

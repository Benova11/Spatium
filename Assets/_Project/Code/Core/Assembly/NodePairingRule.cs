namespace Spatium.Core.Assembly
{
    /// <summary>
    /// One row of the compatibility table (data, <see cref="NodePairingTable"/>): a part's node of <see cref="OwnKind"/> may
    /// attach to a parent node of <see cref="ParentKind"/>; whether the diameters must match, and whether only parts carrying
    /// an engine may use it (an engine mount's positions).
    /// </summary>
    public readonly struct NodePairingRule
    {
        public NodePairingRule(NodeKind ownKind, NodeKind parentKind, bool diametersMatch, bool enginesOnly)
        {
            OwnKind = ownKind;
            ParentKind = parentKind;
            DiametersMatch = diametersMatch;
            EnginesOnly = enginesOnly;
        }

        public NodeKind OwnKind { get; }
        public NodeKind ParentKind { get; }
        /// <summary>The two nodes' diameters must agree within <see cref="AssemblySettings.DiameterTolerance"/>.</summary>
        public bool DiametersMatch { get; }
        /// <summary>Only a part with an engine module may attach (an engine mount's positions; no diameter check).</summary>
        public bool EnginesOnly { get; }
    }
}

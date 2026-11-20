using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The compatibility rules as data (UX §4.2): which node kinds pair, and with what checks. A pair with no row does not
    /// attach (<see cref="AttachCompatibility.WrongKind"/>).
    /// </summary>
    public sealed class NodePairingTable
    {
        readonly NodePairingRule[] _rules;

        public NodePairingTable(IReadOnlyList<NodePairingRule> rules)
        {
            _rules = new NodePairingRule[rules.Count];
            for (int i = 0; i < rules.Count; i++)
            {
                _rules[i] = rules[i];
            }
        }

        /// <summary>
        /// Stack ↔ stack with matching diameters (end to end, or on a shared plane); radial ↔ radial hard points; an engine's
        /// stack node on an engine position (engines only, any diameter: the mount's positions are sized for its engine class).
        /// </summary>
        public static readonly NodePairingTable Default = new NodePairingTable(new[]
        {
            new NodePairingRule(NodeKind.Stack, NodeKind.Stack, true, false),
            new NodePairingRule(NodeKind.Radial, NodeKind.Radial, false, false),
            new NodePairingRule(NodeKind.Stack, NodeKind.Engine, false, true),
        });

        /// <summary>The rule pairing <paramref name="own"/> with <paramref name="parent"/>, if one exists.</summary>
        public bool TryGet(NodeKind own, NodeKind parent, out NodePairingRule rule)
        {
            for (int i = 0; i < _rules.Length; i++)
            {
                if (_rules[i].OwnKind == own && _rules[i].ParentKind == parent)
                {
                    rule = _rules[i];
                    return true;
                }
            }

            rule = default;
            return false;
        }
    }
}

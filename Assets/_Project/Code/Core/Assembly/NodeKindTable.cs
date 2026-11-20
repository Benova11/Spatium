using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The one table from node id to <see cref="NodeKind"/> (immutable data): the first entry whose prefix starts the id
    /// wins. <see cref="Default"/> follows the art pipeline's node names with the <c>node_</c> prefix stripped by the importer.
    /// </summary>
    public sealed class NodeKindTable
    {
        readonly KeyValuePair<string, NodeKind>[] _entries;

        public NodeKindTable(IReadOnlyList<KeyValuePair<string, NodeKind>> entries)
        {
            _entries = new KeyValuePair<string, NodeKind>[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                _entries[i] = entries[i];
            }
        }

        /// <summary>
        /// <c>stack_</c> → stack, <c>radial</c> → radial (a host's hard point), <c>attach</c> → radial (a radial part's own
        /// mounting face, the art's <c>node_attach</c>: legs, wings, antennas, RCS quads), <c>engine_</c> → engine position.
        /// </summary>
        public static readonly NodeKindTable Default = new NodeKindTable(new[]
        {
            new KeyValuePair<string, NodeKind>("stack_", NodeKind.Stack),
            new KeyValuePair<string, NodeKind>("radial", NodeKind.Radial),
            new KeyValuePair<string, NodeKind>("attach", NodeKind.Radial),
            new KeyValuePair<string, NodeKind>("engine_", NodeKind.Engine),
        });

        /// <summary>The kind of the node called <paramref name="nodeId"/>.</summary>
        public NodeKind KindOf(string nodeId)
        {
            if (nodeId == null)
            {
                return NodeKind.Other;
            }

            for (int i = 0; i < _entries.Length; i++)
            {
                if (nodeId.StartsWith(_entries[i].Key, StringComparison.Ordinal))
                {
                    return _entries[i].Value;
                }
            }

            return NodeKind.Other;
        }

        /// <summary>The kind of <paramref name="node"/>.</summary>
        public NodeKind KindOf(AttachNodeDefinition node) => KindOf(node?.Id);
    }
}

using System;
using System.Collections.Generic;
using Spatium.Core.Prediction;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// One vehicle's flight plan (UX §3): its manoeuvre nodes in time order, an immutable value. Edits produce a new plan
    /// with <see cref="Revision"/> one higher (the cache key consumers compare); node ids come from <see cref="NextNodeId"/>
    /// and are never reused within the plan. Lives in simulation state on <c>VehicleState.FlightPlan</c>, so it survives
    /// focus changes and is saved: a save needs <see cref="Nodes"/> (each node's id, time, frame body and three components),
    /// <see cref="NextNodeId"/> and <see cref="Revision"/>.
    /// </summary>
    public sealed class FlightPlan
    {
        static readonly ManoeuvreNode[] NoNodes = Array.Empty<ManoeuvreNode>();

        readonly ManoeuvreNode[] _nodes;

        /// <summary>The empty plan (no nodes, first id 1, revision 0); also what a save's reader starts from (S6 gate-4 S4).</summary>
        FlightPlan()
            : this(NoNodes, 1, 0)
        {
        }

        /// <summary>A plan from saved fields: <paramref name="nodes"/> are copied and must be in time order with unique ids below <paramref name="nextNodeId"/>.</summary>
        public FlightPlan(IReadOnlyList<ManoeuvreNode> nodes, int nextNodeId, int revision)
        {
            int count = nodes?.Count ?? 0;
            _nodes = count == 0 ? NoNodes : new ManoeuvreNode[count];
            for (int i = 0; i < count; i++)
            {
                ManoeuvreNode node = nodes[i];
                if (i > 0 && node.Time < _nodes[i - 1].Time)
                {
                    throw new ArgumentException("Plan nodes must be in time order.", nameof(nodes));
                }

                if (node.Id <= 0 || node.Id >= nextNodeId)
                {
                    throw new ArgumentException($"Node id {node.Id} is outside [1, {nextNodeId}).", nameof(nodes));
                }

                for (int j = 0; j < i; j++)
                {
                    if (_nodes[j].Id == node.Id)
                    {
                        throw new ArgumentException($"Duplicate node id {node.Id}.", nameof(nodes));
                    }
                }

                _nodes[i] = node;
            }

            NextNodeId = nextNodeId;
            Revision = revision;
        }

        /// <summary>The empty plan (no nodes, first id 1, revision 0).</summary>
        public static FlightPlan Empty { get; } = new FlightPlan();

        /// <summary>The nodes in time order (numbered 1.. in this order by the UI; they renumber on move).</summary>
        public IReadOnlyList<ManoeuvreNode> Nodes => _nodes;

        /// <summary>How many nodes.</summary>
        public int Count => _nodes.Length;

        /// <summary>The id the next added node takes.</summary>
        public int NextNodeId { get; }

        /// <summary>Bumped by every edit (a cheap change check for read models and caches).</summary>
        public int Revision { get; }

        /// <summary>The index (time order) of node <paramref name="id"/>; −1 when absent.</summary>
        public int IndexOf(int id)
        {
            for (int i = 0; i < _nodes.Length; i++)
            {
                if (_nodes[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Node <paramref name="id"/>, if present.</summary>
        public bool TryGet(int id, out ManoeuvreNode node)
        {
            int index = IndexOf(id);
            node = index >= 0 ? _nodes[index] : default;
            return index >= 0;
        }

        /// <summary>A plan with <paramref name="node"/> added under the next id (its own id is ignored), kept in time order.</summary>
        public FlightPlan WithAdded(ManoeuvreNode node, out int id)
        {
            id = NextNodeId;
            var added = new ManoeuvreNode(id, node.Time, node.FrameBody, node.Prograde, node.Normal, node.Radial);
            var nodes = new ManoeuvreNode[_nodes.Length + 1];
            int at = 0;
            while (at < _nodes.Length && _nodes[at].Time <= node.Time)
            {
                nodes[at] = _nodes[at];
                at++;
            }

            nodes[at] = added;
            for (int i = at; i < _nodes.Length; i++)
            {
                nodes[i + 1] = _nodes[i];
            }

            return new FlightPlan(nodes, NextNodeId + 1, Revision + 1);
        }

        /// <summary>A plan with the node of the same id replaced by <paramref name="node"/> (re-sorted by time); this plan when absent.</summary>
        public FlightPlan WithReplaced(ManoeuvreNode node)
        {
            int index = IndexOf(node.Id);
            if (index < 0)
            {
                return this;
            }

            var nodes = (ManoeuvreNode[])_nodes.Clone();
            nodes[index] = node;
            Array.Sort(nodes, (a, b) => a.Time != b.Time ? a.Time.CompareTo(b.Time) : a.Id.CompareTo(b.Id));
            return new FlightPlan(nodes, NextNodeId, Revision + 1);
        }

        /// <summary>A plan without node <paramref name="id"/>; this plan when absent.</summary>
        public FlightPlan WithRemoved(int id)
        {
            int index = IndexOf(id);
            if (index < 0)
            {
                return this;
            }

            var nodes = new ManoeuvreNode[_nodes.Length - 1];
            for (int i = 0, j = 0; i < _nodes.Length; i++)
            {
                if (i != index)
                {
                    nodes[j++] = _nodes[i];
                }
            }

            return new FlightPlan(nodes, NextNodeId, Revision + 1);
        }

        /// <summary>A plan with no nodes (ids keep counting, so a cleared id is never reused).</summary>
        public FlightPlan Cleared() => _nodes.Length == 0 ? this : new FlightPlan(NoNodes, NextNodeId, Revision + 1);
    }
}

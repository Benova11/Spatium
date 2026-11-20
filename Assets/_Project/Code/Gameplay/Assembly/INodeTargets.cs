using System.Collections.Generic;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The free attach nodes of the presented design as snap targets: each node's scene pose and whether what is held fits it
    /// (Core's attachment rules), the snap's choice for a pointer position, and the ghost's pose at a node (Core's geometry).
    /// </summary>
    public interface INodeTargets
    {
        /// <summary>Every free node with its fit for what is held (see <see cref="Refresh"/>).</summary>
        IReadOnlyList<NodeCandidate> Nodes { get; }

        /// <summary>
        /// Recomputes the nodes and their fits when the layout or the held content changed; true when it did. Hold a catalogue
        /// part with <paramref name="heldInstanceId"/> −1, a lifted sub-assembly by its top's instance; nothing with a null part.
        /// </summary>
        bool Refresh(string heldPartId, int heldInstanceId);

        /// <summary>The snap's choice for the pointer at <paramref name="screenPosition"/> (indices into <see cref="Nodes"/>).</summary>
        SnapChoice Choose(Vector2 screenPosition);

        /// <summary>The index of a parent's node in <see cref="Nodes"/>; −1 when it is not a free node.</summary>
        int IndexOf(int parentInstanceId, string parentNodeId);

        /// <summary>Where the held top part sits attached at node <paramref name="index"/> with <paramref name="rollSteps"/>, in the scene.</summary>
        void PlaceGhost(int index, string heldPartId, int rollSteps, out Vector3 position, out Quaternion rotation);
    }
}

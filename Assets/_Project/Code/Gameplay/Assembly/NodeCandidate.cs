using Spatium.Core.Assembly;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// A free attach node in the hall (UX §14 <c>nodes[]</c>): which part and node, where it is in the scene, and — while a part
    /// is held — whether the held part fits it and by which of its own nodes (Core's attachment rules).
    /// </summary>
    public readonly struct NodeCandidate
    {
        public NodeCandidate(DesignNode node, Vector3 scenePosition, Vector3 sceneDirection, AttachCheck check, string ownNodeId)
        {
            Node = node;
            ScenePosition = scenePosition;
            SceneDirection = sceneDirection;
            Check = check;
            OwnNodeId = ownNodeId;
        }

        /// <summary>The node as Core derived it (part, id, kind, diameter).</summary>
        public DesignNode Node { get; }

        public Vector3 ScenePosition { get; }

        /// <summary>Unit direction out of the part, scene axes.</summary>
        public Vector3 SceneDirection { get; }

        /// <summary>The verdict for the held part; default (not applicable) while nothing is held.</summary>
        public AttachCheck Check { get; }

        /// <summary>The held part's node that would attach here; null when it cannot or nothing is held.</summary>
        public string OwnNodeId { get; }

        /// <summary>True when the held part can attach here.</summary>
        public bool IsCompatible => OwnNodeId != null && Check.IsOk;
    }
}

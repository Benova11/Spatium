using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <inheritdoc cref="INodeTargets"/>
    /// <remarks>
    /// The fits are computed only when the layout's revision or the held content changes; per frame it only projects the
    /// nodes to the screen (no allocation) and lets <see cref="NodeSnapper"/> choose.
    /// </remarks>
    public sealed class NodeTargets : INodeTargets
    {
        readonly IDesignLayout _layout;
        readonly IAssemblyModel _model;
        readonly IAssemblyCameraPose _camera;
        readonly IPartCatalog _parts;
        readonly AssemblyInteractionSettings _settings;
        readonly List<NodeCandidate> _nodes = new List<NodeCandidate>();
        readonly List<SnapCandidate> _snap = new List<SnapCandidate>();
        readonly Dictionary<int, int> _treeOf = new Dictionary<int, int>();
        readonly HashSet<int> _lifted = new HashSet<int>();
        readonly List<DesignNode> _topNodes = new List<DesignNode>();
        int _layoutRevision = -1;
        string _heldPartId;
        int _heldInstance = -1;

        public NodeTargets(IDesignLayout layout, IAssemblyModel model, IAssemblyCameraPose camera, IPartCatalog parts, AssemblyInteractionSettings settings)
        {
            _layout = layout;
            _model = model;
            _camera = camera;
            _parts = parts;
            _settings = settings;
        }

        public IReadOnlyList<NodeCandidate> Nodes => _nodes;

        public bool Refresh(string heldPartId, int heldInstanceId)
        {
            DesignGeometry geometry = _layout.Geometry;
            if (geometry == null || (_layout.Revision == _layoutRevision && heldPartId == _heldPartId && heldInstanceId == _heldInstance))
            {
                return false;
            }

            _layoutRevision = _layout.Revision;
            _heldPartId = heldPartId;
            _heldInstance = heldInstanceId;
            VehicleDesign design = _layout.Design;
            _nodes.Clear();
            _treeOf.Clear();
            _lifted.Clear();
            for (int i = 0; i < geometry.Placements.Count; i++)
            {
                _treeOf[geometry.Placements[i].InstanceId] = geometry.Placements[i].TreeRoot;
            }

            _topNodes.Clear();
            if (heldInstanceId >= 0)
            {
                IReadOnlyList<int> lifted = design.SubAssembly(heldInstanceId);
                for (int i = 0; i < lifted.Count; i++)
                {
                    _lifted.Add(lifted[i]);
                }

                // The lifted top's nodes that can carry it (free, or its own parent link), once per refresh.
                for (int i = 0; i < geometry.Nodes.Count; i++)
                {
                    DesignNode own = geometry.Nodes[i];
                    if (own.InstanceId == heldInstanceId && (own.IsFree || own.OwnAttachmentOf >= 0))
                    {
                        _topNodes.Add(own);
                    }
                }
            }

            for (int i = 0; i < geometry.Nodes.Count; i++)
            {
                DesignNode node = geometry.Nodes[i];
                if (!node.IsFree || _lifted.Contains(node.InstanceId) || !_treeOf.TryGetValue(node.InstanceId, out int tree))
                {
                    continue;
                }

                AttachCheck check = default;
                string own = null;
                if (heldPartId != null)
                {
                    var target = new AttachTarget(node.InstanceId, node.NodeId);
                    own = heldInstanceId < 0
                        ? OwnNodeOfNewPart(design, heldPartId, target, out check)
                        : OwnNodeOfLifted(design, heldInstanceId, target, out check);
                }

                _nodes.Add(new NodeCandidate(node, _layout.ToScene(tree, node.Position), _layout.DirectionToScene(node.Direction), check, own));
            }

            return true;
        }

        public SnapChoice Choose(Vector2 screenPosition)
        {
            _snap.Clear();
            for (int i = 0; i < _nodes.Count; i++)
            {
                bool inFront = _camera.TryProjectToScreen(_nodes[i].ScenePosition, out Vector2 screen);
                _snap.Add(new SnapCandidate(screen, inFront, _nodes[i].IsCompatible));
            }

            return NodeSnapper.Choose(_snap, screenPosition, _settings.SnapRadiusPixels);
        }

        public int IndexOf(int parentInstanceId, string parentNodeId)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i].Node.InstanceId == parentInstanceId && _nodes[i].Node.NodeId == parentNodeId)
                {
                    return i;
                }
            }

            return -1;
        }

        public void PlaceGhost(int index, string heldPartId, int rollSteps, out Vector3 position, out Quaternion rotation)
        {
            NodeCandidate node = _nodes[index];
            VehicleDesign design = _layout.Design;
            _model.Geometry.PlaceGhost(design, heldPartId, node.OwnNodeId, new AttachTarget(node.Node.InstanceId, node.Node.NodeId), rollSteps,
                out Vector3d corePosition, out QuaternionD coreRotation);
            int tree = _treeOf.TryGetValue(node.Node.InstanceId, out int root) ? root : design.RootInstanceId;
            position = _layout.ToScene(tree, corePosition);
            rotation = _layout.ToScene(coreRotation);
        }

        /// <summary>
        /// A catalogue part's node for <paramref name="target"/>: the first that fits end to end (a tank's top under a tank's
        /// bottom), else the first that fits on the node's plane (a fairing round an adapter), else none with Core's reason.
        /// </summary>
        string OwnNodeOfNewPart(VehicleDesign design, string partId, AttachTarget target, out AttachCheck check)
        {
            if (!_model.Rules.TryFindOwnNode(design, partId, target, out string first, out check) || !_parts.TryGet(partId, out PartDefinition definition))
            {
                return null;
            }

            for (int i = 0; i < definition.AttachNodes.Count; i++)
            {
                AttachCheck candidate = _model.Rules.CheckPart(design, partId, definition.AttachNodes[i].Id, target);
                if (candidate.IsOk && candidate.Facing == NodeFacing.Opposed)
                {
                    check = candidate;
                    return definition.AttachNodes[i].Id;
                }
            }

            return first;
        }

        /// <summary>
        /// The lifted top part's node (its parent link or a free one) that carries the sub-assembly at <paramref name="target"/>,
        /// end to end first, as for a new part.
        /// </summary>
        string OwnNodeOfLifted(VehicleDesign design, int top, AttachTarget target, out AttachCheck check)
        {
            check = default;
            string fallback = null;
            AttachCheck fallbackCheck = default;
            bool first = true;
            for (int i = 0; i < _topNodes.Count; i++)
            {
                DesignNode own = _topNodes[i];
                AttachCheck candidate = _model.Rules.CheckSubAssembly(design, top, own.NodeId, target);
                if (candidate.IsOk && candidate.Facing == NodeFacing.Opposed)
                {
                    check = candidate;
                    return own.NodeId;
                }

                if (candidate.IsOk && fallback == null)
                {
                    fallback = own.NodeId;
                    fallbackCheck = candidate;
                }
                else if (first)
                {
                    check = candidate;
                }

                first = false;
            }

            if (fallback != null)
            {
                check = fallbackCheck;
            }

            return fallback;
        }
    }
}

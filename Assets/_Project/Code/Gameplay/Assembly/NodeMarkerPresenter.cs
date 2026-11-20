using System.Collections.Generic;
using Spatium.Gameplay.Session;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// The attach-node markers (UX §7, <c>F6</c>): a ring on every free node while a part is held — accent where the held part
    /// fits, caution where it does not, bright on the snapped node — and on every free node in the neutral colour when the
    /// nodes overlay is on. Markers come from the factory's pool; they change only when the interaction's state changes.
    /// </summary>
    public sealed class NodeMarkerPresenter : IFramePresenter
    {
        readonly IAssemblyInteraction _interaction;
        readonly IAssemblyViewFactory _factory;
        readonly AssemblyPresentationSettings _look;
        readonly List<NodeMarkerView> _markers = new List<NodeMarkerView>();
        int _revision = -1;

        public NodeMarkerPresenter(IAssemblyInteraction interaction, IAssemblyViewFactory factory, AssemblyPresentationSettings look)
        {
            _interaction = interaction;
            _factory = factory;
            _look = look;
        }

        public void Present(float frameSeconds)
        {
            if (_interaction.Revision == _revision)
            {
                return;
            }

            _revision = _interaction.Revision;
            bool show = _interaction.IsHolding || _interaction.NodesOverlay;
            IReadOnlyList<NodeCandidate> nodes = _interaction.Nodes;
            int wanted = show ? nodes.Count : 0;
            while (_markers.Count > wanted)
            {
                _factory.ReleaseMarker(_markers[_markers.Count - 1]);
                _markers.RemoveAt(_markers.Count - 1);
            }

            while (_markers.Count < wanted)
            {
                _markers.Add(_factory.AcquireMarker());
            }

            for (int i = 0; i < wanted; i++)
            {
                NodeCandidate node = nodes[i];
                float diameter = Mathf.Max((float)node.Node.Diameter, _look.NodeMarkerMinDiameter);
                // Lifted a hair along the node's direction, so the ring never fights the surface it sits on.
                _markers[i].SetPose(node.ScenePosition + node.SceneDirection * 0.02f, node.SceneDirection, diameter);
                _markers[i].SetColour(Colour(i, node));
            }
        }

        Color Colour(int index, NodeCandidate node)
        {
            if (!_interaction.IsHolding)
            {
                return _look.NodeFreeColour;
            }

            if (index == _interaction.TargetNode)
            {
                return _interaction.IsSnapped ? _look.NodeSnappedColour : _look.NodeIncompatibleColour;
            }

            return node.IsCompatible ? _look.NodeCompatibleColour : _look.NodeIncompatibleColour;
        }
    }
}

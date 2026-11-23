using Spatium.Core.Bodies;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The node panel's advisory row when the selected node's ignition falls in a shadow or LOS arc of the plan (UX living-vehicle §3):
    /// <c>Ignition in LOS (behind the Moon) and in shadow - flown on board</c>. The arcs are the map's (<see cref="IMapSystemsSpans"/>); the words
    /// are <see cref="SystemsMapText"/>'s. Rebuilt only when what it says changes.
    /// </summary>
    public sealed class MapNodeSystemsPresenter : IFramePresenter
    {
        readonly MapPlanningView _view;
        readonly IPlanningReadModel _planning;
        readonly IMapSystemsSpans _spans;
        readonly ISolarSystem _system;
        int _lastKey = -1;

        public MapNodeSystemsPresenter(MapPlanningView view, IPlanningReadModel planning, IMapSystemsSpans spans, ISolarSystem system)
        {
            _view = view;
            _planning = planning;
            _spans = spans;
            _system = system;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.IsBound)
            {
                return;
            }

            int selected = _planning.SelectedIndex;
            bool node = selected >= 0 && selected < _planning.Nodes.Count;
            double ignition = node ? _planning.Nodes[selected].IgnitionTime : double.NaN;
            bool shadow = node && _spans.TryGetPlanSpan(SystemsSpanKind.Shadow, ignition, out _);
            SystemsSpan loss = default;
            bool lost = node && _spans.TryGetPlanSpan(SystemsSpanKind.SignalLoss, ignition, out loss);
            BodyId occulter = lost ? loss.Body : BodyId.None;
            // The key: what the row says (shadow, LOS, the occulter's index among the bodies).
            int key = (shadow ? 1 : 0) + (lost ? 2 : 0) + 4 * (occulter.IsNone ? 0 : 1 + IndexOf(occulter));
            if (key == _lastKey)
            {
                return;
            }

            _lastKey = key;
            bool shown = shadow || lost;
            _view.SetRegionClass(MapPlanningRegion.NodeSystems, "node-alert--none", !shown);
            if (shown)
            {
                string name = occulter.IsNone ? string.Empty : _system.Bodies.Get(occulter).Name;
                _view.SetText(MapPlanningText.NodeSystems, SystemsMapText.Ignition(lost, name, shadow));
            }
        }

        int IndexOf(BodyId body)
        {
            var bodies = _system.Bodies.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i].Id == body)
                {
                    return i;
                }
            }

            return 0;
        }
    }
}

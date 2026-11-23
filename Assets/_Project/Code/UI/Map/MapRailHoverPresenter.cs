using Spatium.Core.Bodies;
using Spatium.Core.VehicleSystems;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The hover card's rail line (UX living-vehicle §3): with the pointer on the plan inside a shadow or LOS arc, <c>In shadow 46m 30s (Moon)</c> /
    /// <c>LOS 46m 30s (behind the Moon)</c> — the span's whole length. The spec's battery figure across the span is not shown (Core has no forecast of
    /// the state of charge at an arbitrary span; stated). Rebuilt only when the span or its formatted length changes.
    /// </summary>
    public sealed class MapRailHoverPresenter : IFramePresenter
    {
        readonly MapPlanningView _view;
        readonly IMapInteraction _interaction;
        readonly IMapSystemsSpans _spans;
        readonly ISolarSystem _system;
        readonly IUnitFormatter _format;
        readonly FormattedValue _length = new FormattedValue();
        bool _lastShown;
        int _lastKind = -1;
        BodyId _lastBody;

        public MapRailHoverPresenter(MapPlanningView view, IMapInteraction interaction, IMapSystemsSpans spans, ISolarSystem system, IUnitFormatter format)
        {
            _view = view;
            _interaction = interaction;
            _spans = spans;
            _system = system;
            _format = format;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.IsBound)
            {
                return;
            }

            SystemsSpan span = default;
            bool hover = _interaction.HasHover;
            bool shadow = hover && _spans.TryGetPlanSpan(SystemsSpanKind.Shadow, _interaction.HoverTime, out span);
            bool shown = shadow || (hover && _spans.TryGetPlanSpan(SystemsSpanKind.SignalLoss, _interaction.HoverTime, out span));
            if (shown != _lastShown)
            {
                _lastShown = shown;
                _view.SetRegionClass(MapPlanningRegion.HoverSystems, "node-alert--none", !shown);
            }

            if (!shown)
            {
                return;
            }

            bool changed = _format.TimeTo(span.Duration, _length) | (int)span.Kind != _lastKind | span.Body != _lastBody;
            _lastKind = (int)span.Kind;
            _lastBody = span.Body;
            if (changed)
            {
                string body = span.Body.IsNone ? string.Empty : _system.Bodies.Get(span.Body).Name;
                _view.SetText(MapPlanningText.HoverSystems, SystemsMapText.Rail(span.Kind == SystemsSpanKind.Shadow, _length.Text, body));
            }
        }
    }
}

using System;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;
using UnityEngine;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The map's pointer-side cards on <see cref="MapPlanningView"/> (planning UX §2.1, §3.1, §3.2): the gizmo drawn where the
    /// interaction put it, the hover card (time, altitude, speed along the path) and the selected body's object card with its
    /// <c>[Focus]</c> and <c>[Set as target]</c> buttons. Strings are rebuilt only when a shown value changed.
    /// </summary>
    public sealed class MapHoverCardPresenter : IFramePresenter, IDisposable
    {
        const float CardOffset = 14f;

        readonly MapPlanningView _view;
        readonly IPlanningReadModel _planning;
        readonly IUnitFormatter _format;
        readonly MapPlanningCommands _commands;
        readonly ISolarSystem _system;
        readonly IFlightHudModel _hud;
        readonly IMapReadModel _map;
        readonly Vector2[] _handles = new Vector2[6];
        readonly FormattedValue _hoverClock = new FormattedValue(), _hoverIn = new FormattedValue(), _hoverAlt = new FormattedValue(), _hoverSpeed = new FormattedValue();
        readonly FormattedValue _radius = new FormattedValue(), _distance = new FormattedValue();

        bool _subscribed;
        // The regions' states as the layout ships them (MapOverlay.uxml): both cards hidden.
        bool _lastHover, _lastCard;
        BodyId _lastCardBody;
        bool _lastCardTarget;

        public MapHoverCardPresenter(MapPlanningView view, IPlanningReadModel planning, IUnitFormatter format, MapPlanningCommands commands,
            ISolarSystem system, IFlightHudModel hud, IMapReadModel map)
        {
            _view = view;
            _planning = planning;
            _format = format;
            _commands = commands;
            _system = system;
            _hud = hud;
            _map = map;
        }

        IMapInteraction Interaction => _commands.Interaction;

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_subscribed)
            {
                _subscribed = true;
                _view.ButtonClicked += OnButton;
            }

            if (!_commands.View.MapOpen)
            {
                _view.HideGizmo();
                _view.SetHoverDot(false, Vector2.zero);
                return;
            }

            Vector2 panel = _view.PanelSize;
            Vector2 viewport = _map.ViewportPixels;
            if (panel.x <= 0 || viewport.x <= 0)
            {
                return;
            }

            PresentGizmo(panel, viewport);
            PresentHover(panel, viewport);
            PresentObjectCard(panel, viewport);
        }

        public void Dispose()
        {
            if (_subscribed)
            {
                _view.ButtonClicked -= OnButton;
            }
        }

        static Vector2 ToPanel(Vector2 screen, Vector2 panel, Vector2 viewport) => PanelPoint.ToPanel(screen, viewport, panel);

        void PresentGizmo(Vector2 panel, Vector2 viewport)
        {
            if (!Interaction.GizmoVisible)
            {
                _view.HideGizmo();
                return;
            }

            for (int i = 0; i < _handles.Length; i++)
            {
                _handles[i] = ToPanel(Interaction.Handle(i), panel, viewport);
            }

            _view.ShowGizmo(ToPanel(Interaction.GizmoCentre, panel, viewport), _handles, Interaction.ActiveHandle, Interaction.HoveredHandle,
                ToPanel(Interaction.ActiveHandlePull, panel, viewport), ToPanel(Interaction.DeltaVArrowEnd, panel, viewport));
        }

        void PresentHover(Vector2 panel, Vector2 viewport)
        {
            bool hover = Interaction.HasHover;
            if (hover != _lastHover)
            {
                _lastHover = hover;
                _view.SetRegionClass(MapPlanningRegion.HoverCard, "hover-card--none", !hover);
            }

            Vector2 at = ToPanel(Interaction.HoverScreen, panel, viewport);
            _view.SetHoverDot(hover, at);
            if (!hover)
            {
                return;
            }

            _view.SetRegionPosition(MapPlanningRegion.HoverCard, at + new Vector2(CardOffset, CardOffset));
            double until = Interaction.HoverTime - _planning.Now;
            bool clock = _format.MissionClock(_hud.MissionElapsed + until, _hoverClock) | _format.TimeTo(until, _hoverIn);
            if (clock)
            {
                _view.SetText(MapPlanningText.HoverTime, _hoverClock.Text + "   in " + _hoverIn.Text);
            }

            if (_format.Distance(Interaction.HoverAltitude, _hoverAlt))
            {
                _view.SetText(MapPlanningText.HoverAltitude, "ALT " + _hoverAlt.Text + " " + _hoverAlt.Unit + " (" + Interaction.HoverBody + ")");
            }

            if (_format.Speed(Interaction.HoverSpeed, _hoverSpeed))
            {
                _view.SetText(MapPlanningText.HoverSpeed, "SPD " + _hoverSpeed.Text + " " + _hoverSpeed.Unit + " ORB " + Interaction.HoverBody);
            }
        }

        void PresentObjectCard(Vector2 panel, Vector2 viewport)
        {
            bool card = Interaction.HasSelectedBody && Interaction.SelectedBodyOnScreen;
            if (card != _lastCard)
            {
                _lastCard = card;
                _view.SetRegionClass(MapPlanningRegion.ObjectCard, "object-card--none", !card);
            }

            if (!card)
            {
                return;
            }

            BodyId id = Interaction.SelectedBody;
            CelestialBodyDefinition body = _system.Bodies.Get(id);
            // Beside the body, kept inside the panel.
            Vector2 at = ToPanel(Interaction.SelectedBodyScreen, panel, viewport) + new Vector2(CardOffset, CardOffset);
            _view.SetRegionPosition(MapPlanningRegion.ObjectCard, new Vector2(Mathf.Clamp(at.x, 24f, panel.x - 240f), Mathf.Clamp(at.y, 24f, panel.y - 200f)));
            bool target = _planning.Target.Kind == TargetKind.Body && _planning.Target.Body == id;
            if (id != _lastCardBody || target != _lastCardTarget)
            {
                _lastCardBody = id;
                _lastCardTarget = target;
                _view.SetText(MapPlanningText.ObjectName, body.Name.ToUpperInvariant());
                _view.SetText(MapPlanningText.ObjectTarget, target ? PlanningText.ClearTarget : PlanningText.SetTarget);
            }

            if (_format.Distance(body.Radius, _radius))
            {
                _view.SetText(MapPlanningText.ObjectRadius, _radius.Text + " " + _radius.Unit);
            }

            double distance = double.NaN;
            if (!_planning.ReferenceBody.IsNone)
            {
                Vector3d bodyPosition = id == _planning.ReferenceBody ? Vector3d.Zero
                    : _system.Ephemeris.StateRelativeTo(id, _planning.ReferenceBody, _planning.Now).Position;
                distance = (bodyPosition - _planning.VehiclePosition).Magnitude;
            }

            if (_format.Distance(distance, _distance))
            {
                _view.SetText(MapPlanningText.ObjectDistance, _distance.Text + " " + _distance.Unit);
            }
        }

        void OnButton(MapPlanningButton button)
        {
            if (button == MapPlanningButton.ObjectFocus)
            {
                _commands.Focus.FocusBody(Interaction.SelectedBody);
            }
            else if (button == MapPlanningButton.ObjectTarget)
            {
                _commands.Planning.ToggleTarget(Interaction.SelectedBody);
            }
        }
    }
}

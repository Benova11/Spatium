using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Prediction;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Space;
using Spatium.Services.Input;
using UnityEngine;

namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// The map's planning interaction (planning UX §2.1, §3.1–3.2, §9), deciding what the pointer and keys do and turning it into
    /// <see cref="IPlanningCommands"/>: hover along the drawn plan (ghost dot + card); <c>B</c> or double-click adds a node there;
    /// click a node to select it and drag it along the path; the selected node's gizmo — six handles on springs (rate drag,
    /// <see cref="GizmoRules"/>), the wheel over a handle, the arrow / PgUp / PgDn keys with auto-repeat, <c>[</c> <c>]</c>
    /// ±10 s, <c>-</c> <c>=</c> ±1 orbit, <c>Del</c>; click a body to select it, <c>Y</c> sets or clears the target. A pointer over
    /// the UI or under a modal layer never reaches the map; the keys come gated by the UI (<c>UiGatedInput</c>).
    /// </summary>
    public sealed class MapPlanInteraction : IFramePresenter, IMapInteraction, IEscapeStep
    {
        const int HandleCount = 6;
        const float ProbePixels = 40f;
        const float MinHandleFraction = 0.3f;
        const float MoveSlopPixels = 3f;
        const float ArrowMinPixels = 24f, ArrowMaxPixels = 96f;
        const double ArrowFullScale = 3000.0;

        // Handle → (component, sign): PRO, RETRO, NRM, ANRM, RAD+, RAD− — the ball's marker order.
        static readonly int[] HandleComponent = { 0, 0, 1, 1, 2, 2 };
        static readonly double[] HandleSign = { 1, -1, 1, -1, 1, -1 };
        static readonly PlanningNudge[] NudgeOf =
        {
            PlanningNudge.Prograde, PlanningNudge.Retrograde, PlanningNudge.Normal, PlanningNudge.AntiNormal, PlanningNudge.RadialOut, PlanningNudge.RadialIn,
        };

        readonly IMapProjection _projection;
        readonly IMapReadModel _map;
        readonly IMapPathPicking _picking;
        readonly IPlanningCommands _commands;
        float _scrollTravel;
        readonly MapPlanSources _sources;
        readonly MapPointerInputs _inputs;
        readonly IMapPlanLayerState _layer;
        readonly GizmoRules _rules;
        readonly Vector2[] _handles = new Vector2[HandleCount];
        readonly KeyRepeat[] _repeats = new KeyRepeat[HandleCount];

        Vector2 _pressAt;
        int _movingNode;
        bool _moved;

        public MapPlanInteraction(IMapProjection projection, IMapReadModel map, IMapPathPicking picking, IPlanningCommands commands, MapPlanSources sources,
            MapPointerInputs inputs, IMapPlanLayerState layer)
        {
            _projection = projection;
            _map = map;
            _picking = picking;
            _commands = commands;
            _sources = sources;
            _inputs = inputs;
            _layer = layer;
            _rules = sources.Settings.ToGizmoRules();
            for (int i = 0; i < HandleCount; i++)
            {
                _repeats[i] = new KeyRepeat();
            }
        }

        public bool GizmoVisible { get; private set; }
        public int GizmoNodeId { get; private set; }
        public Vector2 GizmoCentre { get; private set; }
        public int ActiveHandle { get; private set; } = -1;
        public int HoveredHandle { get; private set; } = -1;
        public Vector2 ActiveHandlePull { get; private set; }
        public Vector2 DeltaVArrowEnd { get; private set; }
        public bool HasHover { get; private set; }
        public Vector2 HoverScreen { get; private set; }
        public double HoverTime { get; private set; } = double.NaN;
        public double HoverAltitude { get; private set; } = double.NaN;
        public double HoverSpeed { get; private set; } = double.NaN;
        public string HoverBody { get; private set; } = string.Empty;
        public bool HasSelectedBody { get; private set; }
        public BodyId SelectedBody { get; private set; }
        public Vector2 SelectedBodyScreen { get; private set; }
        public bool SelectedBodyOnScreen { get; private set; }

        IPlanningReadModel Planning => _sources.Planning;

        public Vector2 Handle(int handle) => _handles[handle];

        public void SelectBody(BodyId body)
        {
            HasSelectedBody = !body.IsNone;
            SelectedBody = body;
        }

        public void ClearBodySelection() => SelectBody(BodyId.None);

        public bool TryStepBack()
        {
            // Esc on the map: a selected node first, then a selected body; only then the menu.
            if (!_projection.MapOpen)
            {
                return false;
            }

            if (Planning.SelectedIndex >= 0)
            {
                _commands.SelectNode(0);
                return true;
            }

            if (HasSelectedBody)
            {
                ClearBodySelection();
                return true;
            }

            return false;
        }

        public void Present(float frameSeconds)
        {
            if (!_projection.MapOpen)
            {
                Release();
                GizmoVisible = HasHover = false;
                _layer.SetConsumesWheel(false);
                return;
            }

            PointerFrame pointer = _inputs.Pointer.Read();
            // Over a panel, or under a modal layer (the flight menu), the pointer is the UI's: no hover, press, drag, double-click or wheel.
            bool overUi = _inputs.Ui.IsModal || _inputs.Ui.IsPointerOverUi(pointer.Position, _projection.ViewportPixels);
            UpdateGizmo();
            UpdateSelectedBody();
            HoveredHandle = overUi || !GizmoVisible ? -1 : HandleAt(pointer.Position);
            UpdateHover(pointer.Position, overUi || HoveredHandle >= 0 || ActiveHandle >= 0 || _movingNode != 0);

            if (pointer.PrimaryHeld && !_inputs.Ui.IsModal)
            {
                Drag(pointer.Position, frameSeconds);
            }

            if (pointer.PrimaryReleased)
            {
                Release();
            }

            if (pointer.PrimaryPressed && !overUi)
            {
                Press(pointer.Position);
            }

            if (pointer.DoubleClick && !overUi && HasHover && ActiveHandle < 0)
            {
                _commands.AddNode(HoverTime);
            }

            // The wheel over a handle: one step per whole notch of wheel travel (a trackpad's small deltas add up; not one per event).
            _scrollTravel = HoveredHandle >= 0 ? _scrollTravel + pointer.ScrollNotches : 0f;
            PlanningInputFrame modifiers = HoveredHandle >= 0 && Mathf.Abs(_scrollTravel) >= 1f ? _sources.Keys.Read() : default;
            while (HoveredHandle >= 0 && Mathf.Abs(_scrollTravel) >= 1f)
            {
                double step = _rules.DeltaVStep(modifiers.Coarse, modifiers.Fine) * Mathf.Sign(_scrollTravel);
                Nudge(HoveredHandle, step);
                _scrollTravel -= Mathf.Sign(_scrollTravel);
            }

            _layer.SetConsumesWheel(overUi || HoveredHandle >= 0);
            // The planning keys arrive already gated (a field typing, a modal layer up: none).
            Keys(frameSeconds);
        }

        /// <summary>The selected node's screen point, its handles along the projected basis, and the Δv arrow.</summary>
        void UpdateGizmo()
        {
            GizmoVisible = false;
            int index = Planning.SelectedIndex;
            if (index < 0 || !TryNodeMarker(Planning.Nodes[index].Id, out MapMarker marker) || !marker.OnScreen)
            {
                GizmoNodeId = 0;
                return;
            }

            PlanningNodeReadout node = Planning.Nodes[index];
            if (!node.HasAnchor)
            {
                return;
            }

            GizmoVisible = true;
            GizmoNodeId = node.Id;
            GizmoCentre = marker.ScreenPosition;
            float distance = _sources.Settings.HandleDistancePixels;
            ManoeuvreBasis basis = node.Anchor.Basis;
            Vector3 centre = NodeOnMap(node);
            for (int i = 0; i < HandleCount; i += 2)
            {
                Vector3d axis = i == 0 ? basis.Prograde : i == 2 ? basis.Normal : basis.Radial;
                Vector2 offset = Projected(axis, centre) * distance;
                _handles[i] = GizmoCentre + offset;
                _handles[i + 1] = GizmoCentre - offset;
            }

            Vector2 arrow = Projected(node.InertialDeltaV.Normalized, centre);
            double dv = node.DeltaV;
            float t = Mathf.Clamp01((float)(System.Math.Log10(1.0 + dv) / System.Math.Log10(1.0 + ArrowFullScale)));
            DeltaVArrowEnd = dv > 1e-6 ? GizmoCentre + arrow * Mathf.Lerp(ArrowMinPixels, ArrowMaxPixels, t) : GizmoCentre;
        }

        /// <summary>A unit inertial direction as seen on screen: its projected 2D direction, shortened by foreshortening (to a floor).</summary>
        Vector2 Projected(Vector3d direction, Vector3 centre)
        {
            Vector3 probe = centre + SceneSpace.ToScene(direction) * (ProbePixels * _projection.UnitsPerPixel);
            _projection.ToScreen(centre, out Vector2 a);
            _projection.ToScreen(probe, out Vector2 b);
            Vector2 delta = (b - a) / ProbePixels;
            float length = delta.magnitude;
            if (length < 1e-4f)
            {
                return new Vector2(0f, MinHandleFraction);
            }

            return delta / length * Mathf.Clamp(length, MinHandleFraction, 1f);
        }

        /// <summary>The node's map point (the gizmo's centre in map units).</summary>
        Vector3 NodeOnMap(PlanningNodeReadout node)
        {
            BodyId frame = _projection.FrameBody;
            if (!_sources.Sampler.TrySampleAt(Planning.Plan, node.Time, frame, out TrajectoryPoint point))
            {
                return Vector3.zero;
            }

            return _projection.ToMap(_projection.FrameBodyInRoot + point.StateInFrame.Position);
        }

        void UpdateSelectedBody()
        {
            if (!HasSelectedBody)
            {
                return;
            }

            IReadOnlyList<MapMarker> markers = _map.Markers;
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].Kind == MapMarkerKind.Body && _sources.System.Bodies.Bodies[markers[i].Id].Id == SelectedBody)
                {
                    SelectedBodyScreen = markers[i].ScreenPosition;
                    SelectedBodyOnScreen = markers[i].OnScreen;
                    return;
                }
            }
        }

        void UpdateHover(Vector2 cursor, bool blocked)
        {
            HasHover = false;
            if (blocked || !Planning.HasTrajectory || NodeAt(cursor) != 0 ||
                !_picking.TryPickPlan(cursor, _sources.Settings.PathHoverPixels, out double time, out Vector2 at) ||
                !_sources.Sampler.TrySampleAt(Planning.Plan, time, BodyId.None, out TrajectoryPoint point))
            {
                return;
            }

            HasHover = true;
            HoverTime = time;
            HoverScreen = at;
            CelestialBodyDefinition body = _sources.System.Bodies.Get(point.Body);
            HoverAltitude = point.State.Position.Magnitude - body.Radius;
            HoverSpeed = point.State.Velocity.Magnitude;
            HoverBody = body.Name;
        }

        void Press(Vector2 cursor)
        {
            _pressAt = cursor;
            _moved = false;
            if (HoveredHandle >= 0)
            {
                ActiveHandle = HoveredHandle;
                ActiveHandlePull = _handles[ActiveHandle];
                _commands.BeginDrag();
                return;
            }

            int node = NodeAt(cursor);
            if (node != 0)
            {
                _commands.SelectNode(node);
                _movingNode = node;
                return;
            }

            BodyId body = BodyAt(cursor);
            if (!body.IsNone)
            {
                SelectBody(body);
                return;
            }

            if (!HasHover)
            {
                ClearBodySelection();
            }
        }

        void Drag(Vector2 cursor, float frameSeconds)
        {
            if (ActiveHandle >= 0 && GizmoVisible)
            {
                // The handle is on a spring: the pull outward along its own direction sets a Δv rate (UX §3.2).
                Vector2 rest = _handles[ActiveHandle];
                Vector2 outward = (rest - GizmoCentre).normalized;
                float pull = Vector2.Dot(cursor - rest, outward);
                ActiveHandlePull = rest + outward * Mathf.Max(0f, pull);
                double rate = _rules.Rate(pull, _sources.Keys.Read().Fine);
                if (rate > 0)
                {
                    Nudge(ActiveHandle, rate * frameSeconds);
                }

                return;
            }

            if (_movingNode == 0)
            {
                return;
            }

            if (!_moved && (cursor - _pressAt).magnitude < MoveSlopPixels)
            {
                return;
            }

            if (!_moved)
            {
                _moved = true;
                _commands.BeginMove(_movingNode);
            }

            if (_picking.TryPickMoveBase(cursor, float.PositiveInfinity, out double time, out _))
            {
                _commands.MoveNode(_movingNode, time);
            }
        }

        void Release()
        {
            if (ActiveHandle >= 0 || _moved)
            {
                _commands.EndDrag();
            }

            ActiveHandle = -1;
            _movingNode = 0;
            _moved = false;
        }

        void Keys(float frameSeconds)
        {
            PlanningInputFrame keys = _sources.Keys.Read();
            if (keys.Target)
            {
                BodyId body = HasSelectedBody ? SelectedBody : BodyAt(_inputs.Pointer.Read().Position);
                if (!body.IsNone)
                {
                    _commands.ToggleTarget(body);
                }
            }

            if (keys.AddNode && HasHover)
            {
                _commands.AddNode(HoverTime);
            }

            int id = Planning.SelectedIndex >= 0 ? Planning.Nodes[Planning.SelectedIndex].Id : 0;
            if (id == 0)
            {
                return;
            }

            if (keys.DeleteNode)
            {
                _commands.DeleteNode(id);
                return;
            }

            PlanningSettingsAsset settings = _sources.Settings;
            double step = _rules.DeltaVStep(keys.Coarse, keys.Fine);
            for (int handle = 0; handle < HandleCount; handle++)
            {
                PlanningNudge nudge = NudgeOf[handle];
                int steps = _repeats[handle].Update(keys.Pressed(nudge), keys.Held(nudge), frameSeconds, settings.RepeatDelaySeconds, settings.RepeatPerSecond);
                if (steps > 0)
                {
                    Nudge(handle, step * steps);
                }
            }

            double timeStep = keys.Coarse ? settings.CoarseTimeStepSeconds : keys.Fine ? settings.FineTimeStepSeconds : settings.TimeStepSeconds;
            if (keys.Earlier) _commands.ShiftNode(id, -timeStep);
            if (keys.Later) _commands.ShiftNode(id, timeStep);
            if (keys.OrbitEarlier) _commands.ShiftOrbits(id, -1);
            if (keys.OrbitLater) _commands.ShiftOrbits(id, 1);
        }

        void Nudge(int handle, double amount)
        {
            int id = GizmoVisible ? GizmoNodeId : Planning.SelectedIndex >= 0 ? Planning.Nodes[Planning.SelectedIndex].Id : 0;
            if (id == 0)
            {
                return;
            }

            double value = amount * HandleSign[handle];
            int component = HandleComponent[handle];
            _commands.Nudge(id, component == 0 ? value : 0.0, component == 1 ? value : 0.0, component == 2 ? value : 0.0);
        }

        int HandleAt(Vector2 cursor)
        {
            float best = _sources.Settings.HandlePickPixels;
            int found = -1;
            for (int i = 0; i < HandleCount; i++)
            {
                float d = (cursor - _handles[i]).magnitude;
                if (d <= best)
                {
                    best = d;
                    found = i;
                }
            }

            return found;
        }

        int NodeAt(Vector2 cursor)
        {
            IReadOnlyList<MapMarker> markers = _map.Markers;
            float best = _sources.Settings.NodePickPixels;
            int found = 0;
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].Kind == MapMarkerKind.Node && markers[i].OnScreen)
                {
                    float d = (cursor - markers[i].ScreenPosition).magnitude;
                    if (d <= best)
                    {
                        best = d;
                        found = markers[i].Id;
                    }
                }
            }

            return found;
        }

        bool TryNodeMarker(int nodeId, out MapMarker marker)
        {
            IReadOnlyList<MapMarker> markers = _map.Markers;
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i].Kind == MapMarkerKind.Node && markers[i].Id == nodeId)
                {
                    marker = markers[i];
                    return true;
                }
            }

            marker = default;
            return false;
        }

        /// <summary>The body under the cursor: its drawn disc, or a small ring around a body drawn as a dot.</summary>
        BodyId BodyAt(Vector2 cursor)
        {
            IReadOnlyList<MapMarker> markers = _map.Markers;
            IReadOnlyList<CelestialBodyDefinition> bodies = _sources.System.Bodies.Bodies;
            BodyId found = BodyId.None;
            float best = float.PositiveInfinity;
            for (int i = 0; i < markers.Count; i++)
            {
                MapMarker marker = markers[i];
                if (marker.Kind != MapMarkerKind.Body || !marker.OnScreen || marker.Id < 0 || marker.Id >= bodies.Count)
                {
                    continue;
                }

                float radius = Mathf.Max((float)(marker.Value * _projection.Scale / _projection.UnitsPerPixel), _sources.Settings.BodyPickPixels);
                float d = (cursor - marker.ScreenPosition).magnitude;
                if (d <= radius && d < best)
                {
                    best = d;
                    found = bodies[marker.Id].Id;
                }
            }

            return found;
        }
    }
}

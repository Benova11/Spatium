using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Session;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;
using UnityEngine;

namespace Spatium.UI.Map
{
    /// <summary>
    /// Drives <see cref="MapOverlayView"/> while the map is open (flight-HUD UX §3.1, §3.3; planning UX §3.3, §8): places the
    /// map's markers in panel space with their labels (the clutter rules: priority order, a label count, merging glyphs), keeps
    /// the scale bar on a 1-2-5 length, and fills the flight strip. Strings are rebuilt only when a formatted value changes.
    /// </summary>
    public sealed class MapOverlayPresenter : IFramePresenter
    {
        const float ScaleBarTargetPixels = 140f;
        const float LabelWidth = 120f;
        const float LabelHeight = 28f;
        const float LabelCharacterPixels = 6.5f, LabelPadding = 14f, GizmoFadeMargin = 16f;

        sealed class Slot
        {
            public MapMarkerKind Kind = (MapMarkerKind)(-1);
            public string Style;
            public string Body;
            public double Value = double.NaN;
            public bool HasText = true;
            public bool TextApplied;
            public string Name;
            public string Label = string.Empty;
            public string Sub = string.Empty;
            public readonly FormattedValue Altitude = new FormattedValue();
            public readonly FormattedValue Time = new FormattedValue();
            public Vector2 Position;
            public int Priority;
            public int State;
            public bool TextShown = true;
            public bool Faded;
        }

        readonly MapOverlayView _view;
        readonly IMapReadModel _map;
        readonly IFlightHudModel _model;
        readonly IUnitFormatter _format;
        readonly HudInputs _inputs;
        readonly IMapInteraction _interaction;
        readonly HudCommands _commands;
        readonly List<Slot> _slots = new List<Slot>();
        readonly List<string> _nodeNumbers = new List<string>();
        int[] _order = new int[32];
        readonly FormattedValue _scale = new FormattedValue();
        readonly FormattedValue _stagePercent = new FormattedValue();
        readonly FormattedValue _stageDv = new FormattedValue();
        readonly FormattedValue _totalDv = new FormattedValue();
        readonly FormattedValue _speed = new FormattedValue();
        readonly FormattedValue _altitude = new FormattedValue();
        readonly FormattedValue _throttle = new FormattedValue();
        string _focus, _stage, _datum;
        bool _initialised;
        bool _lastVisible = true;
        int _markerCount = -1;
        int _lastFrame = -1, _lastHold = int.MinValue;
        float _lastScaleWidth = -1f;

        public MapOverlayPresenter(MapOverlayView view, IMapReadModel map, IFlightHudModel model, IUnitFormatter format,
            HudInputs inputs, HudCommands commands, IMapInteraction interaction)
        {
            _view = view;
            _interaction = interaction;
            _map = map;
            _model = model;
            _format = format;
            _inputs = inputs;
            _commands = commands;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_initialised)
            {
                _initialised = true;
                _view.FocusClicked += () => _commands.View.FocusNext();
            }

            bool visible = _inputs.ViewMode.MapOpen && !_inputs.Visibility.Hidden;
            if (visible != _lastVisible)
            {
                _lastVisible = visible;
                _view.SetVisible(visible);
            }

            if (!visible)
            {
                return;
            }

            if (!ReferenceEquals(_focus, _map.FocusName))
            {
                _focus = _map.FocusName;
                _view.SetText(MapText.FocusName, _focus ?? string.Empty);
            }

            // Review B3: the flight strip reads the active vehicle every frame, whatever the map's layout state (it was skipped while
            // the panel or viewport had no size yet, and stayed at its placeholders).
            PresentStrip();
            Vector2 panel = _view.PanelSize;
            Vector2 viewport = _map.ViewportPixels;
            if (panel.x <= 0 || viewport.x <= 0)
            {
                return;
            }

            PresentMarkers(panel, viewport);
            PresentScale(panel, viewport);
        }

        void PresentMarkers(Vector2 panel, Vector2 viewport)
        {
            IReadOnlyList<MapMarker> markers = _map.Markers;
            int shown = 0;
            for (int i = 0; i < markers.Count; i++)
            {
                MapMarker marker = markers[i];
                // An underground periapsis is not a place the vehicle reaches (spec §3.2: the line ends at impact).
                if (!marker.OnScreen || (marker.Kind == MapMarkerKind.Periapsis && marker.Altitude < 0))
                {
                    continue;
                }

                if (_slots.Count <= shown)
                {
                    _slots.Add(new Slot());
                }

                if (shown >= _markerCount)
                {
                    _view.SetMarkerCount(shown + 1);
                    _markerCount = shown + 1;
                }

                Slot slot = _slots[shown];
                slot.Position = new Vector2(marker.ScreenPosition.x * panel.x / viewport.x, (viewport.y - marker.ScreenPosition.y) * panel.y / viewport.y);
                _view.SetMarkerPosition(shown, slot.Position);
                Describe(shown, slot, marker);
                shown++;
            }

            if (shown != _markerCount)
            {
                _markerCount = shown;
                _view.SetMarkerCount(shown);
            }

            Declutter(shown);
            FadeNearGizmo(shown, panel, viewport);
        }

        /// <summary>
        /// Planning UX §8 clutter: labels in priority order, at most the asset's label count; a label is hidden when its glyph lies
        /// within the merge distance of a shown one's, or its box overlaps a shown label (glyphs always stay).
        /// </summary>
        void Declutter(int shown)
        {
            if (_order.Length < shown)
            {
                _order = new int[Mathf.NextPowerOfTwo(shown)];
            }

            for (int i = 0; i < shown; i++)
            {
                _order[i] = i;
            }

            // Insertion sort by priority (stable: the list order breaks ties), no allocation.
            for (int i = 1; i < shown; i++)
            {
                int key = _order[i];
                int j = i - 1;
                while (j >= 0 && _slots[_order[j]].Priority > _slots[key].Priority)
                {
                    _order[j + 1] = _order[j];
                    j--;
                }

                _order[j + 1] = key;
            }

            int labels = 0;
            int max = _inputs.PlanningSettings.MaxLabels;
            float merge = _inputs.PlanningSettings.MergePixels;
            for (int n = 0; n < shown; n++)
            {
                Slot slot = _slots[_order[n]];
                bool clear = slot.HasText && labels < max;
                for (int m = 0; m < n && clear; m++)
                {
                    Slot other = _slots[_order[m]];
                    if (!other.TextShown)
                    {
                        continue;
                    }

                    // Review N14: the boxes as wide as their words (a ghost's or the vehicle's name is wider than a flag's), drawn right
                    // of the glyph: they collide when both spans overlap.
                    Vector2 d = slot.Position - other.Position;
                    float left = Mathf.Max(slot.Position.x, other.Position.x);
                    float right = Mathf.Min(slot.Position.x + Width(slot), other.Position.x + Width(other));
                    clear = d.magnitude > merge && (right <= left || Mathf.Abs(d.y) > LabelHeight);
                }

                if (clear)
                {
                    labels++;
                }

                if (clear != slot.TextShown || !slot.TextApplied)
                {
                    slot.TextShown = clear;
                    slot.TextApplied = true;
                    _view.SetMarkerTextShown(_order[n], clear);
                }
            }
        }

        /// <summary>A label's width on screen, estimated from its longer line (panel pixels; never under the old fixed box).</summary>
        static float Width(Slot slot) => Mathf.Max(LabelWidth, LabelCharacterPixels * Mathf.Max(slot.Label.Length, slot.Sub.Length) + LabelPadding);

        /// <summary>
        /// Review N15: with a node's gizmo open, every marker but the node's own and the vehicle within the handles' reach fades, so the
        /// handles stay readable.
        /// </summary>
        void FadeNearGizmo(int shown, Vector2 panel, Vector2 viewport)
        {
            bool open = _interaction.GizmoVisible;
            Vector2 centre = new Vector2(_interaction.GizmoCentre.x * panel.x / viewport.x, (viewport.y - _interaction.GizmoCentre.y) * panel.y / viewport.y);
            float reach = _inputs.PlanningSettings.HandleDistancePixels + GizmoFadeMargin;
            for (int i = 0; i < shown; i++)
            {
                Slot slot = _slots[i];
                bool fade = open && slot.Kind != MapMarkerKind.Node && slot.Kind != MapMarkerKind.Vehicle && (slot.Position - centre).sqrMagnitude < reach * reach;
                if (fade != slot.Faded)
                {
                    slot.Faded = fade;
                    _view.SetMarkerFaded(i, fade);
                }
            }
        }

        /// <summary>The marker's glyph, style and words; strings rebuilt only when what they quote changed.</summary>
        void Describe(int index, Slot slot, in MapMarker marker)
        {
            string style = StyleOf(marker);
            bool kindChanged = slot.Kind != marker.Kind || !ReferenceEquals(slot.Style, style) || slot.State != marker.State;
            slot.Kind = marker.Kind;
            slot.State = marker.State;
            bool changed = kindChanged || !ReferenceEquals(slot.Body, marker.BodyName)
                           || (slot.Value != marker.Value && !(double.IsNaN(slot.Value) && double.IsNaN(marker.Value)));
            slot.Body = marker.BodyName;
            slot.Value = marker.Value;
            slot.HasText = true;
            switch (marker.Kind)
            {
                case MapMarkerKind.Apoapsis:
                case MapMarkerKind.Periapsis:
                    changed |= _format.Distance(marker.Altitude, slot.Altitude);
                    changed |= _format.TimeTo(marker.TimeTo, slot.Time);
                    slot.HasText = !(marker.Value > 0.5);
                    if (changed)
                    {
                        slot.Label = (marker.Kind == MapMarkerKind.Apoapsis ? "Ap " : "Pe ") + slot.Altitude.Text + " " + slot.Altitude.Unit
                                     + (marker.BodyName.Length > 0 ? " (" + marker.BodyName + ")" : string.Empty);
                        slot.Sub = "in " + slot.Time.Text;
                    }

                    break;
                case MapMarkerKind.Impact:
                    changed |= _format.TimeTo(marker.TimeTo, slot.Time);
                    if (changed)
                    {
                        slot.Label = "Impact in " + slot.Time.Text;
                        slot.Sub = string.Empty;
                    }

                    break;
                case MapMarkerKind.ReferenceChange:
                    changed |= _format.TimeTo(marker.TimeTo, slot.Time);
                    if (changed)
                    {
                        slot.Label = (marker.Value > 0.5 ? PlanningText.SoiExit : PlanningText.Soi) + " " + marker.BodyName;
                        slot.Sub = "in " + slot.Time.Text;
                    }

                    break;
                case MapMarkerKind.ClosestApproach:
                    changed |= _format.Distance(marker.Value, slot.Altitude);
                    changed |= _format.TimeTo(marker.TimeTo, slot.Time);
                    if (changed)
                    {
                        slot.Label = "CA " + slot.Altitude.Text + " " + slot.Altitude.Unit;
                        slot.Sub = "in " + slot.Time.Text;
                    }

                    break;
                case MapMarkerKind.TargetGhost:
                    changed |= _format.TimeTo(marker.TimeTo, slot.Time);
                    if (changed)
                    {
                        slot.Label = PlanningText.Ghost(marker.BodyName, marker.Value > 0.5, slot.Time.Text);
                        slot.Sub = string.Empty;
                    }

                    break;
                case MapMarkerKind.AscendingNode:
                case MapMarkerKind.DescendingNode:
                    changed |= _format.TimeTo(marker.TimeTo, slot.Time);
                    if (changed)
                    {
                        slot.Label = marker.Kind == MapMarkerKind.AscendingNode ? PlanningText.RelativeAscendingNode : PlanningText.RelativeDescendingNode;
                        slot.Sub = "in " + slot.Time.Text;
                    }

                    break;
                case MapMarkerKind.Node:
                    changed |= _format.TimeTo(marker.TimeTo, slot.Time);
                    if (changed)
                    {
                        slot.Label = NodeNumber((int)marker.Value);
                        slot.Sub = "in " + slot.Time.Text;
                    }

                    break;
                case MapMarkerKind.GridRing:
                    changed |= _format.RoundDistance(marker.Value, slot.Altitude);
                    if (changed)
                    {
                        slot.Label = slot.Altitude.Text + " " + slot.Altitude.Unit;
                        slot.Sub = string.Empty;
                    }

                    break;
                default:
                    if (changed || !ReferenceEquals(slot.Name, marker.Label))
                    {
                        changed = true;
                        slot.Name = marker.Label;
                        slot.Label = marker.Kind == MapMarkerKind.Body ? (marker.Label ?? string.Empty).ToUpperInvariant() : marker.Label ?? string.Empty;
                        slot.Sub = string.Empty;
                    }

                    break;
            }

            slot.Priority = Priority(marker);
            if (kindChanged)
            {
                slot.Style = style;
                _view.SetMarkerGlyph(index, Glyph(marker), style);
            }

            if (changed)
            {
                _view.SetMarkerText(index, slot.Label, slot.Sub);
            }
        }

        /// <summary>Node numbers, built once each.</summary>
        string NodeNumber(int number)
        {
            while (_nodeNumbers.Count <= number)
            {
                _nodeNumbers.Add(_nodeNumbers.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return _nodeNumbers[number];
        }

        // The marker kinds' one table: glyph, style class, label priority (flight-HUD UX §3.3, planning UX §3.5, §8).
        static MapGlyph Glyph(in MapMarker marker) => marker.Kind switch
        {
            MapMarkerKind.Vehicle => MapGlyph.Vehicle,
            MapMarkerKind.Apoapsis => MapGlyph.Apoapsis,
            MapMarkerKind.Periapsis => MapGlyph.Periapsis,
            MapMarkerKind.Impact => MapGlyph.Impact,
            MapMarkerKind.ReferenceChange => MapGlyph.PatchPoint,
            MapMarkerKind.Node => marker.State == (int)ManoeuvreNodeState.Imminent || marker.State == (int)ManoeuvreNodeState.Burning ? MapGlyph.NodeImminent
                : marker.State == (int)ManoeuvreNodeState.Invalid ? MapGlyph.NodeInvalid : MapGlyph.Node,
            MapMarkerKind.ClosestApproach => MapGlyph.Diamond,
            MapMarkerKind.AscendingNode => MapGlyph.TriangleUp,
            MapMarkerKind.DescendingNode => MapGlyph.TriangleDown,
            MapMarkerKind.Hover => MapGlyph.Dot,
            MapMarkerKind.Site => MapGlyph.Site,
            _ => MapGlyph.None,
        };

        static string StyleOf(in MapMarker marker) => marker.Kind switch
        {
            MapMarkerKind.Vehicle => "marker--vehicle",
            MapMarkerKind.Impact => "marker--impact",
            MapMarkerKind.Body => "marker--body",
            MapMarkerKind.Node => PlanningText.StateClass((ManoeuvreNodeState)marker.State),
            MapMarkerKind.ClosestApproach => "marker--target",
            MapMarkerKind.TargetGhost => "marker--ghost",
            MapMarkerKind.AscendingNode => "marker--relative",
            MapMarkerKind.DescendingNode => "marker--relative",
            MapMarkerKind.GridRing => "marker--grid",
            MapMarkerKind.Site => "marker--target",
            _ => marker.Planned ? "marker--planned" : "marker--apsis",
        };

        /// <summary>UX §8: vehicle &gt; impact &gt; selected/next node &gt; SOI points &gt; CA &gt; Pe at target &gt; Ap/Pe &gt; bodies &gt; AN/DN &gt; other nodes.</summary>
        static int Priority(in MapMarker marker) => marker.Kind switch
        {
            MapMarkerKind.Vehicle => 0,
            MapMarkerKind.Impact => 1,
            MapMarkerKind.Site => 2,
            MapMarkerKind.Node => marker.Emphasised ? 2 : 10,
            MapMarkerKind.ReferenceChange => 3,
            MapMarkerKind.TargetGhost => 4,
            MapMarkerKind.ClosestApproach => 4,
            MapMarkerKind.Periapsis => marker.Emphasised ? 5 : 6,
            MapMarkerKind.Apoapsis => 6,
            MapMarkerKind.Body => 7,
            MapMarkerKind.AscendingNode => 8,
            MapMarkerKind.DescendingNode => 8,
            _ => 11,
        };

        void PresentScale(Vector2 panel, Vector2 viewport)
        {
            double metresPerPanelPixel = _map.MetresPerPixel * viewport.y / panel.y;
            double nice = ScaleBar.Nice(metresPerPanelPixel * ScaleBarTargetPixels);
            float width = nice > 0 ? (float)(nice / metresPerPanelPixel) : 0f;
            if (Mathf.Abs(width - _lastScaleWidth) > 0.5f)
            {
                _lastScaleWidth = width;
                _view.SetScaleBar(width);
            }

            if (_format.RoundDistance(nice, _scale))
            {
                _view.SetText(MapText.ScaleLabel, _scale.Text + " " + _scale.Unit);
            }
        }

        void PresentStrip()
        {
            IReadOnlyList<HudStage> stages = _model.Stages;
            HudStage current = default;
            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i].Current)
                {
                    current = stages[i];
                }
            }

            string stage = current.Label ?? FormattedValue.Unknown;
            if (!ReferenceEquals(stage, _stage))
            {
                _stage = stage;
                _view.SetText(MapText.StripStage, stage);
            }

            double fraction = current.Label != null ? current.PropellantFraction : double.NaN;
            double dv = current.Label != null ? current.DeltaV : double.NaN;
            if (_format.Percent(fraction, _stagePercent)) _view.SetText(MapText.StripStagePercent, _stagePercent.Text);
            if (_format.DeltaV(dv, _stageDv)) _view.SetText(MapText.StripDeltaV, _stageDv.Text);
            if (_format.DeltaV(_model.TotalDeltaV, _totalDv)) _view.SetText(MapText.StripDeltaVTotal, _totalDv.Text);

            if (_format.Speed(_model.Speed, _speed))
            {
                _view.SetText(MapText.StripSpeed, _speed.Text);
                _view.SetText(MapText.StripSpeedUnit, _speed.Unit);
            }

            int frame = (int)_model.Frame;
            if (frame != _lastFrame)
            {
                _lastFrame = frame;
                _view.SetText(MapText.StripFrame, _model.Frame == SpeedFrame.Surface ? "SRF" : "ORB");
            }

            if (_format.Distance(_model.Altitude, _altitude))
            {
                _view.SetText(MapText.StripAltitude, _altitude.Text);
                _view.SetText(MapText.StripAltitudeUnit, _altitude.Unit);
            }

            if (!ReferenceEquals(_datum, _model.DatumLabel))
            {
                _datum = _model.DatumLabel;
                _view.SetText(MapText.StripDatum, _datum ?? string.Empty);
            }

            if (_format.Percent(_model.ThrottleCommand, _throttle)) _view.SetText(MapText.StripThrottle, _throttle.Text);

            Spatium.Core.Flight.ProgramStatus program = _model.Program;
            bool running = program.State == Spatium.Core.Flight.ProgramState.Armed || program.State == Spatium.Core.Flight.ProgramState.Active
                           || program.State == Spatium.Core.Flight.ProgramState.Hold;
            int hold = running ? -1 - (int)program.Program * 100 - (int)program.Phase : (int)_model.HoldMode;
            if (hold != _lastHold)
            {
                _lastHold = hold;
                _view.SetText(MapText.StripHold, running ? Spatium.UI.Hud.ProgramText.Chip(in program, _model.ProgramSelection) : HoldTable.LabelOf(_model.HoldMode));
            }

            HudAttitude attitude = _model.Attitude;
            _view.SetBall(HudBall.Pose(attitude, _model.HasVehicle && !_model.VehicleLost, _model.HoldMode, _inputs.Planning));
        }
    }
}

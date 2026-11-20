using System.Collections.Generic;
using Spatium.Core.Math;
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
    /// Drives <see cref="MapOverlayView"/> while the map is open (UX spec §3.1, §3.3): places the map's markers in panel
    /// space with their labels (hiding a label that collides with a higher-priority one: vehicle &gt; impact &gt; Pe &gt;
    /// Ap &gt; SOI &gt; body), keeps the scale bar on a 1-2-5 length, and fills the flight strip. Strings are rebuilt only
    /// when a formatted value changes.
    /// </summary>
    public sealed class MapOverlayPresenter : IFramePresenter
    {
        const float ScaleBarTargetPixels = 140f;
        const float LabelWidth = 120f;
        const float LabelHeight = 18f;

        sealed class Slot
        {
            public MapMarkerKind Kind = (MapMarkerKind)(-1);
            public string Name;
            public string Label = string.Empty;
            public string Sub = string.Empty;
            public readonly FormattedValue Altitude = new FormattedValue();
            public readonly FormattedValue Time = new FormattedValue();
            public Vector2 Position;
            public int Priority;
            public bool TextShown = true;
        }

        readonly MapOverlayView _view;
        readonly IMapReadModel _map;
        readonly IFlightHudModel _model;
        readonly IUnitFormatter _format;
        readonly HudInputs _inputs;
        readonly HudCommands _commands;
        readonly List<Slot> _slots = new List<Slot>();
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
            HudInputs inputs, HudCommands commands)
        {
            _view = view;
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

            Vector2 panel = _view.PanelSize;
            Vector2 viewport = _map.ViewportPixels;
            if (panel.x <= 0 || viewport.x <= 0)
            {
                return;
            }

            PresentMarkers(panel, viewport);
            PresentScale(panel, viewport);
            PresentStrip();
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

            for (int i = 0; i < shown; i++)
            {
                bool clear = true;
                for (int j = 0; j < shown && clear; j++)
                {
                    clear = j == i || _slots[j].Priority > _slots[i].Priority || (_slots[j].Priority == _slots[i].Priority && j > i)
                            || Mathf.Abs(_slots[j].Position.x - _slots[i].Position.x) > LabelWidth
                            || Mathf.Abs(_slots[j].Position.y - _slots[i].Position.y) > LabelHeight;
                }

                if (clear != _slots[i].TextShown)
                {
                    _slots[i].TextShown = clear;
                    _view.SetMarkerTextShown(i, clear);
                }
            }
        }

        /// <summary>The marker's glyph, style and words; strings rebuilt only when what they quote changed.</summary>
        void Describe(int index, Slot slot, in MapMarker marker)
        {
            bool kindChanged = slot.Kind != marker.Kind;
            slot.Kind = marker.Kind;
            bool changed = kindChanged;
            switch (marker.Kind)
            {
                case MapMarkerKind.Apoapsis:
                case MapMarkerKind.Periapsis:
                    changed |= _format.Distance(marker.Altitude, slot.Altitude);
                    changed |= _format.TimeTo(marker.TimeTo, slot.Time);
                    if (changed)
                    {
                        slot.Label = (marker.Kind == MapMarkerKind.Apoapsis ? "Ap " : "Pe ") + slot.Altitude.Text + " " + slot.Altitude.Unit;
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
                        slot.Label = "SOI change";
                        slot.Sub = "in " + slot.Time.Text;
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

            if (kindChanged)
            {
                slot.Priority = Priority(marker.Kind);
                _view.SetMarkerGlyph(index, Glyph(marker.Kind), StyleClass(marker.Kind));
            }

            if (changed)
            {
                _view.SetMarkerText(index, slot.Label, slot.Sub);
            }
        }

        // The marker kinds' one table: glyph, style class, label priority (spec §3.3).
        static MapGlyph Glyph(MapMarkerKind kind) => kind switch
        {
            MapMarkerKind.Vehicle => MapGlyph.Vehicle,
            MapMarkerKind.Apoapsis => MapGlyph.Apoapsis,
            MapMarkerKind.Periapsis => MapGlyph.Periapsis,
            MapMarkerKind.Impact => MapGlyph.Impact,
            MapMarkerKind.ReferenceChange => MapGlyph.PatchPoint,
            _ => MapGlyph.None,
        };

        static string StyleClass(MapMarkerKind kind) => kind switch
        {
            MapMarkerKind.Vehicle => "marker--vehicle",
            MapMarkerKind.Impact => "marker--impact",
            MapMarkerKind.Body => "marker--body",
            _ => "marker--apsis",
        };

        static int Priority(MapMarkerKind kind) => kind switch
        {
            MapMarkerKind.Vehicle => 0,
            MapMarkerKind.Impact => 1,
            MapMarkerKind.Periapsis => 2,
            MapMarkerKind.Apoapsis => 3,
            MapMarkerKind.ReferenceChange => 4,
            _ => 5,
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

            int hold = _model.AscentEngaged ? -1 : (int)_model.HoldMode;
            if (hold != _lastHold)
            {
                _lastHold = hold;
                _view.SetText(MapText.StripHold, _model.AscentEngaged ? "ASCENT" : HoldTable.LabelOf(_model.HoldMode));
            }

            HudAttitude attitude = _model.Attitude;
            _view.SetBall(HudBall.Pose(attitude, _model.HasVehicle && !_model.VehicleLost, _model.HoldMode));
        }
    }
}

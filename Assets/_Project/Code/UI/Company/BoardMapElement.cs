using System;
using System.Collections.Generic;
using Spatium.Gameplay.Company.Board;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The Board's map (year-one UX §2.2; S8 T4): the Earth at true size with its day and night, and what the company has in orbit —
    /// each orbit a line (the far half dimmer, and hidden where the Earth covers it), each satellite a diamond with its name on a
    /// leader, a spent stage a dot, the launch site a ring. A flat drawing (Painter2D) of the read model's positions, seen from a fixed
    /// height above the equator with the Sun a fixed angle off the line of sight, so the lit side always faces the same way. It is
    /// painted only when what it shows changes — never per frame — and decides nothing: it draws what it is given and says what was
    /// clicked. Markers are not to scale; orbits are.
    /// </summary>
    public sealed class BoardMapElement : VisualElement
    {
        /// <summary>Panel pixels: the frame's margin, a marker's half size, how near a click must be, a label's distance from its marker.</summary>
        const float Margin = 28f, MarkerHalf = 6f, StageHalf = 3f, PickRadius = 14f, Leader = 20f, SelectedRing = 12f;

        /// <summary>The far half of an orbit, against the near half (UX §2.2).</summary>
        const float FarOpacity = 0.45f;

        /// <summary>Points the day-night line and the limb are drawn with.</summary>
        const int TerminatorPoints = 24;

        static readonly CustomStyleProperty<Color> AccentProperty = new CustomStyleProperty<Color>("--accent");
        static readonly CustomStyleProperty<Color> LineProperty = new CustomStyleProperty<Color>("--line-strong");
        static readonly CustomStyleProperty<Color> MarkerProperty = new CustomStyleProperty<Color>("--marker");
        static readonly CustomStyleProperty<Color> DayProperty = new CustomStyleProperty<Color>("--map-day");
        static readonly CustomStyleProperty<Color> NightProperty = new CustomStyleProperty<Color>("--map-night");

        readonly KeyedRows<Label> _labels;
        readonly Label _siteLabel;
        BoardMapView _map;
        IReadOnlyList<string> _names = Array.Empty<string>();
        Vector2[] _at = new Vector2[8];
        float[] _depth = new float[8];
        string _selected = string.Empty;
        bool _running;
        float _elevation, _sunOffset, _nearest = 1.6f, _furthest = 12f;
        Vector3 _right, _up, _towards;
        Vector2 _centre;
        float _scale;
        Color _accent = new Color(0.357f, 0.761f, 0.812f), _line = new Color(0.353f, 0.404f, 0.459f), _marker = new Color(0.85f, 0.87f, 0.89f),
            _day = new Color(0.09f, 0.2f, 0.3f), _night = new Color(0.03f, 0.06f, 0.1f);

        /// <summary>A marker was clicked (its key), or empty space (an empty key).</summary>
        public event Action<string> Picked;

        public BoardMapElement()
        {
            AddToClassList("board-map");
            _labels = new KeyedRows<Label>(this, NewLabel);
            _siteLabel = NewLabel();
            _siteLabel.AddToClassList("board-map-label--site");
            Add(_siteLabel);
            generateVisualContent += Paint;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
            RegisterCallback<GeometryChangedEvent>(_ => Place());
            RegisterCallback<PointerDownEvent>(OnPointerDown);
        }

        /// <summary>How the map is seen (rad, Earth radii): once, from the Board's settings.</summary>
        public void SetLook(float viewElevation, float sunOffset, float nearestEdge, float furthestEdge)
        {
            _elevation = viewElevation;
            _sunOffset = sunOffset;
            _nearest = nearestEdge;
            _furthest = furthestEdge;
        }

        /// <summary>The map on a day, a name an asset (in the map's order; empty for none), and the launch site's name.</summary>
        public void Set(BoardMapView map, IReadOnlyList<string> names, string siteName)
        {
            _map = map;
            _names = names;
            _siteLabel.text = siteName;
            if (_at.Length < map.Assets.Count)
            {
                _at = new Vector2[map.Assets.Count * 2];
                _depth = new float[map.Assets.Count * 2];
            }

            Place();
        }

        public void SetSelected(string key)
        {
            _selected = key ?? string.Empty;
            Place();
        }

        /// <summary>While time runs the markers go: a satellite turns round the Earth many times a second of the run, so only its orbit is drawn.</summary>
        public void SetRunning(bool running)
        {
            if (running != _running)
            {
                _running = running;
                Place();
            }
        }

        static Label NewLabel()
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList("board-map-label");
            return label;
        }

        void OnStyle(CustomStyleResolvedEvent e)
        {
            if (e.customStyle.TryGetValue(AccentProperty, out Color accent)) _accent = accent;
            if (e.customStyle.TryGetValue(LineProperty, out Color line)) _line = line;
            if (e.customStyle.TryGetValue(MarkerProperty, out Color marker)) _marker = marker;
            if (e.customStyle.TryGetValue(DayProperty, out Color day)) _day = day;
            if (e.customStyle.TryGetValue(NightProperty, out Color night)) _night = night;
            MarkDirtyRepaint();
        }

        // ------------------------------------------------------------------ where things are on the panel

        Vector2 Project(float x, float y, float z, out float depth)
        {
            depth = x * _towards.x + y * _towards.y + z * _towards.z;
            return new Vector2(_centre.x + (x * _right.x + y * _right.y + z * _right.z) * _scale, _centre.y - (x * _up.x + y * _up.y + z * _up.z) * _scale);
        }

        bool BehindTheEarth(Vector2 at, float depth) => depth < 0f && (at - _centre).sqrMagnitude < _scale * _scale;

        /// <summary>The view, every marker's place and its label's — when the map, the selection or the element's size changed.</summary>
        void Place()
        {
            MarkDirtyRepaint();
            Rect area = contentRect;
            if (_map == null || float.IsNaN(area.width) || area.width <= 2f * Margin || area.height <= 2f * Margin)
            {
                return;
            }

            // The line of sight stands a fixed angle round from the Sun, a fixed height above the equator.
            float azimuth = Mathf.Atan2(_map.SunY, _map.SunX) - _sunOffset;
            float cosE = Mathf.Cos(_elevation), sinE = Mathf.Sin(_elevation), cosA = Mathf.Cos(azimuth), sinA = Mathf.Sin(azimuth);
            _towards = new Vector3(cosE * cosA, cosE * sinA, sinE);
            _right = new Vector3(-sinA, cosA, 0f);
            _up = new Vector3(-sinE * cosA, -sinE * sinA, cosE);
            _centre = area.center;
            _scale = (0.5f * Mathf.Min(area.width, area.height) - Margin) / Mathf.Clamp(_map.Reach * 1.2f, _nearest, _furthest);

            _labels.Begin();
            for (int i = 0; i < _map.Assets.Count; i++)
            {
                MapAsset asset = _map.Assets[i];
                _at[i] = Project(asset.X, asset.Y, asset.Z, out _depth[i]);
                bool selected = asset.Key == _selected;
                string name = i < _names.Count ? _names[i] : string.Empty;
                // A satellite carries its name; a spent stage only while it is the one selected.
                if (_running || string.IsNullOrEmpty(name) || BehindTheEarth(_at[i], _depth[i]) || (asset.Kind != MapAssetKind.Satellite && !selected))
                {
                    continue;
                }

                Label label = _labels.Row(asset.Key);
                label.text = name;
                label.EnableInClassList("board-map-label--selected", selected);
                PlaceLabel(label, _at[i], asset.Kind == MapAssetKind.Satellite ? 1f : -1f);
            }

            _labels.End();
            Vector2 site = Project(_map.SiteX, _map.SiteY, _map.SiteZ, out float siteDepth);
            bool siteShown = siteDepth >= 0f && !string.IsNullOrEmpty(_siteLabel.text);
            _siteLabel.style.display = siteShown ? DisplayStyle.Flex : DisplayStyle.None;
            if (siteShown)
            {
                PlaceLabel(_siteLabel, site, 1f);
            }
        }

        /// <summary>A label stands off its marker, away from the Earth's centre (a spent stage's the other way round its orbit, so two on one spot do not overprint).</summary>
        void PlaceLabel(Label label, Vector2 marker, float side)
        {
            Vector2 away = marker - _centre;
            away = away.sqrMagnitude < 1f ? Vector2.up * -1f : away.normalized;
            Vector2 anchor = marker + away * Leader + new Vector2(0f, side < 0f ? 18f : 0f);
            label.style.left = anchor.x;
            label.style.top = anchor.y;
            label.style.translate = new Translate(Length.Percent(away.x < 0f ? -100f : 0f), Length.Percent(-50f));
        }

        // ------------------------------------------------------------------ the drawing

        void Paint(MeshGenerationContext context)
        {
            if (_map == null || _scale <= 0f)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            for (int i = 0; i < _map.Assets.Count; i++)
            {
                Orbit(painter, _map.Assets[i], false);
            }

            Earth(painter);
            for (int i = 0; i < _map.Assets.Count; i++)
            {
                Orbit(painter, _map.Assets[i], true);
            }

            Vector2 site = Project(_map.SiteX, _map.SiteY, _map.SiteZ, out float siteDepth);
            if (siteDepth >= 0f)
            {
                painter.strokeColor = _marker;
                painter.lineWidth = 1.5f;
                painter.BeginPath();
                painter.Arc(site, 4f, 0f, 360f);
                painter.Stroke();
                Leaderline(painter, site, _marker);
            }

            if (_running)
            {
                return;
            }

            for (int i = 0; i < _map.Assets.Count; i++)
            {
                MapAsset asset = _map.Assets[i];
                if (BehindTheEarth(_at[i], _depth[i]))
                {
                    continue;
                }

                bool selected = asset.Key == _selected;
                if (asset.Kind == MapAssetKind.Satellite)
                {
                    Diamond(painter, _at[i], MarkerHalf);
                    Leaderline(painter, _at[i], _accent);
                }
                else
                {
                    painter.fillColor = new Color(_accent.r, _accent.g, _accent.b, 0.7f);
                    painter.BeginPath();
                    painter.Arc(_at[i], StageHalf, 0f, 360f);
                    painter.Fill();
                }

                if (selected)
                {
                    painter.strokeColor = _accent;
                    painter.lineWidth = 1.5f;
                    painter.BeginPath();
                    painter.Arc(_at[i], SelectedRing, 0f, 360f);
                    painter.Stroke();
                }
            }
        }

        /// <summary>One half of an orbit: the far one dim (drawn before the Earth, which covers what is behind it), the near one full.</summary>
        void Orbit(Painter2D painter, MapAsset asset, bool near)
        {
            float[] path = asset.Path;
            int points = path.Length / 3;
            bool selected = asset.Key == _selected;
            painter.strokeColor = new Color(_accent.r, _accent.g, _accent.b, (near ? 1f : FarOpacity) * (asset.Kind == MapAssetKind.Satellite || selected ? 1f : 0.55f));
            painter.lineWidth = selected ? 2.5f : 1.5f;
            bool drawing = false;
            for (int p = 0; p <= points; p++)
            {
                int k = 3 * (p % points);
                Vector2 at = Project(path[k], path[k + 1], path[k + 2], out float depth);
                if (depth >= 0f != near)
                {
                    if (drawing)
                    {
                        painter.LineTo(at);
                        painter.Stroke();
                        drawing = false;
                    }

                    continue;
                }

                if (!drawing)
                {
                    painter.BeginPath();
                    painter.MoveTo(at);
                    drawing = true;
                }
                else
                {
                    painter.LineTo(at);
                }
            }

            if (drawing)
            {
                painter.Stroke();
            }
        }

        /// <summary>The Earth: its lit disc, the night over the half the Sun does not reach, the limb.</summary>
        void Earth(Painter2D painter)
        {
            painter.fillColor = _day;
            painter.BeginPath();
            painter.Arc(_centre, _scale, 0f, 360f);
            painter.Fill();

            var sun = new Vector3(_map.SunX, _map.SunY, _map.SunZ);
            Vector3 limbAxis = Vector3.Cross(sun, _towards);
            if (limbAxis.sqrMagnitude > 1e-6f)
            {
                // The day-night line meets the limb at ±a. Its visible half runs from +a to −a over the side facing us; the night's
                // edge comes back along the limb through the point of it furthest from the Sun.
                Vector3 a = limbAxis.normalized, b = Vector3.Cross(sun, a).normalized, m = Vector3.Cross(_towards, a).normalized;
                if (Vector3.Dot(b, _towards) < 0f) b = -b;
                if (Vector3.Dot(m, sun) > 0f) m = -m;
                painter.fillColor = _night;
                painter.BeginPath();
                for (int i = 0; i <= TerminatorPoints; i++)
                {
                    float angle = Mathf.PI * i / TerminatorPoints;
                    Vector3 on = a * Mathf.Cos(angle) + b * Mathf.Sin(angle);
                    Vector2 at = Project(on.x, on.y, on.z, out _);
                    if (i == 0) painter.MoveTo(at);
                    else painter.LineTo(at);
                }

                for (int i = 1; i < TerminatorPoints; i++)
                {
                    float angle = Mathf.PI - Mathf.PI * i / TerminatorPoints;
                    Vector3 on = a * Mathf.Cos(angle) + m * Mathf.Sin(angle);
                    painter.LineTo(Project(on.x, on.y, on.z, out _));
                }

                painter.ClosePath();
                painter.Fill();
            }
            else if (Vector3.Dot(sun, _towards) < 0f)
            {
                painter.fillColor = _night;
                painter.BeginPath();
                painter.Arc(_centre, _scale, 0f, 360f);
                painter.Fill();
            }

            painter.strokeColor = _line;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.Arc(_centre, _scale, 0f, 360f);
            painter.Stroke();
        }

        void Diamond(Painter2D painter, Vector2 at, float half)
        {
            painter.strokeColor = _accent;
            painter.fillColor = _night;
            painter.lineWidth = 1.5f;
            painter.BeginPath();
            painter.MoveTo(at + new Vector2(0f, -half));
            painter.LineTo(at + new Vector2(half, 0f));
            painter.LineTo(at + new Vector2(0f, half));
            painter.LineTo(at + new Vector2(-half, 0f));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }

        void Leaderline(Painter2D painter, Vector2 marker, Color colour)
        {
            Vector2 away = marker - _centre;
            away = away.sqrMagnitude < 1f ? Vector2.up * -1f : away.normalized;
            painter.strokeColor = new Color(colour.r, colour.g, colour.b, 0.5f);
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(marker + away * (MarkerHalf + 2f));
            painter.LineTo(marker + away * (Leader - 3f));
            painter.Stroke();
        }

        // ------------------------------------------------------------------ picking

        /// <summary>The marker under the pointer; where several share a spot (a satellite and the stage that left it), each click takes the next.</summary>
        void OnPointerDown(PointerDownEvent e)
        {
            if (_map == null || _running || e.button != 0)
            {
                return;
            }

            Vector2 at = e.localPosition;
            int first = -1, afterSelected = -1;
            bool passedSelected = false;
            for (int i = 0; i < _map.Assets.Count; i++)
            {
                if ((_at[i] - at).sqrMagnitude > PickRadius * PickRadius || BehindTheEarth(_at[i], _depth[i]))
                {
                    continue;
                }

                if (first < 0) first = i;
                if (passedSelected && afterSelected < 0) afterSelected = i;
                passedSelected |= _map.Assets[i].Key == _selected;
            }

            int picked = afterSelected >= 0 ? afterSelected : first;
            Picked?.Invoke(picked >= 0 ? _map.Assets[picked].Key : string.Empty);
        }
    }
}

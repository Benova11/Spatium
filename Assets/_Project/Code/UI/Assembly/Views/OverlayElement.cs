using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The work area's vector overlay (vehicle-assembly UX §2.2, §7): the height ruler along the stack (1 m ticks, 10 m long
    /// ticks, the hall's clear height dashed), the centre glyphs and the dotted CoM track, all in panel space, constant widths,
    /// over a 1 px dark halo. Fixed-size buffers: a frame's update allocates nothing.
    /// </summary>
    public sealed class OverlayElement : VisualElement
    {
        const int MaxTicks = 512;
        const int MaxMarkers = 32;
        const int MaxTrack = 32;
        const float Radius = 7f;

        static readonly Color Halo = new Color(0f, 0f, 0f, 0.6f);
        static readonly Color Marker = new Color(0.847f, 0.871f, 0.894f);
        static readonly Color Caution = new Color(0.89f, 0.651f, 0.231f);
        static readonly Color Secondary = new Color(0.604f, 0.647f, 0.694f);
        static readonly Color Subtle = new Color(0.353f, 0.404f, 0.459f);

        readonly float[] _tickY = new float[MaxTicks];
        readonly bool[] _tickMajor = new bool[MaxTicks];
        readonly Vector2[] _markerAt = new Vector2[MaxMarkers];
        readonly Vector2[] _markerDir = new Vector2[MaxMarkers];
        readonly OverlayGlyph[] _markerGlyph = new OverlayGlyph[MaxMarkers];
        readonly bool[] _markerCaution = new bool[MaxMarkers];
        readonly Vector2[] _track = new Vector2[MaxTrack];
        int _ticks, _markers, _trackCount;
        float _rulerX, _rulerTop, _rulerBottom, _hallY = float.NaN;
        bool _ruler;

        public OverlayElement()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("overlay-element");
            generateVisualContent += Draw;
        }

        /// <summary>Clears the frame's content.</summary>
        public void Begin()
        {
            _ticks = _markers = _trackCount = 0;
            _ruler = false;
            _hallY = float.NaN;
        }

        /// <summary>The ruler's spine at <paramref name="x"/> from the datum (<paramref name="bottom"/>) up to <paramref name="top"/>.</summary>
        public void SetRuler(float x, float bottom, float top, float hallY)
        {
            _ruler = true;
            _rulerX = x;
            _rulerBottom = bottom;
            _rulerTop = top;
            _hallY = hallY;
        }

        public void AddTick(float y, bool major)
        {
            if (_ticks < MaxTicks)
            {
                _tickY[_ticks] = y;
                _tickMajor[_ticks] = major;
                _ticks++;
            }
        }

        /// <summary>A glyph at <paramref name="at"/>; <paramref name="direction"/> is the thrust arrow's screen direction for the CoT.</summary>
        public void AddMarker(OverlayGlyph glyph, Vector2 at, Vector2 direction, bool caution)
        {
            if (_markers < MaxMarkers)
            {
                _markerGlyph[_markers] = glyph;
                _markerAt[_markers] = at;
                _markerDir[_markers] = direction;
                _markerCaution[_markers] = caution;
                _markers++;
            }
        }

        public void AddTrackPoint(Vector2 at)
        {
            if (_trackCount < MaxTrack)
            {
                _track[_trackCount++] = at;
            }
        }

        public void Commit() => MarkDirtyRepaint();

        void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            if (_ruler)
            {
                DrawRuler(p, Halo, 3f);
                DrawRuler(p, Secondary, 1f);
            }

            DrawTrack(p);
            for (int i = 0; i < _markers; i++)
            {
                Color colour = _markerCaution[i] ? Caution : Marker;
                DrawGlyph(p, _markerGlyph[i], _markerAt[i], _markerDir[i], Halo, 3f);
                DrawGlyph(p, _markerGlyph[i], _markerAt[i], _markerDir[i], colour, 1.5f);
            }
        }

        void DrawRuler(Painter2D p, Color colour, float width)
        {
            p.strokeColor = colour;
            p.lineWidth = width;
            p.BeginPath();
            p.MoveTo(new Vector2(_rulerX, _rulerBottom));
            p.LineTo(new Vector2(_rulerX, _rulerTop));
            for (int i = 0; i < _ticks; i++)
            {
                float length = _tickMajor[i] ? 10f : 4f;
                p.MoveTo(new Vector2(_rulerX, _tickY[i]));
                p.LineTo(new Vector2(_rulerX + length, _tickY[i]));
            }

            p.Stroke();
            if (!float.IsNaN(_hallY) && width < 2f)
            {
                p.strokeColor = Subtle;
                p.BeginPath();
                for (float x = _rulerX; x < _rulerX + 160f; x += 6f)
                {
                    p.MoveTo(new Vector2(x, _hallY));
                    p.LineTo(new Vector2(x + 3f, _hallY));
                }

                p.Stroke();
            }
        }

        void DrawTrack(Painter2D p)
        {
            if (_trackCount < 2)
            {
                return;
            }

            p.strokeColor = Secondary;
            p.lineWidth = 1f;
            p.BeginPath();
            for (int i = 1; i < _trackCount; i++)
            {
                Vector2 a = _track[i - 1], b = _track[i];
                float length = (b - a).magnitude;
                Vector2 step = length > 0 ? (b - a) / length : Vector2.zero;
                for (float s = 0; s < length; s += 5f)
                {
                    p.MoveTo(a + step * s);
                    p.LineTo(a + step * Mathf.Min(length, s + 2f));
                }
            }

            p.Stroke();
        }

        static void DrawGlyph(Painter2D p, OverlayGlyph glyph, Vector2 c, Vector2 direction, Color colour, float width)
        {
            p.strokeColor = colour;
            p.fillColor = colour;
            p.lineWidth = width;
            switch (glyph)
            {
                case OverlayGlyph.ComWet:
                case OverlayGlyph.ComDry:
                    p.BeginPath();
                    p.Arc(c, Radius, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-Radius, 0f));
                    p.LineTo(c + new Vector2(Radius, 0f));
                    p.MoveTo(c + new Vector2(0f, -Radius));
                    p.LineTo(c + new Vector2(0f, Radius));
                    p.Stroke();
                    if (glyph == OverlayGlyph.ComWet && width < 2f)
                    {
                        // The drawing-office symbol: two opposite quarters filled.
                        Quarter(p, c, 270f, 360f);
                        Quarter(p, c, 90f, 180f);
                    }

                    break;
                case OverlayGlyph.Cot:
                    p.BeginPath();
                    p.Arc(c, 4f, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                    Vector2 d = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector2.up;
                    Vector2 tip = c + d * 28f, side = new Vector2(-d.y, d.x) * 4f;
                    p.BeginPath();
                    p.MoveTo(c + d * 4f);
                    p.LineTo(tip);
                    p.MoveTo(tip - d * 7f + side);
                    p.LineTo(tip);
                    p.LineTo(tip - d * 7f - side);
                    p.Stroke();
                    break;
                case OverlayGlyph.Cop:
                    p.BeginPath();
                    p.Arc(c, Radius, Angle.Degrees(0f), Angle.Degrees(360f));
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-Radius - 8f, -4f));
                    p.LineTo(c + new Vector2(-Radius - 3f, 0f));
                    p.LineTo(c + new Vector2(-Radius - 8f, 4f));
                    p.MoveTo(c + new Vector2(Radius + 8f, -4f));
                    p.LineTo(c + new Vector2(Radius + 3f, 0f));
                    p.LineTo(c + new Vector2(Radius + 8f, 4f));
                    p.Stroke();
                    break;
                default:
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(-5f, 0f));
                    p.LineTo(c + new Vector2(5f, 0f));
                    p.Stroke();
                    break;
            }
        }

        static void Quarter(Painter2D p, Vector2 c, float from, float to)
        {
            p.BeginPath();
            p.MoveTo(c);
            p.Arc(c, Radius, Angle.Degrees(from), Angle.Degrees(to));
            p.ClosePath();
            p.Fill();
        }
    }
}

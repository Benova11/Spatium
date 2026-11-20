using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The node gizmo (planning UX §3.2), drawn with the vector painter over the map in panel coordinates: six handles 18 px
    /// wide with the attitude ball's marker glyphs (PRO, RETRO, NRM, ANRM, RAD+, RAD−), the held handle pulled out on its
    /// spring with a ring, the hovered one ringed thinly, the Δv arrow (2 px, <c>text.primary</c>), and the hover ghost dot.
    /// Pick-through; repaints only when something moved.
    /// </summary>
    public sealed class GizmoElement : VisualElement
    {
        const int Handles = 6;
        const float HandleRadius = 9f;
        static readonly BallMarker[] Glyphs =
        {
            BallMarker.Prograde, BallMarker.Retrograde, BallMarker.Normal, BallMarker.AntiNormal, BallMarker.RadialOut, BallMarker.RadialIn,
        };

        static readonly Color Marker = new Color(0.847f, 0.871f, 0.894f);
        static readonly Color Accent = new Color(0.357f, 0.761f, 0.812f);
        static readonly Color Primary = new Color(0.902f, 0.918f, 0.933f);
        static readonly Color Plate = new Color(0.043f, 0.059f, 0.078f, 0.75f);

        readonly Vector2[] _handles = new Vector2[Handles];
        Vector2 _centre, _arrow, _pull, _hover;
        int _active = -1, _hovered = -1;
        bool _visible, _hoverShown;

        public GizmoElement()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            generateVisualContent += Draw;
        }

        /// <summary>Hides the gizmo.</summary>
        public void Hide()
        {
            if (_visible)
            {
                _visible = false;
                MarkDirtyRepaint();
            }
        }

        /// <summary>Shows the gizmo at <paramref name="centre"/> with its handles (panel pixels).</summary>
        public void Show(Vector2 centre, Vector2[] handles, int active, int hovered, Vector2 pull, Vector2 arrowEnd)
        {
            bool moved = !_visible || (centre - _centre).sqrMagnitude > 0.01f || (arrowEnd - _arrow).sqrMagnitude > 0.01f
                         || (pull - _pull).sqrMagnitude > 0.01f || active != _active || hovered != _hovered;
            for (int i = 0; i < Handles && !moved; i++)
            {
                moved = (handles[i] - _handles[i]).sqrMagnitude > 0.01f;
            }

            if (!moved)
            {
                return;
            }

            _visible = true;
            _centre = centre;
            _arrow = arrowEnd;
            _pull = pull;
            _active = active;
            _hovered = hovered;
            System.Array.Copy(handles, _handles, Handles);
            MarkDirtyRepaint();
        }

        /// <summary>The hover ghost dot (panel pixels), or none.</summary>
        public void SetHover(bool shown, Vector2 at)
        {
            if (shown == _hoverShown && (!shown || (at - _hover).sqrMagnitude < 0.01f))
            {
                return;
            }

            _hoverShown = shown;
            _hover = at;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            if (_hoverShown)
            {
                painter.fillColor = Accent;
                painter.BeginPath();
                painter.Arc(_hover, 4f, Angle.Degrees(0f), Angle.Degrees(360f));
                painter.Fill();
            }

            if (!_visible)
            {
                return;
            }

            painter.lineCap = LineCap.Butt;
            painter.strokeColor = new Color(Marker.r, Marker.g, Marker.b, 0.35f);
            painter.lineWidth = 1f;
            for (int i = 0; i < Handles; i++)
            {
                Vector2 at = i == _active ? _pull : _handles[i];
                painter.BeginPath();
                painter.MoveTo(_centre);
                painter.LineTo(at);
                painter.Stroke();
            }

            if ((_arrow - _centre).sqrMagnitude > 1f)
            {
                Vector2 direction = (_arrow - _centre).normalized;
                Vector2 side = new Vector2(-direction.y, direction.x);
                painter.strokeColor = Primary;
                painter.fillColor = Primary;
                painter.lineWidth = 2f;
                painter.BeginPath();
                painter.MoveTo(_centre);
                painter.LineTo(_arrow - direction * 6f);
                painter.Stroke();
                painter.BeginPath();
                painter.MoveTo(_arrow);
                painter.LineTo(_arrow - direction * 8f + side * 4f);
                painter.LineTo(_arrow - direction * 8f - side * 4f);
                painter.ClosePath();
                painter.Fill();
            }

            for (int i = 0; i < Handles; i++)
            {
                Vector2 at = i == _active ? _pull : _handles[i];
                painter.fillColor = Plate;
                painter.BeginPath();
                painter.Arc(at, HandleRadius + 2f, Angle.Degrees(0f), Angle.Degrees(360f));
                painter.Fill();
                MarkerGlyphs.Draw(painter, Glyphs[i], at, HandleRadius * 0.85f, i == _active || i == _hovered ? Accent : Marker, 1.5f);
                if (i == _active || i == _hovered)
                {
                    painter.strokeColor = Accent;
                    painter.lineWidth = i == _active ? 3f : 1f;
                    painter.BeginPath();
                    painter.Arc(at, HandleRadius + 4f, Angle.Degrees(0f), Angle.Degrees(360f));
                    painter.ClosePath();
                    painter.Stroke();
                }
            }
        }
    }
}

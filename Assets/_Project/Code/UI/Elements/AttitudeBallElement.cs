using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>The ball's direction markers (UX spec §2.2; planning UX §2.2, §4.2), in drawing order.</summary>
    public enum BallMarker
    {
        None = -1,
        Prograde,
        Retrograde,
        Normal,
        AntiNormal,
        RadialOut,
        RadialIn,

        /// <summary>The next node's remaining Δv (open square + crosshair, accent).</summary>
        Manoeuvre,

        /// <summary>Towards the target (diamond).</summary>
        Target,

        /// <summary>Away from the target (diamond with an X).</summary>
        AntiTarget,
    }

    /// <summary>
    /// What the ball shows, as unit vectors in ball axes (x right, y up, z forward along the nose): the local east, north
    /// and up, and the prograde, normal and radial-out directions (their opposites are drawn too).
    /// </summary>
    public struct BallPose
    {
        public Vector3 East;
        public Vector3 North;
        public Vector3 Up;
        public Vector3 Prograde;
        public Vector3 Normal;
        public Vector3 Radial;
        public BallMarker Held;
        public bool Valid;

        /// <summary>The next node's remaining Δv direction (ball axes), when <see cref="ManoeuvreValid"/>.</summary>
        public Vector3 Manoeuvre;
        public bool ManoeuvreValid;

        /// <summary>The direction to the target (ball axes), when <see cref="TargetValid"/>.</summary>
        public Vector3 Target;
        public bool TargetValid;

        /// <summary>The direction markers mean something (there is a velocity to point along).</summary>
        public bool MarkersValid;

        public bool Approximately(in BallPose other, float epsilon) =>
            Valid == other.Valid && Held == other.Held && MarkersValid == other.MarkersValid
            && Near(East, other.East, epsilon) && Near(North, other.North, epsilon) && Near(Up, other.Up, epsilon)
            && Near(Prograde, other.Prograde, epsilon) && Near(Normal, other.Normal, epsilon) && Near(Radial, other.Radial, epsilon)
            && ManoeuvreValid == other.ManoeuvreValid && TargetValid == other.TargetValid
            && Near(Manoeuvre, other.Manoeuvre, epsilon) && Near(Target, other.Target, epsilon);

        static bool Near(Vector3 a, Vector3 b, float epsilon) => (a - b).sqrMagnitude < epsilon * epsilon;
    }

    /// <summary>
    /// The attitude sphere (UX spec §2.2), drawn with the vector painter as an orthographic view of the direction
    /// sphere along the nose: sky and ground hemispheres, horizon, pitch rings every 10°, meridians every 30°, the
    /// fixed waterline and roll index, a roll scale that turns with the horizon, and the six direction markers —
    /// off-ball markers clamped to the rim with an arrow, the held one ringed. Colours come from USS custom
    /// properties. Repaints only when the pose moves.
    /// </summary>
    public sealed class AttitudeBallElement : VisualElement
    {
        static readonly CustomStyleProperty<Color> SkyProperty = new CustomStyleProperty<Color>("--adi-sky");
        static readonly CustomStyleProperty<Color> GroundProperty = new CustomStyleProperty<Color>("--adi-ground");
        static readonly CustomStyleProperty<Color> LineProperty = new CustomStyleProperty<Color>("--adi-line");
        static readonly CustomStyleProperty<Color> HorizonProperty = new CustomStyleProperty<Color>("--adi-horizon");
        static readonly CustomStyleProperty<Color> MarkerProperty = new CustomStyleProperty<Color>("--adi-marker");
        static readonly CustomStyleProperty<Color> AccentProperty = new CustomStyleProperty<Color>("--adi-accent");
        static readonly CustomStyleProperty<Color> BezelProperty = new CustomStyleProperty<Color>("--adi-bezel");
        static readonly CustomStyleProperty<float> DetailProperty = new CustomStyleProperty<float>("--adi-detail");

        const int RingSamples = 96;
        const int RimSamples = 48;

        Color _sky = new Color(0.212f, 0.314f, 0.416f);
        Color _ground = new Color(0.353f, 0.278f, 0.2f);
        Color _line = new Color(0.353f, 0.404f, 0.459f);
        Color _horizon = new Color(0.902f, 0.918f, 0.933f);
        Color _marker = new Color(0.847f, 0.871f, 0.894f);
        Color _accent = new Color(0.357f, 0.761f, 0.812f);
        Color _bezel = new Color(0.043f, 0.059f, 0.078f, 0.7f);
        float _detail = 1f;
        BallPose _pose;

        // Pitch-ring labels at ±30° and ±60° (spec §2.2), placed along the meridian under the nose.
        static readonly float[] LabelledRings = { 30f, 60f, -30f, -60f };
        static readonly string[] RingLabels = { "30", "60", "30", "60" };
        readonly Label[] _ringLabels = new Label[4];

        public AttitudeBallElement()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("attitude-ball");
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
            RegisterCallback<GeometryChangedEvent>(_ => PlaceRingLabels());
            for (int i = 0; i < _ringLabels.Length; i++)
            {
                var label = new Label(RingLabels[i]) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("adi-ring-label");
                label.style.position = Position.Absolute;
                Add(label);
                _ringLabels[i] = label;
            }
        }

        public void SetPose(in BallPose pose)
        {
            if (pose.Approximately(_pose, 0.0004f))
            {
                return;
            }

            _pose = pose;
            MarkDirtyRepaint();
            PlaceRingLabels();
        }

        void PlaceRingLabels()
        {
            Rect rect = contentRect;
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f - 11f * _detail;
            var centre = new Vector2(rect.x + rect.width * 0.5f, rect.y + rect.height * 0.5f);
            Vector3 up = _pose.Up;
            Vector3 level = Vector3.forward - up * Vector3.Dot(Vector3.forward, up);
            level = level.sqrMagnitude > 1e-6f ? level.normalized : _pose.North;
            bool shown = _pose.Valid && _detail >= 0.75f && radius > 20f;
            for (int i = 0; i < _ringLabels.Length; i++)
            {
                float elevation = LabelledRings[i] * Mathf.Deg2Rad;
                Vector3 d = up * Mathf.Sin(elevation) + level * Mathf.Cos(elevation);
                bool visible = shown && d.z > 0.15f;
                _ringLabels[i].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (visible)
                {
                    Vector2 p = Project(centre, radius, d);
                    _ringLabels[i].style.translate = new Translate(p.x + 3f, p.y - 7f);
                }
            }
        }

        void OnStyle(CustomStyleResolvedEvent e)
        {
            ICustomStyle style = e.customStyle;
            style.TryGetValue(SkyProperty, out _sky);
            style.TryGetValue(GroundProperty, out _ground);
            style.TryGetValue(LineProperty, out _line);
            style.TryGetValue(HorizonProperty, out _horizon);
            style.TryGetValue(MarkerProperty, out _marker);
            style.TryGetValue(AccentProperty, out _accent);
            style.TryGetValue(BezelProperty, out _bezel);
            if (!style.TryGetValue(DetailProperty, out _detail))
            {
                _detail = 1f;
            }

            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            float size = Mathf.Min(rect.width, rect.height);
            if (size < 8f)
            {
                return;
            }

            var centre = new Vector2(rect.x + rect.width * 0.5f, rect.y + rect.height * 0.5f);
            float radius = size * 0.5f - 11f * _detail;
            Painter2D painter = context.painter2D;

            Disc(painter, centre, radius + 10f * _detail, _bezel);
            if (!_pose.Valid)
            {
                Disc(painter, centre, radius, _ground * new Color(1, 1, 1, 0.35f));
                Waterline(painter, centre, radius);
                return;
            }

            Hemispheres(painter, centre, radius);
            if (_detail >= 0.75f)
            {
                PitchRings(painter, centre, radius);
                Meridians(painter, centre, radius);
            }

            Horizon(painter, centre, radius);
            Circle(painter, centre, radius, _line, 1.5f);
            RollScale(painter, centre, radius);
            if (_pose.MarkersValid)
            {
                Markers(painter, centre, radius);
            }

            if (_pose.TargetValid)
            {
                Marker(painter, centre, radius, _pose.Target, BallMarker.Target);
                Marker(painter, centre, radius, -_pose.Target, BallMarker.AntiTarget);
            }

            if (_pose.ManoeuvreValid)
            {
                Marker(painter, centre, radius, _pose.Manoeuvre, BallMarker.Manoeuvre);
            }

            Waterline(painter, centre, radius);
        }

        Vector2 Project(Vector2 centre, float radius, Vector3 direction) =>
            new Vector2(centre.x + direction.x * radius, centre.y - direction.y * radius);

        void Hemispheres(Painter2D painter, Vector2 centre, float radius)
        {
            Vector3 up = _pose.Up;
            Vector3 forward = Vector3.forward;
            Vector3 a = Vector3.Cross(up, forward);
            if (a.sqrMagnitude < 1e-8f)
            {
                // Looking straight up or down: one hemisphere fills the ball.
                Disc(painter, centre, radius, up.z > 0 ? _sky : _ground);
                return;
            }

            Disc(painter, centre, radius, _ground);
            a.Normalize();
            Vector3 b = Vector3.Cross(up, a);
            if (b.z < 0)
            {
                b = -b;
            }

            painter.fillColor = _sky;
            painter.BeginPath();
            for (int i = 0; i <= RingSamples / 2; i++)
            {
                float theta = Mathf.PI * i / (RingSamples / 2);
                Vector2 p = Project(centre, radius, a * Mathf.Cos(theta) + b * Mathf.Sin(theta));
                if (i == 0) painter.MoveTo(p); else painter.LineTo(p);
            }

            // Back along the rim from −a to a, through the side the zenith leans to.
            float start = Mathf.Atan2(-a.y, -a.x);
            float sky = Mathf.Atan2(up.y, up.x);
            float sweep = Mathf.DeltaAngle(start * Mathf.Rad2Deg, sky * Mathf.Rad2Deg) >= 0 ? Mathf.PI : -Mathf.PI;
            for (int i = 1; i <= RimSamples; i++)
            {
                float phi = start + sweep * i / RimSamples;
                painter.LineTo(new Vector2(centre.x + Mathf.Cos(phi) * radius, centre.y - Mathf.Sin(phi) * radius));
            }

            painter.ClosePath();
            painter.Fill();
        }

        void Horizon(Painter2D painter, Vector2 centre, float radius)
        {
            SmallCircle(painter, centre, radius, 0f, _horizon, 2f * Mathf.Max(0.75f, _detail));
        }

        void PitchRings(Painter2D painter, Vector2 centre, float radius)
        {
            Color ring = _line;
            Color major = new Color(_line.r, _line.g, _line.b, Mathf.Min(1f, _line.a * 1.6f));
            for (int degrees = -80; degrees <= 80; degrees += 10)
            {
                if (degrees != 0)
                {
                    SmallCircle(painter, centre, radius, degrees * Mathf.Deg2Rad, degrees % 30 == 0 ? major : ring, degrees % 30 == 0 ? 1.25f : 0.75f);
                }
            }
        }

        /// <summary>The circle of directions at elevation <paramref name="elevation"/> above the local horizon.</summary>
        void SmallCircle(Painter2D painter, Vector2 centre, float radius, float elevation, Color colour, float width)
        {
            Vector3 up = _pose.Up;
            Vector3 a = _pose.North;
            Vector3 b = _pose.East;
            float sin = Mathf.Sin(elevation), cos = Mathf.Cos(elevation);
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.lineCap = LineCap.Round;
            painter.BeginPath();
            bool drawing = false;
            for (int i = 0; i <= RingSamples; i++)
            {
                float t = Mathf.PI * 2f * i / RingSamples;
                Vector3 d = up * sin + (a * Mathf.Cos(t) + b * Mathf.Sin(t)) * cos;
                drawing = Visit(painter, centre, radius, d, drawing);
            }

            painter.Stroke();
        }

        void Meridians(Painter2D painter, Vector2 centre, float radius)
        {
            painter.strokeColor = _line;
            painter.lineWidth = 0.75f;
            painter.BeginPath();
            for (int degrees = 0; degrees < 360; degrees += 30)
            {
                float azimuth = degrees * Mathf.Deg2Rad;
                Vector3 h = _pose.North * Mathf.Cos(azimuth) + _pose.East * Mathf.Sin(azimuth);
                bool drawing = false;
                // From 80° above to 80° below: the poles stay clean.
                for (int i = 0; i <= 32; i++)
                {
                    float elevation = Mathf.Lerp(80f, -80f, i / 32f) * Mathf.Deg2Rad;
                    Vector3 d = _pose.Up * Mathf.Sin(elevation) + h * Mathf.Cos(elevation);
                    drawing = Visit(painter, centre, radius, d, drawing);
                }
            }

            painter.Stroke();
        }

        /// <summary>Extends the current polyline to a direction when it faces the viewer; breaks it when it does not.</summary>
        bool Visit(Painter2D painter, Vector2 centre, float radius, Vector3 d, bool drawing)
        {
            if (d.z <= 0f)
            {
                return false;
            }

            Vector2 p = Project(centre, radius, d);
            if (drawing) painter.LineTo(p); else painter.MoveTo(p);
            return true;
        }

        void RollScale(Painter2D painter, Vector2 centre, float radius)
        {
            Vector3 up = _pose.Up;
            float zenith = new Vector2(up.x, up.y).sqrMagnitude > 1e-6f ? Mathf.Atan2(up.y, up.x) : Mathf.PI * 0.5f;
            painter.strokeColor = _marker;
            painter.lineCap = LineCap.Butt;
            float[] ticks = RollTicks;
            for (int i = 0; i < ticks.Length; i++)
            {
                float phi = zenith + ticks[i] * Mathf.Deg2Rad;
                bool major = Mathf.Abs(ticks[i]) % 30f < 0.1f;
                float inner = radius + 2f, outer = radius + (major ? 9f : 5f) * _detail;
                var direction = new Vector2(Mathf.Cos(phi), -Mathf.Sin(phi));
                painter.lineWidth = major ? 1.5f : 1f;
                painter.BeginPath();
                painter.MoveTo(centre + direction * inner);
                painter.LineTo(centre + direction * outer);
                painter.Stroke();
            }

            // The fixed roll index on the bezel at the vehicle's top, pointing in at the scale (clear of the markers).
            float size = 4.5f * _detail;
            float tip = centre.y - radius - 1.5f;
            float bottom = tip - size * 2.2f;
            painter.fillColor = _accent;
            painter.BeginPath();
            painter.MoveTo(new Vector2(centre.x, tip));
            painter.LineTo(new Vector2(centre.x - size, bottom));
            painter.LineTo(new Vector2(centre.x + size, bottom));
            painter.ClosePath();
            painter.Fill();
        }

        static readonly float[] RollTicks = { 0f, -10f, 10f, -20f, 20f, -30f, 30f, -45f, 45f, -60f, 60f, -90f, 90f };

        void Markers(Painter2D painter, Vector2 centre, float radius)
        {
            Marker(painter, centre, radius, _pose.Prograde, BallMarker.Prograde);
            Marker(painter, centre, radius, -_pose.Prograde, BallMarker.Retrograde);
            Marker(painter, centre, radius, _pose.Normal, BallMarker.Normal);
            Marker(painter, centre, radius, -_pose.Normal, BallMarker.AntiNormal);
            Marker(painter, centre, radius, _pose.Radial, BallMarker.RadialOut);
            Marker(painter, centre, radius, -_pose.Radial, BallMarker.RadialIn);
        }

        void Marker(Painter2D painter, Vector2 centre, float radius, Vector3 direction, BallMarker kind)
        {
            float size = 7f * _detail;
            bool held = _pose.Held == kind;
            Color colour = kind == BallMarker.Manoeuvre ? _accent : _marker;
            Vector2 at;
            if (direction.z > 0f)
            {
                at = Project(centre, radius, direction);
            }
            else
            {
                // Behind the viewer: clamped inside the rim, dimmed, with an arrow pointing out to where it is.
                var flat = new Vector2(direction.x, -direction.y);
                flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector2.up;
                at = centre + flat * (radius - size - 2f);
                colour.a *= 0.55f;
                Vector2 tip = centre + flat * (radius + 8f * _detail);
                Vector2 side = new Vector2(-flat.y, flat.x) * (3.5f * _detail);
                Vector2 bottom = centre + flat * (radius + 2.5f);
                painter.fillColor = colour;
                painter.BeginPath();
                painter.MoveTo(tip);
                painter.LineTo(bottom + side);
                painter.LineTo(bottom - side);
                painter.ClosePath();
                painter.Fill();
            }

            if (held)
            {
                Circle(painter, at, size + 5f * _detail, _accent, 3f);
            }

            MarkerGlyphs.Draw(painter, kind, at, size, colour, 1.5f);
        }

        void Waterline(Painter2D painter, Vector2 centre, float radius)
        {
            float u = radius * 0.11f;
            painter.strokeColor = _accent;
            painter.lineWidth = 2.5f;
            painter.lineJoin = LineJoin.Miter;
            painter.lineCap = LineCap.Butt;
            painter.BeginPath();
            painter.MoveTo(new Vector2(centre.x - u * 2.2f, centre.y));
            painter.LineTo(new Vector2(centre.x - u, centre.y));
            painter.LineTo(new Vector2(centre.x - u * 0.5f, centre.y + u * 0.6f));
            painter.LineTo(new Vector2(centre.x, centre.y));
            painter.LineTo(new Vector2(centre.x + u * 0.5f, centre.y + u * 0.6f));
            painter.LineTo(new Vector2(centre.x + u, centre.y));
            painter.LineTo(new Vector2(centre.x + u * 2.2f, centre.y));
            painter.Stroke();
        }

        static void Disc(Painter2D painter, Vector2 centre, float radius, Color colour)
        {
            painter.fillColor = colour;
            painter.BeginPath();
            painter.Arc(centre, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.ClosePath();
            painter.Fill();
        }

        static void Circle(Painter2D painter, Vector2 centre, float radius, Color colour, float width)
        {
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.Arc(centre, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.ClosePath();
            painter.Stroke();
        }
    }
}

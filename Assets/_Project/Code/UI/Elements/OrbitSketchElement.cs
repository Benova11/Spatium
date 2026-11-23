using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The cockpit ORBIT page's sketch (return UX §11.2): the reference body as a disc, the orbit as the ellipse its apsides make, and
    /// the vehicle's place on it, periapsis to the right. Drawing only: the apsides, altitude and the climbing side come from the HUD
    /// read model; the place on the ellipse is the conic's radius equation read backwards for the picture. An open orbit (no
    /// apoapsis) draws the body and the vehicle only. Colours from USS (<c>--sketch-body</c>, <c>--sketch-orbit</c>, <c>--sketch-vehicle</c>).
    /// </summary>
    public sealed class OrbitSketchElement : VisualElement
    {
        static readonly CustomStyleProperty<Color> BodyProperty = new CustomStyleProperty<Color>("--sketch-body");
        static readonly CustomStyleProperty<Color> OrbitProperty = new CustomStyleProperty<Color>("--sketch-orbit");
        static readonly CustomStyleProperty<Color> VehicleProperty = new CustomStyleProperty<Color>("--sketch-vehicle");
        const int Samples = 96;

        /// <summary>The drawn body's largest share of the periapsis radius (keeps a visible gap under a low orbit).</summary>
        const double BodyShare = 0.78;

        Color _body = new Color(0.21f, 0.31f, 0.42f);
        Color _orbit = new Color(0.85f, 0.87f, 0.89f);
        Color _vehicle = new Color(0.36f, 0.76f, 0.81f);
        double _radius = double.NaN, _apoapsis, _periapsis, _altitude;
        bool _climbing;

        public OrbitSketchElement()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("orbit-sketch");
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(OnStyle);
        }

        /// <summary>Body radius, apoapsis and periapsis altitudes, the vehicle's altitude (m) and whether it climbs; repaints on a visible change.</summary>
        public void SetOrbit(double bodyRadius, double apoapsis, double periapsis, double altitude, bool climbing)
        {
            double scale = System.Math.Max(1.0, bodyRadius) * 0.002;
            if (Near(bodyRadius, _radius, scale) && Near(apoapsis, _apoapsis, scale) && Near(periapsis, _periapsis, scale)
                && Near(altitude, _altitude, scale) && climbing == _climbing)
            {
                return;
            }

            _radius = bodyRadius;
            _apoapsis = apoapsis;
            _periapsis = periapsis;
            _altitude = altitude;
            _climbing = climbing;
            MarkDirtyRepaint();
        }

        static bool Near(double a, double b, double tolerance) =>
            (double.IsNaN(a) && double.IsNaN(b)) || (double.IsInfinity(a) && a == b) || System.Math.Abs(a - b) < tolerance;

        void OnStyle(CustomStyleResolvedEvent e)
        {
            e.customStyle.TryGetValue(BodyProperty, out _body);
            e.customStyle.TryGetValue(OrbitProperty, out _orbit);
            e.customStyle.TryGetValue(VehicleProperty, out _vehicle);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            Rect rect = contentRect;
            if (rect.width < 4f || rect.height < 4f || double.IsNaN(_radius) || _radius <= 0)
            {
                return;
            }

            Painter2D painter = context.painter2D;
            double rp = _radius + _periapsis, ra = _radius + _apoapsis, r = _radius + _altitude;
            bool closed = !double.IsNaN(rp) && !double.IsNaN(ra) && !double.IsInfinity(ra) && ra > 0 && rp > 0 && ra >= rp;
            double a = closed ? 0.5 * (ra + rp) : System.Math.Max(_radius, double.IsNaN(r) ? _radius : r) * 1.2;
            double e = closed ? (ra - rp) / (ra + rp) : 0;
            double b = a * System.Math.Sqrt(1 - e * e);
            float scale = (float)(0.46 * System.Math.Min(rect.width / (2 * a), rect.height / (2 * b)));
            Vector2 centre = rect.center;
            var focus = new Vector2(centre.x + (float)(a * e) * scale, centre.y);

            // Review S12: a low orbit (200 km on Earth) hugged the disc and read as a filled circle with no orbit line. The sketch is a
            // picture, not a scale drawing: the body is drawn at most BodyShare of the periapsis radius so the line always stands clear.
            double drawn = closed ? System.Math.Min(_radius, BodyShare * rp) : _radius;
            painter.fillColor = _body;
            painter.BeginPath();
            painter.Arc(focus, (float)drawn * scale, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.Fill();

            if (closed)
            {
                painter.strokeColor = _orbit;
                painter.lineWidth = 3f;
                painter.BeginPath();
                for (int i = 0; i <= Samples; i++)
                {
                    float t = i * 2f * Mathf.PI / Samples;
                    var p = new Vector2(centre.x + (float)(a * scale) * Mathf.Cos(t), centre.y + (float)(b * scale) * Mathf.Sin(t));
                    if (i == 0)
                    {
                        painter.MoveTo(p);
                    }
                    else
                    {
                        painter.LineTo(p);
                    }
                }

                painter.Stroke();
            }

            if (double.IsNaN(r))
            {
                return;
            }

            // The vehicle: on the ellipse where its radius is (r = p / (1 + e cos v)), above the apse line while climbing.
            double cosV = closed && e > 1e-6 ? System.Math.Max(-1, System.Math.Min(1, (a * (1 - e * e) / r - 1) / e)) : 1;
            double v = System.Math.Acos(cosV) * (_climbing ? 1 : -1);
            var vehicle = new Vector2(focus.x + (float)(r * System.Math.Cos(v)) * scale, focus.y - (float)(r * System.Math.Sin(v)) * scale);
            painter.fillColor = _vehicle;
            painter.BeginPath();
            painter.Arc(vehicle, 5f, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.Fill();
        }
    }
}

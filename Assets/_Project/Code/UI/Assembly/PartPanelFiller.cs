using Spatium.Gameplay.Assembly;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Writes <see cref="PartDetails"/> into a <see cref="PartPanelView"/> (vehicle-assembly UX §10): identity, mass and size,
    /// engine and decoupler figures, joint limits, resources and the thrust limiter. Shared by the part panel and the
    /// catalogue's hover card. Builds strings only when called (a selection or design change), never per frame.
    /// </summary>
    public sealed class PartPanelFiller
    {
        readonly IUnitFormatter _format;
        readonly FormattedValue _a = new FormattedValue();
        readonly FormattedValue _b = new FormattedValue();

        public PartPanelFiller(IUnitFormatter format)
        {
            _format = format;
        }

        public void Fill(PartPanelView view, PartDetails part, bool editable)
        {
            string tag = !part.IsPlaced ? "CATALOGUE" : part.IsMissing ? "MISSING" : part.IsRoot ? "ROOT" : part.IsLoose ? "LOOSE" : string.Empty;
            view.SetHeader(part.Name.ToUpperInvariant(), tag, Identity(part));
            view.SetMakeRootEnabled(part.IsPlaced && !part.IsRoot && !part.IsLoose);

            int rows = 0;
            _format.Mass(part.DryMass, _a);
            _format.Mass(part.WetMass, _b);
            view.SetRowCount(16);
            view.SetRow(rows++, "MASS DRY / WET", Both(_a, _b));
            _format.Length(part.Length, _a);
            view.SetRow(rows++, "LENGTH", WithUnit(_a));
            _format.Length(part.Diameter, _a);
            view.SetRow(rows++, "DIAMETER", WithUnit(_a));
            if (part.Engine.HasEngine)
            {
                PartEngineFigures e = part.Engine;
                _format.Thrust(e.SeaLevelThrust, _a);
                _format.Thrust(e.VacuumThrust, _b);
                view.SetRow(rows++, "THRUST SL / VAC", Both(_a, _b));
                _format.Isp(e.SeaLevelIsp, _a);
                _format.Isp(e.VacuumIsp, _b);
                view.SetRow(rows++, "ISP SL / VAC", Both(_a, _b));
                _format.MassFlow(e.MassFlow, _a);
                view.SetRow(rows++, "MASS FLOW", WithUnit(_a));
                _format.Percent(e.MinThrottle, _a);
                view.SetRow(rows++, "THROTTLE", _a.Text + "–100 %");
                _format.Degrees(e.GimbalRange, _a);
                view.SetRow(rows++, "GIMBAL", "±" + WithUnit(_a));
                view.SetRow(rows++, "RESTARTS", e.Restarts < 0 ? "unlimited" : e.Restarts.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            if (part.DecouplerImpulse > 0)
            {
                view.SetRow(rows++, "IMPULSE", Grouped(part.DecouplerImpulse) + " N·s");
            }

            if (part.Limits != null)
            {
                _format.Thrust(part.Limits.MaxCompression, _a);
                _format.Thrust(part.Limits.MaxTension, _b);
                view.SetRow(rows++, "AXIAL C / T", Both(_a, _b));
                _format.Thrust(part.Limits.MaxShear, _a);
                view.SetRow(rows++, "SHEAR", WithUnit(_a));
                view.SetRow(rows++, "BENDING", Grouped(part.Limits.MaxBending / 1e3) + " kN·m");
            }

            view.SetRow(rows++, "THERMAL", FormattedValue.Unknown);
            view.SetRowCount(rows);

            view.SetResourceCount(part.Resources.Count, editable && part.IsPlaced);
            for (int i = 0; i < part.Resources.Count; i++)
            {
                PartResourceRow resource = part.Resources[i];
                view.SetResource(i, resource.Resource.Value.ToUpperInvariant(), Amount(resource.Mass, resource.Capacity), (float)resource.Fill,
                    Percent(resource.Fill));
            }

            view.SetThrust(editable && part.IsPlaced && part.Engine.HasEngine, (float)part.Engine.ThrustLimit, (float)part.Engine.MinThrottle,
                Percent(part.Engine.ThrustLimit));
        }

        /// <summary>A resource's loaded / capacity text (<c>140.6 / 281.2 t</c>).</summary>
        public string Amount(double mass, double capacity)
        {
            _format.Mass(mass, _a);
            _format.Mass(capacity, _b);
            return Both(_a, _b);
        }

        /// <summary>A fraction as the sliders show it (<c>50 %</c>).</summary>
        public string Percent(double fraction)
        {
            _format.Percent(fraction, _a);
            return _a.Text + " %";
        }

        string Identity(PartDetails part)
        {
            string text = part.Category.Length > 0 ? char.ToUpperInvariant(part.Category[0]) + part.Category.Substring(1) : string.Empty;
            for (int i = 0; i < part.NodeDiameters.Count; i++)
            {
                _format.Diameter(part.NodeDiameters[i], _a);
                text += (i == 0 ? " · " : " → ") + WithUnit(_a);
            }

            if (part.IsPlaced)
            {
                text += part.StageIndex >= 0 ? " · S" + (part.StageIndex + 1) : string.Empty;
                text += part.SymmetryCount > 1 ? " · ×" + part.SymmetryCount : string.Empty;
            }

            return text;
        }

        string Grouped(double value)
        {
            _format.Count(value, _a);
            return _a.Text;
        }

        /// <summary><c>18.1 / 312.4 t</c> when the units agree, else each with its own unit.</summary>
        static string Both(FormattedValue a, FormattedValue b) =>
            a.Unit == b.Unit ? a.Text + " / " + WithUnit(b) : WithUnit(a) + " / " + WithUnit(b);

        static string WithUnit(FormattedValue value) => value.Unit.Length == 0 ? value.Text : value.Text + " " + value.Unit;
    }
}

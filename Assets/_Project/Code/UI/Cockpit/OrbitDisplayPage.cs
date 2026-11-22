using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Hud;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;
using UnityEngine.UIElements;

namespace Spatium.UI.Cockpit
{
    /// <summary>
    /// The left display's ORBIT page (return UX §11.2): the reference body, Ap and Pe with their times, inclination and period — the HUD
    /// ORBIT block's read-outs through the same formatter — and the orbit sketch around the body.
    /// </summary>
    public sealed class OrbitDisplayPage : ICockpitDisplayPage
    {
        readonly CockpitDisplaySources _sources;
        Readout _body, _ap, _apTime, _pe, _peTime, _inc, _period;
        OrbitSketchElement _sketch;

        public OrbitDisplayPage(CockpitDisplaySources sources)
        {
            _sources = sources;
        }

        public DisplayPageId Id => DisplayPageId.Orbit;

        public string ElementName => "page-orbit";

        public void Bind(VisualElement page)
        {
            _body = new Readout(page, "orbit-body");
            _ap = new Readout(page, "ap-value", "ap-unit");
            _apTime = new Readout(page, "ap-time");
            _pe = new Readout(page, "pe-value", "pe-unit");
            _peTime = new Readout(page, "pe-time");
            _inc = new Readout(page, "inc-value", "inc-unit");
            _period = new Readout(page, "per-value");
            _sketch = new OrbitSketchElement { name = "orbit-sketch" };
            VisualElement host = page.Q("orbit-sketch-host");
            host.Clear();
            host.Add(_sketch);
        }

        public void Present()
        {
            IFlightHudModel model = _sources.Flight;
            IUnitFormatter format = _sources.Format;
            _body.SetText(model.ReferenceBodyName ?? string.Empty);
            _ap.Show(format.Distance(model.ApoapsisAltitude, _ap.Field));
            _apTime.Show(format.TimeTo(model.TimeToApoapsis, _apTime.Field));
            _pe.Show(format.Distance(model.PeriapsisAltitude, _pe.Field));
            _peTime.Show(format.TimeTo(model.TimeToPeriapsis, _peTime.Field));
            _inc.Show(format.Inclination(model.Inclination, _inc.Field));
            _period.Show(format.TimeTo(model.Period, _period.Field));

            double radius = double.NaN;
            if (_sources.Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                radius = _sources.Bodies.Get(vehicle.ReferenceBody).Radius;
            }

            _sketch.SetOrbit(radius, model.ApoapsisAltitude, model.PeriapsisAltitude, model.Altitude, !(model.VerticalSpeed < 0));
        }
    }
}

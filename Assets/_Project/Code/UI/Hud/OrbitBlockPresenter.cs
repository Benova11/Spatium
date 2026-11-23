using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;
using UnityEngine;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The HUD's ORBIT block (spec §2.4; planning UX §5.2), split from <see cref="FlightHudPresenter"/> (S5 review): the reference body, Ap/Pe
    /// with their times (the read model's never-negative rule, review N5), inclination and period, the periapsis coloured when the alert
    /// rule fires. Touches an element only when its text or state changed.
    /// </summary>
    public sealed class OrbitBlockPresenter : IFramePresenter
    {
        readonly FlightHudView _view;
        readonly IFlightHudModel _model;
        readonly IUnitFormatter _format;
        readonly IEntryHudModel _entry;
        readonly FormattedValue[] _fields = new FormattedValue[System.Enum.GetValues(typeof(HudText)).Length];
        readonly Spatium.Gameplay.Map.IViewMode _viewMode;
        readonly Spatium.Gameplay.Map.IMapSystemsSpans _systems;
        string _lastBody, _lastBodyName;
        int _lastSource = -1;
        bool _lastSuborbital, _lastPeWarning, _lastPeCaution, _lastPeEntry, _lastCollapsed;

        public OrbitBlockPresenter(FlightHudView view, IFlightHudModel model, IUnitFormatter format, IEntryHudModel entry,
            Spatium.Gameplay.Map.IViewMode viewMode, Spatium.Gameplay.Map.IMapSystemsSpans systems)
        {
            _viewMode = viewMode;
            _systems = systems;
            _entry = entry;
            _view = view;
            _model = model;
            _format = format;
        }

        public void Present(float frameSeconds)
        {
            if (_view.TryBind())
            {
                PresentOrbit();
            }
        }

        FormattedValue Field(HudText id) => _fields[(int)id] ??= new FormattedValue();

        void Show(HudText id, bool changed, HudText unit = (HudText)(-1))
        {
            if (!changed)
            {
                return;
            }

            FormattedValue field = Field(id);
            _view.SetText(id, field.Text);
            if ((int)unit >= 0)
            {
                _view.SetText(unit, field.Unit);
            }
        }

        void SetIfChanged(ref string last, string value, HudText id)
        {
            if (!ReferenceEquals(last, value))
            {
                last = value;
                _view.SetText(id, value ?? string.Empty);
            }
        }

        /// <summary>
        /// The block's body; on the map with the state's source (UX living-vehicle §3: <c>ORBIT Moon · TRACKED</c> / <c>· ONBOARD</c>, brief §4).
        /// </summary>
        void PresentHeader()
        {
            int source = _viewMode.MapOpen ? (int)_systems.Source : -1;
            string name = _model.ReferenceBodyName;
            if (source == _lastSource && ReferenceEquals(name, _lastBodyName))
            {
                return;
            }

            bool sourceChanged = (source < 0) != (_lastSource < 0);
            _lastSource = source;
            _lastBodyName = name;
            string text = source < 0 ? name : (name ?? string.Empty) + (source == (int)Spatium.Core.Comms.StateSource.Tracked ? Map.SystemsMapText.Tracked
                : Map.SystemsMapText.Onboard);
            SetIfChanged(ref _lastBody, text, HudText.OrbitBody);
            if (sourceChanged)
            {
                _view.SetTooltip(HudText.OrbitBody, source < 0 ? string.Empty : Map.SystemsMapText.SourceHover);
            }
        }

        void PresentOrbit()
        {
            PresentHeader();
            // Review N5: never a negative apsis — the model's rule (ShownApoapsis / ShownPeriapsis).
            bool suborbital = _model.Suborbital;
            bool flipped = suborbital != _lastSuborbital;
            _lastSuborbital = suborbital;
            Show(HudText.ApValue, _format.Distance(_model.ShownApoapsis, Field(HudText.ApValue)) | flipped, HudText.ApUnit);
            Show(HudText.ApTime, _format.TimeTo(_model.ShownTimeToApoapsis, Field(HudText.ApTime)));
            // Gate S8: a periapsis that is the planned entry says so (`37.8 km (entry)`) instead of turning caution.
            bool peEntry = _entry.PeriapsisIsEntry && !suborbital;
            bool entryFlipped = peEntry != _lastPeEntry;
            _lastPeEntry = peEntry;
            FormattedValue pe = Field(HudText.PeValue);
            if (_format.Distance(_model.ShownPeriapsis, pe) | flipped | entryFlipped)
            {
                _view.SetText(HudText.PeValue, pe.Text);
                _view.SetText(HudText.PeUnit, suborbital ? "(suborbital)" : peEntry ? pe.Unit + " (entry)" : pe.Unit);
            }
            Show(HudText.PeTime, _format.TimeTo(_model.ShownTimeToPeriapsis, Field(HudText.PeTime)));
            bool collapsed = _entry.OrbitCollapsed;
            if (collapsed != _lastCollapsed)
            {
                _lastCollapsed = collapsed;
                _view.SetRegionClass(HudRegion.OrbitBlock, "orbit-block--collapsed", collapsed);
            }
            Show(HudText.IncValue, _format.Inclination(_model.Inclination, Field(HudText.IncValue)), HudText.IncUnit);
            Show(HudText.PerValue, _format.TimeTo(_model.Period, Field(HudText.PerValue)));

            // Periapsis in caution colour inside the atmosphere, warning below the surface (with the alert's word).
            double periapsis = _model.PeriapsisAltitude;
            // Coloured only when the alert rule fires: an underground periapsis is expected while climbing under thrust.
            bool armed = _model.TrajectoryAlertsArmed;
            bool warning = armed && periapsis < 0;
            bool caution = armed && !warning && !peEntry && periapsis < _model.AtmosphereHeight;
            if (warning != _lastPeWarning || caution != _lastPeCaution)
            {
                _lastPeWarning = warning;
                _lastPeCaution = caution;
                _view.SetTextClass(HudText.PeValue, "num--warning", warning);
                _view.SetTextClass(HudText.PeValue, "num--caution", caution);
            }
        }

    }
}

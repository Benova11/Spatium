using Spatium.Gameplay.Cockpit;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;
using UnityEngine.UIElements;

namespace Spatium.UI.Cockpit
{
    /// <summary>
    /// Drives the cockpit's displays while the interior is on screen (return UX §11.2): each display shows the page the one
    /// page-selection rule picks for the mission phase (<see cref="DisplayPageRule"/>; no page keys), refreshed through the HUD's
    /// formatter; the event timer shows the mission clock. Runs with the HUD presenters, after the read models.
    /// </summary>
    public sealed class CockpitDisplaysPresenter : IFramePresenter
    {
        const int Slots = 3;

        readonly CockpitPanelView _view;
        readonly ICockpitInterior _interior;
        readonly CockpitDisplayPageTable _pages;
        readonly IFlightHudModel _flight;
        readonly IUnitFormatter _format;

        readonly VisualElement[] _elements;
        readonly int[] _shown = { -1, -1, -1 };
        readonly FormattedValue _clock = new FormattedValue();
        bool _visible = true;
        bool _pagesBound, _dark;

        public CockpitDisplaysPresenter(CockpitPanelView view, ICockpitInterior interior, CockpitDisplayPageTable pages, IFlightHudModel flight,
            IUnitFormatter format)
        {
            _view = view;
            _interior = interior;
            _pages = pages;
            _flight = flight;
            _format = format;
            _elements = new VisualElement[pages.Count];
        }

        public void Present(float frameSeconds)
        {
            bool shown = _interior.Shown;
            if (shown != _visible)
            {
                _visible = shown;
                _view.SetVisible(shown);
            }

            if (!shown || !_view.TryBind())
            {
                return;
            }

            if (!_pagesBound)
            {
                BindPages();
            }

            // UX living-vehicle §9: on a dead bus the three displays and the event timer go dark; only the windows remain.
            ISystemsReadModel systems = _pages.Systems;
            bool dead = systems != null && systems.HasPower && !systems.Power.Ground && !systems.Power.BusUp;
            if (dead != _dark)
            {
                _dark = dead;
                _view.SetDark(dead);
            }

            CockpitPhase phase = DisplayPageRule.PhaseOf(!double.IsNaN(_flight.MissionElapsed) || _flight.InFlight, _flight.InAir, _flight.VerticalSpeed, _flight.Thrust);
            for (int slot = 0; slot < Slots; slot++)
            {
                int page = _pages.IndexOf(DisplayPageRule.Select((DisplaySlot)slot, phase, _pages));
                if (page < 0 || _elements[page] == null)
                {
                    continue;
                }

                if (page != _shown[slot])
                {
                    if (_shown[slot] >= 0)
                    {
                        _view.SetPageVisible(_elements[_shown[slot]], false);
                    }

                    _shown[slot] = page;
                    _view.SetPageVisible(_elements[page], true);
                }

                _pages[page].Present();
            }

            // Review S12: the event timer counts MET from launch; a session that never launched (a start in orbit) shows UTC, never `T+ —`.
            if (double.IsNaN(_flight.MissionElapsed))
            {
                if (_format.UtcTimeOfDay(_flight.SimTime, _clock))
                {
                    _view.SetTimer(_clock.Text + " " + _clock.Unit);
                }
            }
            else if (_format.MissionClock(_flight.MissionElapsed, _clock))
            {
                _view.SetTimer(_clock.Text);
            }
        }

        void BindPages()
        {
            _pagesBound = true;
            for (int i = 0; i < _pages.Count; i++)
            {
                ICockpitDisplayPage page = _pages[i];
                VisualElement element = _view.Page(DisplayPageRule.SlotOf(page.Id), page.ElementName);
                if (element == null)
                {
                    continue;
                }

                page.Bind(element);
                _elements[i] = element;
                _view.SetPageVisible(element, false);
            }
        }
    }
}

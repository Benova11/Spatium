using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.UI.Elements;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The node panel's return rows (UX return-and-entry §7.1) for any plan whose path after the selected node reaches an entry interface:
    /// <c>Entry in 3d 02h 41m (EI 121.9 km, Earth)</c>, <c>Pe 41.2 km (Earth) - IN CORRIDOR</c> (caution / warning outside), the corridor
    /// gauge with the γ before a drag, <c>Splash 27.3 N 141.2 W ocean in 3d 02h 52m</c> (land a caution with the advice), and
    /// <c>Return 3d 02h 52m from TEI</c>. Every number is Core's (the entry predictor through <see cref="IReturnPlanModel"/>).
    /// </summary>
    public sealed class MapNodeEntryPresenter : IFramePresenter
    {
        readonly MapPlanningView _view;
        readonly IReturnPlanModel _return;
        readonly IPlanningReadModel _planning;
        readonly CorridorGaugeText _gauge;
        readonly IUnitFormatter _format;
        readonly FormattedValue _entryIn = new FormattedValue(), _interface = new FormattedValue(), _pe = new FormattedValue();
        readonly FormattedValue _splashIn = new FormattedValue(), _duration = new FormattedValue();
        bool _lastShown;
        int _lastLevel = -1;
        long _lastPosition = long.MinValue;

        public MapNodeEntryPresenter(MapPlanningView view, IReturnPlanModel returnPlan, IPlanningReadModel planning, IUnitFormatter format)
        {
            _view = view;
            _return = returnPlan;
            _planning = planning;
            _format = format;
            _gauge = new CorridorGaugeText(format);
        }

        public void Present(float frameSeconds)
        {
            if (!_view.IsBound)
            {
                return;
            }

            EntryPrediction entry = _return.NodeEntry;
            bool shown = entry.HasEntry && _planning.SelectedIndex >= 0;
            if (shown != _lastShown)
            {
                _lastShown = shown;
                _view.SetRegionClass(MapPlanningRegion.NodeEntry, "node-entry--none", !shown);
            }

            if (!shown)
            {
                return;
            }

            EntryCorridor corridor = _return.CorridorOf(entry);
            string body = _return.BodyName(entry);
            double now = _planning.Now;
            if (_format.TimeTo(entry.InterfaceTime - now, _entryIn) | _format.Distance(entry.InterfaceAltitude, _interface))
            {
                _view.SetText(MapPlanningText.NodeEntry1, "Entry in " + _entryIn.Text + "   (EI " + AlertText.WithUnit(_interface) + ", " + body + ")");
            }

            int level = entry.Fit == EntryCorridorFit.TooSteep ? 2 : entry.Fit == EntryCorridorFit.InCorridor || entry.Fit == EntryCorridorFit.Captures ? 0 : 1;
            if (_format.Distance(entry.PeriapsisAltitude, _pe) || level != _lastLevel)
            {
                _view.SetText(MapPlanningText.NodeEntry2, "Pe " + AlertText.WithUnit(_pe) + " (" + body + ") - " + CorridorGaugeText.Verdict(entry.Fit));
                _view.SetTextClass(MapPlanningText.NodeEntry2, "node-result--caution", level == 1);
                _view.SetTextClass(MapPlanningText.NodeEntry2, "node-result--warning", level == 2);
                _lastLevel = level;
            }

            if (_gauge.Update(entry.FlightPathAngle, entry.Fit, corridor, _return.WasFlightPathAngle, out CorridorGaugeState state))
            {
                _view.SetCorridor(in state);
            }

            PresentSplash(entry, now);
        }

        void PresentSplash(EntryPrediction entry, double now)
        {
            if (!entry.HasLandingPoint)
            {
                _view.SetText(MapPlanningText.NodeEntry3, string.Empty);
                _view.SetText(MapPlanningText.NodeEntry4, string.Empty);
                return;
            }

            const double Deg = MathD.RadiansToDegrees;
            long position = (long)System.Math.Round(entry.LandingPoint.Latitude * Deg * 10) * 100000 + (long)System.Math.Round(entry.LandingPoint.Longitude * Deg * 10) * 10
                            + (int)entry.LandingKind;
            bool land = entry.LandingKind != SurfaceKind.Water;
            if (_format.TimeTo(entry.LandingTime - now, _splashIn) || position != _lastPosition)
            {
                _lastPosition = position;
                string where = EntryText.Position(entry.LandingPoint.Latitude * Deg, entry.LandingPoint.Longitude * Deg);
                _view.SetText(MapPlanningText.NodeEntry3, land
                    ? "Splash on land at " + where + " - shift TEI by an orbit (±1 orbit)"
                    : "Splash  " + where + "  ocean   in " + _splashIn.Text);
                _view.SetTextClass(MapPlanningText.NodeEntry3, "node-result--caution", land);
            }

            if (_format.TimeTo(entry.LandingTime - _return.NodeTime, _duration))
            {
                _view.SetText(MapPlanningText.NodeEntry4, "Return " + _duration.Text + " from the burn");
            }
        }
    }
}

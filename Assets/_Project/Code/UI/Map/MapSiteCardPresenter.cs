using System;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Planning;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The map's landing-site tools (planning UX §7.4) on <see cref="MapPlanningView"/>: the object card's <c>[Set landing site]</c> for a
    /// body with a named site (data on <see cref="PlanningSettingsAsset"/>), and the site card while the target is a site — latitude and
    /// longitude, elevation and slope over the footprint (graded by the landing model), the Sun now and at the next pass, range and
    /// bearing, the crossrange of the next pass, and DESCENT's reachable footprint in APPROACH. Values are Core's
    /// (<c>ILandingSiteReadouts</c>, <see cref="IDescentCommands"/>); strings are rebuilt only when a shown value changed.
    /// </summary>
    public sealed class MapSiteCardPresenter : IFramePresenter, IDisposable
    {
        readonly MapPlanningView _view;
        readonly MapPlanningCommands _commands;
        readonly IPlanningReadModel _planning;
        readonly ILandingHudModel _landing;
        readonly PlanningSettingsAsset _settings;
        readonly IUnitFormatter _format;
        readonly IDescentCommands _descent;

        readonly FormattedValue _lat = new FormattedValue(), _lon = new FormattedValue(), _elevation = new FormattedValue(), _slope = new FormattedValue();
        readonly FormattedValue _sunNow = new FormattedValue(), _sunPass = new FormattedValue(), _range = new FormattedValue(), _bearing = new FormattedValue();
        readonly FormattedValue _cross = new FormattedValue(), _passIn = new FormattedValue(), _reach = new FormattedValue();

        bool _subscribed, _lastCard, _lastRow, _lastFootprint;
        ReadoutLevel _lastSlope;
        PlanTarget _lastTarget;

        public MapSiteCardPresenter(MapPlanningView view, MapPlanningCommands commands, IPlanningReadModel planning, ILandingHudModel landing,
            PlanningSettingsAsset settings, IUnitFormatter format, IDescentCommands descent)
        {
            _view = view;
            _commands = commands;
            _planning = planning;
            _landing = landing;
            _settings = settings;
            _format = format;
            _descent = descent;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_subscribed)
            {
                _subscribed = true;
                _view.ButtonClicked += OnButton;
            }

            bool map = _commands.View.MapOpen;
            bool row = map && _commands.Interaction.HasSelectedBody && _settings.TryGetSite(_commands.Interaction.SelectedBody.Value, out _);
            if (row != _lastRow)
            {
                _lastRow = row;
                _view.SetRegionClass(MapPlanningRegion.ObjectSiteRow, "object-site-row--none", !row);
            }

            bool card = map && _planning.Target.IsSite;
            if (card != _lastCard)
            {
                _lastCard = card;
                _view.SetRegionClass(MapPlanningRegion.SiteCard, "site-card--none", !card);
            }

            if (card)
            {
                PresentCard();
            }
        }

        public void Dispose()
        {
            if (_subscribed)
            {
                _view.ButtonClicked -= OnButton;
            }
        }

        void PresentCard()
        {
            PlanTarget target = _planning.Target;
            if (target != _lastTarget)
            {
                _lastTarget = target;
                _view.SetText(MapPlanningText.SiteName, SiteName(target));
            }

            SiteReadout site = _landing.Site;
            bool has = _landing.HasSite;
            if (_format.Degrees(Math.Abs(target.Latitude), _lat) | _format.Degrees(Math.Abs(target.Longitude), _lon))
            {
                _view.SetText(MapPlanningText.SiteCoords, _lat.Text + "° " + (target.Latitude >= 0 ? "N" : "S") + "  " + _lon.Text + "° " + (target.Longitude >= 0 ? "E" : "W"));
            }

            if (_format.Distance(has ? site.Elevation : double.NaN, _elevation) | _format.Degrees(has ? site.Slope : double.NaN, _slope))
            {
                _view.SetText(MapPlanningText.SiteGround, "elevation " + AlertText.WithUnit(_elevation) + PlanningText.Separator + "slope " + AlertText.WithUnit(_slope));
            }

            ReadoutLevel slope = _landing.SiteSlopeLevel;
            if (slope != _lastSlope)
            {
                _lastSlope = slope;
                _view.SetTextClass(MapPlanningText.SiteGround, "site-ground--caution", slope == ReadoutLevel.Caution);
                _view.SetTextClass(MapPlanningText.SiteGround, "site-ground--warning", slope == ReadoutLevel.Warning);
            }

            double passIn = has ? site.TimeNextPass - _planning.Now : double.NaN;
            if (_format.Degrees(has ? site.SunElevation : double.NaN, _sunNow) | _format.Degrees(_landing.SiteSunAtArrival, _sunPass))
            {
                _view.SetText(MapPlanningText.SiteSun, "Sun " + AlertText.WithUnit(_sunNow) + " now, " + AlertText.WithUnit(_sunPass) + " at the pass");
            }

            if (_format.Distance(has ? site.Range : double.NaN, _range) | _format.Heading(has ? site.Bearing : double.NaN, _bearing))
            {
                _view.SetText(MapPlanningText.SiteRange, "range " + AlertText.WithUnit(_range) + PlanningText.Separator + "bearing " + AlertText.WithUnit(_bearing));
            }

            if (_format.Distance(has ? Math.Abs(site.CrossrangeNextPass) : double.NaN, _cross) | _format.TimeTo(passIn, _passIn))
            {
                _view.SetText(MapPlanningText.SitePass, "crossrange " + AlertText.WithUnit(_cross) + " in " + _passIn.Text);
            }

            double reach = _landing.DescentPhase == ProgramPhase.DescentApproach ? _descent.ReachableRange(_planning.Vehicle) : 0.0;
            bool footprint = reach > 0;
            if (footprint != _lastFootprint)
            {
                _lastFootprint = footprint;
                _view.SetRegionClass(MapPlanningRegion.SiteFootprint, "site-footprint--none", !footprint);
            }

            if (footprint && _format.Distance(reach, _reach))
            {
                _view.SetText(MapPlanningText.SiteFootprint, "footprint ±" + AlertText.WithUnit(_reach) + " (redesignate: arrows)");
            }
        }

        /// <summary>The named site at the target's coordinates, or <c>custom</c> (a redesignated or picked site).</summary>
        string SiteName(PlanTarget target)
        {
            var sites = _settings.LandingSites;
            for (int i = 0; i < sites.Count; i++)
            {
                NamedLandingSite site = sites[i];
                if (site != null && site.Body == target.Body.Value && Math.Abs(site.Latitude - target.Latitude) < 1e-6
                    && Math.Abs(site.Longitude - target.Longitude) < 1e-6)
                {
                    return site.Name;
                }
            }

            return "custom";
        }

        void OnButton(MapPlanningButton button)
        {
            if (button != MapPlanningButton.ObjectSite || !_commands.Interaction.HasSelectedBody)
            {
                return;
            }

            BodyId body = _commands.Interaction.SelectedBody;
            if (_settings.TryGetSite(body.Value, out NamedLandingSite site))
            {
                if (_commands.Planning.SiteTargetRefusal(body, site.Latitude, site.Longitude) == TargetEditRefusal.SiteFlownByDescent)
                {
                    // Core refuses: DESCENT is flying the site (past ARMED), which moves only by redesignation within its footprint.
                    _commands.Alerts.Raise(AlertKind.Redesignation, AlertLevel.Advisory, string.Empty, string.Empty, double.NaN, double.NaN,
                        (int)RedesignationOutcome.SiteFlownByDescent);
                    return;
                }

                _commands.Planning.SetSiteTarget(body, site.Latitude, site.Longitude);
            }
        }
    }
}

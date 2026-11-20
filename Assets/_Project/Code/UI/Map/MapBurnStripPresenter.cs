using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;

namespace Spatium.UI.Map
{
    /// <summary>
    /// The map strip's burn line on <see cref="MapPlanningView"/> (planning UX §8): <c>BURN 1 in 38m 00s · dv 3 141 m/s</c>
    /// before ignition, <c>BURN 1  rem 1 872 m/s</c> while firing. Rebuilt only when a shown value changed.
    /// </summary>
    public sealed class MapBurnStripPresenter : IFramePresenter
    {
        readonly MapPlanningView _view;
        readonly IPlanningReadModel _planning;
        readonly IUnitFormatter _format;
        readonly MapPlanningCommands _commands;
        readonly FormattedValue _stripIn = new FormattedValue(), _stripDv = new FormattedValue();

        // Hidden as the layout ships it.
        bool _lastStrip, _lastStripFiring;
        int _lastStripNumber = -1;

        public MapBurnStripPresenter(MapPlanningView view, IPlanningReadModel planning, IUnitFormatter format, MapPlanningCommands commands)
        {
            _view = view;
            _planning = planning;
            _format = format;
            _commands = commands;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind() || !_commands.View.MapOpen)
            {
                return;
            }

            BurnReadout burn = _planning.Burn;
            bool shown = burn.HasNode;
            if (shown != _lastStrip)
            {
                _lastStrip = shown;
                _view.SetRegionClass(MapPlanningRegion.StripBurn, "strip-burn--none", !shown);
                _view.SetRegionClass(MapPlanningRegion.StripBurnDivider, "strip-burn--none", !shown);
            }

            if (!shown)
            {
                return;
            }

            bool changed = _format.TimeTo(System.Math.Max(0.0, burn.TimeToIgnition), _stripIn) | _format.DeltaV(burn.DeltaVRemaining, _stripDv);
            if (changed || burn.NodeNumber != _lastStripNumber || burn.IsFiring != _lastStripFiring)
            {
                _lastStripNumber = burn.NodeNumber;
                _lastStripFiring = burn.IsFiring;
                _view.SetText(MapPlanningText.StripBurn, burn.IsFiring
                    ? PlanningText.Burn + " " + burn.NodeNumber + "  " + PlanningText.Remaining + " " + _stripDv.Text + " " + _stripDv.Unit
                    : PlanningText.Burn + " " + burn.NodeNumber + " in " + _stripIn.Text + PlanningText.Separator + "dv " + _stripDv.Text + " " + _stripDv.Unit);
            }
        }
    }
}

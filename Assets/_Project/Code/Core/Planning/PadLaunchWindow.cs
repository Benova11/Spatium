using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The pad's launch window (UX return-and-entry §5.3), one home for the WINDOW row and the <c>;</c> event: for a vehicle standing on
    /// the pad before launch (<see cref="Situation.Prelaunch"/>) with a body targeted, the next lift-off whose due-east plane holds the
    /// target a lunar transit later (<see cref="ILaunchWindowCalculator"/>, the transit <see cref="LunarLaunchPlanner.TransitGuess"/>).
    /// </summary>
    public interface IPadLaunchWindow
    {
        /// <summary>The next window for <paramref name="vehicle"/> after now; false when it is not on the pad, has no body targeted, or none is found.</summary>
        bool TryGet(VehicleId vehicle, out LaunchWindow window);
    }

    /// <inheritdoc cref="IPadLaunchWindow"/>
    /// <remarks>Cached per vehicle and target: searched again only when either changes or the clock reaches the window (or goes back, a restore).</remarks>
    public sealed class PadLaunchWindow : IPadLaunchWindow
    {
        readonly IUniverseReader _universe;
        readonly IFlightPlanReader _plans;
        readonly ILaunchWindowCalculator _calculator;
        readonly ILaunchSite _site;
        VehicleId _vehicle;
        BodyId _target;
        double _searchedAt = double.NaN;
        bool _found;
        LaunchWindow _window;

        public PadLaunchWindow(IUniverseReader universe, IFlightPlanReader plans, ILaunchWindowCalculator calculator, ILaunchSite site)
        {
            _universe = universe;
            _plans = plans;
            _calculator = calculator;
            _site = site;
        }

        public bool TryGet(VehicleId vehicle, out LaunchWindow window)
        {
            window = default;
            if (!_universe.TryGetVehicle(vehicle, out IVehicleReader state) || state.Situation != Situation.Prelaunch)
            {
                return false;
            }

            PlanTarget target = _plans.TargetOf(vehicle);
            if (target.Kind != TargetKind.Body || target.Body.Equals(_site.Body))
            {
                return false;
            }

            double now = _universe.Time;
            bool stale = !vehicle.Equals(_vehicle) || !target.Body.Equals(_target) || double.IsNaN(_searchedAt) || now < _searchedAt
                         || (_found && now >= _window.LaunchTime) || (!_found && now - _searchedAt > 3600.0);
            if (stale)
            {
                _vehicle = vehicle;
                _target = target.Body;
                _searchedAt = now;
                _found = _calculator.TryFindNext(_site, target.Body, now, LunarLaunchPlanner.TransitGuess, out _window);
            }

            window = _window;
            return _found;
        }
    }
}

using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// <see cref="INextEventQuery"/> with the pad's launch window (UX return-and-entry §5.3): the path's events as before; on the pad,
    /// where the path has none, the next window toward the target, arriving a warp lead before it.
    /// </summary>
    public sealed class PadAwareNextEventQuery : INextEventQuery
    {
        readonly INextEventQuery _path;
        readonly IPadLaunchWindow _pad;
        readonly IUniverseReader _universe;
        readonly PlanningSettings _settings;

        public PadAwareNextEventQuery(INextEventQuery path, IPadLaunchWindow pad, IUniverseReader universe, PlanningSettings settings)
        {
            _path = path;
            _pad = pad;
            _universe = universe;
            _settings = settings;
        }

        public bool TryGetNext(VehicleId vehicle, out NextEvent next)
        {
            if (_path.TryGetNext(vehicle, out next))
            {
                return true;
            }

            if (!_pad.TryGet(vehicle, out LaunchWindow window) || window.LaunchTime <= _universe.Time)
            {
                return false;
            }

            next = new NextEvent(NextEventKind.LaunchWindow, window.LaunchTime, System.Math.Max(_universe.Time, window.LaunchTime - _settings.WarpArrivalLead),
                window.Target, 0);
            return true;
        }
    }
}

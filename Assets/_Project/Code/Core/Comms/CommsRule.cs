using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Comms
{
    /// <summary>
    /// Communications over time (M6 brief §3–§4): the link tier is piecewise constant along the path, so a segment ends at the next change
    /// (sampled at the comms step, bisected); each change publishes LOS/AOS at its time (informational: no warp stop, nothing gated for a
    /// crewed vehicle) and the record's telemetry gaps; the linked and counted seconds give the coverage. Only vehicles with an antenna.
    /// </summary>
    public sealed class CommsRule : IVehicleSystemRule
    {
        readonly ILinkModel _links;
        readonly IPartCatalog _parts;
        readonly CommsSettings _settings;
        readonly SystemsForecastSettings _search;

        public CommsRule(ILinkModel links, IPartCatalog parts, CommsSettings settings, SystemsForecastSettings search)
        {
            _links = links;
            _parts = parts;
            _settings = settings;
            _search = search;
        }

        public bool ForecastsStops => false;

        public double NextBreak(in SystemSegment segment, double horizon)
        {
            VehicleState vehicle = segment.Vehicle;
            if (!HasAntenna(vehicle))
            {
                return double.PositiveInfinity;
            }

            var signal = new TierSignal(_links, vehicle, segment.Path);
            int now = signal.StateAt(segment.Time);
            double step = System.Math.Min(_settings.SampleStep, segment.Path.SampleStep(_search.SamplesPerRevolution));
            return TransitionSearch.First(ref signal, now, segment.Time, segment.Time + horizon, step, _search.Tolerance, out double at)
                ? at - segment.Time
                : double.PositiveInfinity;
        }

        public void Advance(in SystemSegment segment, double dt, ISystemEventLog log)
        {
            VehicleState vehicle = segment.Vehicle;
            if (!HasAntenna(vehicle))
            {
                return;
            }

            LinkState link = _links.Evaluate(vehicle, segment.Path.Body, segment.Path.PositionAt(segment.Time), segment.Time);
            VehicleSystemsState systems = vehicle.Systems;
            int tier = (int)link.Tier;
            bool linked = link.Tier != LinkTier.None;
            if (systems.LinkTier >= 0 && (systems.LinkTier != (int)LinkTier.None) != linked)
            {
                log.Add(linked
                    ? new VehicleSystemEvent(segment.Time, vehicle.Id, VehicleSystemEventKind.SignalAcquired, tier)
                    : new VehicleSystemEvent(segment.Time, vehicle.Id, VehicleSystemEventKind.SignalLost, 0, link.Unpowered ? 1 : 0, -1, link.Occulter));
            }

            systems.LinkTier = tier;
            if (vehicle.Situation != Situation.Prelaunch)
            {
                systems.CountedTime += dt;
                systems.LinkedTime += linked ? dt : 0;
            }
        }

        bool HasAntenna(VehicleState vehicle)
        {
            if (vehicle.Situation == Situation.Destroyed)
            {
                return false;
            }

            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                var modules = _parts.Get(vehicle.Parts[i].DefinitionId).Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is AntennaModuleDefinition)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        struct TierSignal : ITimeSignal
        {
            readonly ILinkModel _links;
            readonly VehicleState _vehicle;
            readonly IVehiclePath _path;

            public TierSignal(ILinkModel links, VehicleState vehicle, IVehiclePath path)
            {
                _links = links;
                _vehicle = vehicle;
                _path = path;
            }

            public int StateAt(double time) => (int)_links.Evaluate(_vehicle, _path.Body, _path.PositionAt(time), time).Tier;
        }
    }
}

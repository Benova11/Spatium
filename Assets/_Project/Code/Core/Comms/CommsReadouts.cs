using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Comms
{
    /// <summary>Where the state the map shows comes from (brief §4: a label only, no accuracy change).</summary>
    public enum StateSource
    {
        /// <summary>Tracked from the ground (a link).</summary>
        Tracked = 0,

        /// <summary>The vehicle's own navigation (no link).</summary>
        Onboard = 1,
    }

    /// <summary>
    /// The comms read-out (UX living-vehicle §2.3, §15 <c>comms.*</c>): the link now (<see cref="LinkState"/>: tier, C/N₀, station, antenna, range,
    /// one-way light time, the LOS cause), seconds to the next LOS (linked) or AOS (not), the high-gain antenna's state, the state source.
    /// Entry plasma blackout is not modelled (brief §3 Rec.; stated).
    /// </summary>
    public readonly struct CommsReadout
    {
        public CommsReadout(in LinkState link, double losIn, double aosIn, HighGainState highGain, StateSource source)
        {
            Link = link;
            LosIn = losIn;
            AosIn = aosIn;
            HighGain = highGain;
            Source = source;
        }

        public LinkState Link { get; }

        /// <summary>Seconds to the next loss of signal (NaN: none within the horizon, or no link now).</summary>
        public double LosIn { get; }

        /// <summary>Seconds to the next acquisition (NaN: none within the horizon, or linked now).</summary>
        public double AosIn { get; }

        public HighGainState HighGain { get; }
        public StateSource Source { get; }
    }

    /// <summary>The high-gain antenna as the read-out shows it (UX §2.3: STOWED, DEPLOYING, TRACKING, Earth outside its field).</summary>
    public enum HighGainState
    {
        None = 0,
        Stowed = 1,
        Moving = 2,
        Tracking = 3,
        OutsideField = 4,
    }

    /// <summary>The comms read-outs (UX §15).</summary>
    public interface ICommsReadouts
    {
        bool TryGet(VehicleId vehicle, out CommsReadout readout);
    }

    /// <summary>The reference <see cref="ICommsReadouts"/>: the link model now and its next change by the AOS/LOS search over the read-out horizon.</summary>
    public sealed class CommsReadouts : ICommsReadouts
    {
        readonly UniverseState _universe;
        readonly ILinkModel _links;
        readonly IVehiclePaths _paths;
        readonly IPartCatalog _parts;
        readonly CommsSettings _settings;
        readonly SystemsForecastSettings _search;

        public CommsReadouts(UniverseState universe, ILinkModel links, IVehiclePaths paths, IPartCatalog parts, CommsSettings settings, SystemsForecastSettings search)
        {
            _universe = universe;
            _links = links;
            _paths = paths;
            _parts = parts;
            _settings = settings;
            _search = search;
        }

        public bool TryGet(VehicleId id, out CommsReadout readout)
        {
            readout = default;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || vehicle.Situation == Situation.Destroyed)
            {
                return false;
            }

            double now = _universe.Time;
            IVehiclePath path = _paths.For(vehicle, now);
            LinkState link = _links.Evaluate(vehicle, path.Body, path.PositionAt(now), now);
            bool linked = link.Tier != LinkTier.None;
            var signal = new Linked(_links, vehicle, path);
            double step = System.Math.Min(_settings.SampleStep, path.SampleStep(_search.SamplesPerRevolution));
            double change = TransitionSearch.First(ref signal, linked ? 1 : 0, now, now + _search.ReadoutHorizon, step, _search.Tolerance, out double at) ? at - now : double.NaN;
            readout = new CommsReadout(in link, linked ? change : double.NaN, linked ? double.NaN : change, HighGain(vehicle, now, link.AntennaPart),
                linked ? StateSource.Tracked : StateSource.Onboard);
            return true;
        }

        HighGainState HighGain(VehicleState vehicle, double time, int linkedPart)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                var modules = _parts.Get(part.DefinitionId).Modules;
                for (int m = 0; m < modules.Count && m < part.Modules.Count; m++)
                {
                    if (modules[m] is AntennaModuleDefinition dish && dish.DeployTime > 0 && part.Modules[m] is DeployableModuleState state)
                    {
                        return DeployableRule.IsStowed(dish, state, time) && state.Target == DeployTarget.Stowed ? HighGainState.Stowed
                            : !DeployableRule.IsDeployed(dish, state, time) ? HighGainState.Moving
                            : linkedPart == part.InstanceId ? HighGainState.Tracking : HighGainState.OutsideField;
                    }
                }
            }

            return HighGainState.None;
        }

        struct Linked : ITimeSignal
        {
            readonly ILinkModel _links;
            readonly VehicleState _vehicle;
            readonly IVehiclePath _path;

            public Linked(ILinkModel links, VehicleState vehicle, IVehiclePath path)
            {
                _links = links;
                _vehicle = vehicle;
                _path = path;
            }

            public int StateAt(double time) => _links.Evaluate(_vehicle, _path.Body, _path.PositionAt(time), time).Tier != LinkTier.None ? 1 : 0;
        }
    }
}

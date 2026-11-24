using System.Collections.Generic;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Flight
{
    /// <summary>One RCS host as read out (UX living-vehicle §15 <c>rcs.hosts[]</c>): its part (the UI words the stage label), kg now and loaded, sealed, firing-capable.</summary>
    public readonly struct RcsHostReadout
    {
        public RcsHostReadout(int partInstanceId, double amount, double capacity, bool sealedReserve, bool active)
        {
            PartInstanceId = partInstanceId;
            Amount = amount;
            Capacity = capacity;
            Sealed = sealedReserve;
            Active = active;
        }

        public int PartInstanceId { get; }
        public double Amount { get; }
        public double Capacity { get; }
        public bool Sealed { get; }
        public bool Active { get; }
    }

    /// <summary>
    /// The attitude-propellant read-out (UX §2.3, §15 <c>rcs.*</c>): the hosts, the settled hold's rate now (kg/s; 0 when not holding on rails), the
    /// dead-band in force (rad) and whether it is AUTO, and whether the vehicle is under active attitude control (slewing, ORIENT, entry).
    /// </summary>
    public readonly struct AttitudePropellantReadout
    {
        public AttitudePropellantReadout(IReadOnlyList<RcsHostReadout> hosts, double holdRate, double deadBand, bool automatic, bool activeControl)
        {
            Hosts = hosts;
            HoldRate = holdRate;
            DeadBand = deadBand;
            Automatic = automatic;
            ActiveControl = activeControl;
        }

        public IReadOnlyList<RcsHostReadout> Hosts { get; }
        public double HoldRate { get; }
        public double DeadBand { get; }
        public bool Automatic { get; }
        public bool ActiveControl { get; }
    }

    /// <summary>The attitude-propellant read-outs (UX §15).</summary>
    public interface IAttitudePropellantReadouts
    {
        bool TryGet(VehicleId vehicle, out AttitudePropellantReadout readout);
    }

    /// <summary>The reference <see cref="IAttitudePropellantReadouts"/>: hosts from the thruster supply, the rate from the hold rule.</summary>
    public sealed class AttitudePropellantReadouts : IAttitudePropellantReadouts
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IThrusterSupply _supply;
        readonly AttitudeHoldRule _hold;

        public AttitudePropellantReadouts(UniverseState universe, IPartCatalog parts, IThrusterSupply supply, AttitudeHoldRule hold)
        {
            _universe = universe;
            _parts = parts;
            _supply = supply;
            _hold = hold;
        }

        public bool TryGet(VehicleId id, out AttitudePropellantReadout readout)
        {
            readout = default;
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || vehicle.Situation == Situation.Destroyed)
            {
                return false;
            }

            var hosts = new List<RcsHostReadout>();
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                var modules = _parts.Get(vehicle.Parts[i].DefinitionId).Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is AttitudeThrusterModuleDefinition thrusters && !thrusters.Propulsion.IsFree)
                    {
                        int host = _supply.HostOf(vehicle, i, thrusters.Propulsion);
                        if (host >= 0 && !hosts.Exists(h => h.PartInstanceId == vehicle.Parts[host].InstanceId))
                        {
                            hosts.Add(new RcsHostReadout(vehicle.Parts[host].InstanceId, _supply.Available(vehicle, host, thrusters.Propulsion),
                                _supply.Capacity(vehicle, host, thrusters.Propulsion), _supply.Sealed(vehicle, thrusters.Propulsion), _supply.CanFire(vehicle, i, thrusters)));
                        }
                    }
                }
            }

            double rate = 0;
            foreach (HoldDraw draw in _hold.Draws(vehicle))
            {
                rate += draw.Rate;
            }

            readout = new AttitudePropellantReadout(hosts, rate, _hold.DeadBand(vehicle), _hold.PilotDeadBand(vehicle) <= 0,
                vehicle.Situation == Situation.Flying && vehicle.Commands.AttitudeMode != AttitudeMode.Free);
            return true;
        }
    }
}

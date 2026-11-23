using Spatium.Core.Vehicles;
using Spatium.Core.VehicleSystems;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// What feeds a control-torque source (M6 brief §5, Finding 2; UX living-vehicle §17.1): every source needs the bus up
    /// (<see cref="Power.IVehiclePower"/>); thrusters need propellant in their host — the tanks on their own part, else on its parent — and a
    /// reserve host (the capsule) is sealed while the vehicle carries any primary thruster (until separation; it never opens by itself).
    /// An empty host's thrusters are inert. One home: the actuators, the authority, the hold rule and the read-outs all ask here.
    /// </summary>
    public interface IThrusterSupply
    {
        /// <summary>True when the source on part <paramref name="partIndex"/> can give torque now.</summary>
        bool CanFire(VehicleState vehicle, int partIndex, IControlTorqueModule source);

        /// <summary>The part index holding the propellant of a thruster on <paramref name="partIndex"/>; −1 for none.</summary>
        int HostOf(VehicleState vehicle, int partIndex, RcsPropulsion propulsion);

        /// <summary>Deliverable propellant in <paramref name="host"/> at the thrusters' mixture, kg.</summary>
        double Available(VehicleState vehicle, int host, RcsPropulsion propulsion);

        /// <summary>Loaded capacity of <paramref name="host"/> for those propellants, kg.</summary>
        double Capacity(VehicleState vehicle, int host, RcsPropulsion propulsion);

        /// <summary>True while a reserve host is sealed on this vehicle.</summary>
        bool Sealed(VehicleState vehicle, RcsPropulsion propulsion);

        /// <summary>
        /// Burns <paramref name="mass"/> kg from <paramref name="host"/> at the mixture (at most what is there), reporting a crossing of the
        /// warning fractions or the host emptying at <paramref name="time"/> to <paramref name="log"/>.
        /// </summary>
        void Draw(VehicleState vehicle, int host, RcsPropulsion propulsion, double mass, double time, ISystemEventLog log);
    }
}

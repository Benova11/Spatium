using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The vehicle's systems over time (M6 brief Finding 1): one <see cref="Advance"/> called by the fixed-step phase and by the rails
    /// jump over the jump's span, splitting the span at every transition the rules name (exact across eclipses and link changes), and a
    /// <see cref="NextStop"/> forecast the rails policy makes a jump boundary that drops warp.
    /// </summary>
    public interface IVehicleSystems
    {
        /// <summary>Advances every rule of <paramref name="vehicle"/> over [<paramref name="time"/>, +<paramref name="span"/>].</summary>
        void Advance(VehicleState vehicle, double time, double span);

        /// <summary>
        /// The first time in (<paramref name="time"/>, +<paramref name="horizon"/>] at which warp must stop for <paramref name="vehicle"/>
        /// — a consequence, or a lead before one — running the rules ahead on a copy of their numbers; false when none.
        /// </summary>
        bool NextStop(VehicleState vehicle, double time, double horizon, out SystemStop stop);

        /// <summary>
        /// When <paramref name="kind"/> next happens to <paramref name="vehicle"/> within <paramref name="horizon"/> s, by the same walk on a
        /// copy (the read-outs' "battery empty in", UX living-vehicle §17.2: from the sun/shadow segment walk, never the current rate).
        /// </summary>
        bool NextEvent(VehicleState vehicle, double time, double horizon, VehicleSystemEventKind kind, out double at);
    }

    /// <summary>A forecast warp stop: when, and the event it is for (a <see cref="VehicleSystemEventKind.ConsequenceAhead"/> lead carries its subject).</summary>
    public readonly struct SystemStop
    {
        public SystemStop(double time, in VehicleSystemEvent reason)
        {
            Time = time;
            Reason = reason;
        }

        public double Time { get; }
        public VehicleSystemEvent Reason { get; }

        /// <summary>When the stop's consequence itself comes, s: the stop's time, plus a <see cref="VehicleSystemEventKind.ConsequenceAhead"/> lead's (its Value).</summary>
        public double ConsequenceTime => Time + (Reason.Kind == VehicleSystemEventKind.ConsequenceAhead ? Reason.Value : 0);
    }
}

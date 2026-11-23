using Spatium.Core.Vehicles;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// One vehicle system's closed-form rule (M6 brief Finding 1): over a segment its rates are constant, so advancing it is exact for
    /// any length — the 0.02 s step and a 10⁶× rails jump run the same code (<see cref="IVehicleSystems"/> walks the segments). A rule
    /// names where its rates next change (a clamp hit, a pool empty, a threshold, a shadow or link transition on the path) so the walk
    /// splits there. Rules run in the table's order (power before what the bus feeds).
    /// </summary>
    public interface IVehicleSystemRule
    {
        /// <summary>True when the rule's events can stop warp or change another rule (the forecast runs it; comms does not).</summary>
        bool ForecastsStops { get; }

        /// <summary>Seconds from the segment's start until this rule's rates next change, at most <paramref name="horizon"/>; +∞ for none.</summary>
        double NextBreak(in SystemSegment segment, double horizon);

        /// <summary>Advances the rule over <paramref name="dt"/> s from the segment's start at constant rates; reports to <paramref name="log"/>.</summary>
        void Advance(in SystemSegment segment, double dt, ISystemEventLog log);
    }

    /// <summary>One segment of a vehicle-system advance: the vehicle, when it starts, and the path it is on.</summary>
    public readonly struct SystemSegment
    {
        public SystemSegment(VehicleState vehicle, double time, IVehiclePath path)
        {
            Vehicle = vehicle;
            Time = time;
            Path = path;
        }

        public VehicleState Vehicle { get; }
        public double Time { get; }
        public IVehiclePath Path { get; }
    }
}

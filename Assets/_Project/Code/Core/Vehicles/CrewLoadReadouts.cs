using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The crew g read-out (UX return-and-entry §9.2 G meter's limit, §12 "Crew g limit", §17 <c>capsule.crew_g_limit</c>): the vehicle's
    /// crew limit and its <see cref="CrewLoadRecord"/>. Pure queries over the current state.
    /// </summary>
    public interface ICrewLoadReadouts
    {
        /// <summary>The read-out of <paramref name="vehicle"/>; false if no such vehicle exists.</summary>
        bool TryGet(VehicleId vehicle, out CrewLoadReadout readout);
    }

    /// <summary>A vehicle's crew limit and record (SI), an immutable snapshot.</summary>
    public readonly struct CrewLoadReadout
    {
        public CrewLoadReadout(CrewLimit limit, double overLimitTime, double overLimitPeak, int exceedances, double lastPeak, double lastDuration)
        {
            Limit = limit;
            OverLimitTime = overLimitTime;
            OverLimitPeak = overLimitPeak;
            Exceedances = exceedances;
            LastExceedancePeak = lastPeak;
            LastExceedanceDuration = lastDuration;
        }

        public CrewLimit Limit { get; }

        /// <summary>The run above the limit now, s (0 below it).</summary>
        public double OverLimitTime { get; }

        /// <summary>The run's peak, m/s².</summary>
        public double OverLimitPeak { get; }

        /// <summary>Counted exceedances so far (each bump is a finished run longer than the tolerance).</summary>
        public int Exceedances { get; }

        public double LastExceedancePeak { get; }

        public double LastExceedanceDuration { get; }
    }

    /// <summary>The reference <see cref="ICrewLoadReadouts"/>: <see cref="CrewLoadRule.LimitOf"/> and the vehicle's record.</summary>
    public sealed class CrewLoadReadouts : ICrewLoadReadouts
    {
        readonly UniverseState _universe;
        readonly IPartCatalog _parts;

        public CrewLoadReadouts(UniverseState universe, IPartCatalog parts)
        {
            _universe = universe;
            _parts = parts;
        }

        public bool TryGet(VehicleId vehicle, out CrewLoadReadout readout)
        {
            readout = default;
            if (!_universe.TryGetVehicle(vehicle, out VehicleState state))
            {
                return false;
            }

            CrewLoadRecord record = state.CrewLoad;
            readout = new CrewLoadReadout(CrewLoadRule.LimitOf(state.Parts, _parts), record.OverLimitTime, record.OverLimitPeak, record.Exceedances,
                record.LastExceedancePeak, record.LastExceedanceDuration);
            return true;
        }
    }
}

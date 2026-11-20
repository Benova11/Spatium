using System;
using System.Collections.Generic;

namespace Spatium.Core.Simulation
{
    /// <summary>Several <see cref="IWarpEventSchedule"/>s as one: the earliest event of any (the plan's burns, the flight computer's PDI …).</summary>
    public sealed class WarpEventSchedules : IWarpEventSchedule
    {
        readonly IWarpEventSchedule[] _schedules;

        public WarpEventSchedules(IReadOnlyList<IWarpEventSchedule> schedules)
        {
            if (schedules == null) throw new ArgumentNullException(nameof(schedules));
            _schedules = new IWarpEventSchedule[schedules.Count];
            for (int i = 0; i < _schedules.Length; i++)
            {
                _schedules[i] = schedules[i] ?? throw new ArgumentException("A warp schedule is null.", nameof(schedules));
            }
        }

        public bool TryGetNextEvent(double after, out double time)
        {
            time = double.PositiveInfinity;
            bool any = false;
            for (int i = 0; i < _schedules.Length; i++)
            {
                if (_schedules[i].TryGetNextEvent(after, out double next) && next < time)
                {
                    time = next;
                    any = true;
                }
            }

            return any;
        }
    }
}

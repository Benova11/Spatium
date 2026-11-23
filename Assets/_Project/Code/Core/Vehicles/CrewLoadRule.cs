using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The crew g limit (UX return-and-entry §12, §20.1 — producer default: 12 g sustained, as capsule data): a vehicle's limit is the
    /// lowest <see cref="CommandModuleDefinition.CrewAccelerationLimit"/> among its crewed command modules (+∞ uncrewed). A run of sensed
    /// acceleration above it that lasts longer than the module's <see cref="CommandModuleDefinition.CrewLimitTolerance"/> is an exceedance,
    /// counted when the run ends (its peak and duration then read <c>14.2 g for 6s</c>). The outcome (whether it ends the mission) is
    /// the GM's (§20.1 open): this rule only records. Pure.
    /// </summary>
    public static class CrewLoadRule
    {
        /// <summary>The crew limit of a vehicle of <paramref name="parts"/>: (m/s², tolerance s); (+∞, 0) when nobody is aboard.</summary>
        public static CrewLimit LimitOf(IReadOnlyList<IPartReader> parts, IPartCatalog catalog)
        {
            double limit = double.PositiveInfinity, tolerance = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                PartDefinition definition = catalog.Get(parts[i].DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is CommandModuleDefinition command && command.CrewSeats > 0 && command.CrewAccelerationLimit < limit)
                    {
                        limit = command.CrewAccelerationLimit;
                        tolerance = command.CrewLimitTolerance;
                    }
                }
            }

            return new CrewLimit(limit, tolerance);
        }

        /// <summary>One step of <paramref name="dt"/> s at sensed acceleration <paramref name="sensed"/> (m/s²) against <paramref name="limit"/>.</summary>
        public static void Step(CrewLoadRecord record, double sensed, CrewLimit limit, double dt)
        {
            if (sensed > limit.Acceleration)
            {
                record.OverLimitTime += dt;
                record.OverLimitPeak = System.Math.Max(record.OverLimitPeak, sensed);
                return;
            }

            if (record.OverLimitTime > limit.Tolerance)
            {
                record.Exceedances++;
                record.LastExceedancePeak = record.OverLimitPeak;
                record.LastExceedanceDuration = record.OverLimitTime;
            }

            record.OverLimitTime = 0;
            record.OverLimitPeak = 0;
        }
    }

    /// <summary>A crew's acceleration limit, m/s², and how long it may be exceeded before it counts, s. An immutable value.</summary>
    public readonly struct CrewLimit
    {
        public CrewLimit(double acceleration, double tolerance)
        {
            Acceleration = acceleration;
            Tolerance = tolerance;
        }

        /// <summary>m/s² (+∞: no crew).</summary>
        public double Acceleration { get; }

        /// <summary>s.</summary>
        public double Tolerance { get; }

        public bool HasCrew => !double.IsPositiveInfinity(Acceleration);
    }
}

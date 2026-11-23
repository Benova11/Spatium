using System.Collections.Generic;
using Spatium.Core.Terrain;

namespace Spatium.Core.Mission
{
    /// <summary>What a leg's PLANNED figure is (UX gate B9): a node's Δv, a program's own prediction (<c>est.</c>), or nothing.</summary>
    public enum PlannedKind
    {
        None = 0,
        Node = 1,
        Estimate = 2,
    }

    /// <summary>How a mission ended (UX §10.4, §12, gate B9/S13): the one table the summary and the lost panel word from.</summary>
    public enum MissionEnding
    {
        /// <summary>Still flying (no end recorded).</summary>
        InFlight = 0,

        /// <summary>Down on water within the record (MISSION COMPLETE).</summary>
        CompleteAtSea = 1,

        /// <summary>Down on land, whole (MISSION COMPLETE; <c>Landed on land …</c>, S13).</summary>
        CompleteOnLand = 2,

        /// <summary>Down whole but the crew's g limit was exceeded on the way (MISSION ENDED; producer decision, UX §20.1).</summary>
        EndedCrewLimit = 3,

        /// <summary>The vehicle was destroyed (MISSION ENDED; the vehicle-lost panel, not the summary).</summary>
        EndedVehicleLost = 4,

        /// <summary>
        /// The crew was incapacitated (M6: CO₂, O₂ or water; MISSION ENDED, the crew-lost panel, UX living-vehicle §6.4): the cause chain is
        /// <see cref="MissionRecord.EndCauseChain"/>. A vehicle lost at the same time wins.
        /// </summary>
        EndedCrewLost = 5,
    }

    /// <summary>One row of the summary's leg table (UX gate B9): a leg flown, its plan and what was flown, and the stages that flew it.</summary>
    public readonly struct MissionSummaryRow
    {
        public MissionSummaryRow(string legId, double planned, PlannedKind kind, double used, IReadOnlyList<string> stages)
        {
            LegId = legId;
            Planned = planned;
            Kind = kind;
            Used = used;
            Stages = stages;
        }

        /// <summary>The leg (a <c>MissionLegDefinition.Id</c>, or <c>circularise</c>).</summary>
        public string LegId { get; }

        /// <summary>The leg's own plan, m/s; NaN when nothing was planned (<see cref="PlannedKind.None"/>).</summary>
        public double Planned { get; }

        public PlannedKind Kind { get; }

        /// <summary>Δv flown, m/s.</summary>
        public double Used { get; }

        /// <summary>Flown − planned, m/s; NaN without a plan.</summary>
        public double Difference => Used - Planned;

        public IReadOnlyList<string> Stages { get; }
    }

    /// <summary>The leg table's totals: planned (NaN when no leg had a plan; an estimate when any leg's was), flown, m/s.</summary>
    public readonly struct MissionSummaryTotals
    {
        public MissionSummaryTotals(double planned, bool estimated, double used)
        {
            Planned = planned;
            Estimated = estimated;
            Used = used;
        }

        public double Planned { get; }
        public bool Estimated { get; }
        public double Used { get; }
    }

    /// <summary>The mission summary's rules (UX return-and-entry §10.4, gate B9, S13): which legs it lists with which plan, and the ending.</summary>
    public interface IMissionSummaryRules
    {
        /// <summary>
        /// Fills <paramref name="into"/> with the record's legs in flight order, each with its own plan (a node's Δv, or the programs'
        /// prediction as <c>est.</c>; a leg with both sums them as an estimate) — never another leg's — omitting a leg with nothing planned
        /// and nothing flown (under <see cref="MissionSummaryRules.FlownFloor"/>). Returns how many.
        /// </summary>
        int Rows(MissionRecord record, MissionSummaryRow[] into);

        /// <summary>The totals of the rows <see cref="Rows"/> lists.</summary>
        MissionSummaryTotals Totals(MissionRecord record);

        /// <summary>
        /// The ending: a loss first, then a crew-limit exceedance (<paramref name="crewExceedances"/> &gt; 0) on a vehicle down whole, then
        /// down at sea or on land; <see cref="MissionEnding.InFlight"/> while no end is recorded.
        /// </summary>
        MissionEnding Ending(MissionRecord record, int crewExceedances);
    }

    /// <inheritdoc cref="IMissionSummaryRules"/>
    public sealed class MissionSummaryRules : IMissionSummaryRules
    {
        /// <summary>A leg flown less than this with nothing planned is not a leg (a settling puff, a stray burn), m/s.</summary>
        public const double FlownFloor = 0.5;

        public int Rows(MissionRecord record, MissionSummaryRow[] into)
        {
            int count = 0;
            for (int i = 0; i < record.Legs.Count && count < into.Length; i++)
            {
                MissionLegTotal leg = record.Legs[i];
                PlannedKind kind = leg.Estimated > 0 ? PlannedKind.Estimate : leg.Planned > 0 ? PlannedKind.Node : PlannedKind.None;
                if (leg.Burns == 0 || kind == PlannedKind.None && !(leg.Used >= FlownFloor))
                {
                    continue;
                }

                double planned = kind == PlannedKind.None ? double.NaN : System.Math.Max(0, leg.Planned) + System.Math.Max(0, leg.Estimated);
                into[count++] = new MissionSummaryRow(leg.LegId, planned, kind, leg.Used, leg.Stages);
            }

            return count;
        }

        public MissionSummaryTotals Totals(MissionRecord record)
        {
            var rows = new MissionSummaryRow[record.Legs.Count];
            int count = Rows(record, rows);
            double planned = 0, used = 0;
            bool any = false, estimated = false;
            for (int i = 0; i < count; i++)
            {
                used += rows[i].Used;
                if (rows[i].Kind != PlannedKind.None)
                {
                    any = true;
                    planned += rows[i].Planned;
                    estimated |= rows[i].Kind == PlannedKind.Estimate;
                }
            }

            return new MissionSummaryTotals(any ? planned : double.NaN, estimated, used);
        }

        public MissionEnding Ending(MissionRecord record, int crewExceedances)
        {
            if (record.TryGetFirst(MissionEventKind.VehicleLost, out _))
            {
                return MissionEnding.EndedVehicleLost;
            }

            if (record.TryGetFirst(MissionEventKind.CrewLost, out _))
            {
                return MissionEnding.EndedCrewLost;
            }

            if (!record.TryGetFirst(MissionEventKind.Splashdown, out MissionEvent down))
            {
                return MissionEnding.InFlight;
            }

            if (crewExceedances > 0)
            {
                return MissionEnding.EndedCrewLimit;
            }

            return down.Surface == SurfaceKind.Water ? MissionEnding.CompleteAtSea : MissionEnding.CompleteOnLand;
        }
    }
}

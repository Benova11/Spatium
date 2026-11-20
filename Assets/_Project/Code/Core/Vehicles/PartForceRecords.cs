using System;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The per-part external forces of a vehicle's most recent force-producing step (derived, not saved). Force phases add
    /// with the step's index; the first add of a new step clears the previous step's records, so the list stays readable
    /// after the step (HUD, tests, the structural model inside the step) until forces are next produced.
    /// <see cref="StepIndex"/> says which step they belong to. The buffer grows on demand and is reused: no allocation
    /// per step once warm.
    /// </summary>
    public sealed class PartForceRecords
    {
        PartForceRecord[] _records = new PartForceRecord[16];

        /// <summary>The step the records belong to (<see cref="Simulation.StepContext.StepIndex"/>); −1 before any.</summary>
        public long StepIndex { get; private set; } = -1;

        public int Count { get; private set; }

        /// <summary>Record <paramref name="index"/> (0 ≤ index &lt; <see cref="Count"/>).</summary>
        public PartForceRecord this[int index] => index < Count ? _records[index] : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>Empties the records of step <paramref name="stepIndex"/> to be rewritten (a break re-indexes the parts mid-step).</summary>
        public void Restart(long stepIndex)
        {
            StepIndex = stepIndex;
            Count = 0;
        }

        /// <summary>Adds a record for step <paramref name="stepIndex"/>, first clearing any left from an earlier step.</summary>
        public void Add(long stepIndex, in PartForceRecord record)
        {
            if (stepIndex != StepIndex)
            {
                StepIndex = stepIndex;
                Count = 0;
            }

            if (Count == _records.Length)
            {
                Array.Resize(ref _records, Count * 2);
            }

            _records[Count++] = record;
        }
    }
}

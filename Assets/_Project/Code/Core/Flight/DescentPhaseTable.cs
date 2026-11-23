using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IDescentPhaseTable"/>: the strategies given, one per phase, and DESCENT's sequence written once as
    /// data: ARMED → BRAKING → APPROACH → TERMINAL → CONTACT → LANDED. Engagement may enter it part-way
    /// (<see cref="IDescentEngagement.EntryPhase"/>); a phase never skips ahead.
    /// </summary>
    public sealed class DescentPhaseTable : IDescentPhaseTable
    {
        static readonly ProgramPhase[] Order =
        {
            ProgramPhase.DescentArmed, ProgramPhase.DescentBraking, ProgramPhase.DescentApproach, ProgramPhase.DescentTerminal,
            ProgramPhase.DescentContact, ProgramPhase.DescentLanded,
        };

        static readonly ReadOnlyCollection<ProgramPhase> ReadOnlyOrder = Array.AsReadOnly(Order);

        readonly IDescentPhase[] _phases;

        /// <param name="phases">One strategy for each DESCENT phase, in any order.</param>
        public DescentPhaseTable(IReadOnlyList<IDescentPhase> phases)
        {
            if (phases == null) throw new ArgumentNullException(nameof(phases));
            _phases = new IDescentPhase[Order.Length];
            for (int i = 0; i < phases.Count; i++)
            {
                int at = IndexOf(phases[i].Phase);
                if (at < 0 || _phases[at] != null) throw new ArgumentException($"{phases[i].Phase} is not a DESCENT phase, or is given twice", nameof(phases));
                _phases[at] = phases[i];
            }

            for (int i = 0; i < _phases.Length; i++)
            {
                if (_phases[i] == null) throw new ArgumentException($"no strategy for {Order[i]}", nameof(phases));
            }
        }

        public IReadOnlyList<ProgramPhase> Sequence => ReadOnlyOrder;

        public IDescentPhase Get(ProgramPhase phase)
        {
            int at = phase == ProgramPhase.None ? 0 : IndexOf(phase);
            if (at < 0) throw new ArgumentOutOfRangeException(nameof(phase), phase, "not a DESCENT phase");
            return _phases[at];
        }

        public ProgramPhase Next(ProgramPhase phase)
        {
            int at = IndexOf(phase);
            if (at < 0) throw new ArgumentOutOfRangeException(nameof(phase), phase, "not a DESCENT phase");
            return Order[System.Math.Min(Order.Length - 1, at + 1)];
        }

        public bool HoldsLandingAzimuth(ProgramPhase phase, in ControlInput command) =>
            command.AttitudeMode == AttitudeMode.HoldDirection &&
            (phase == ProgramPhase.DescentBraking || phase == ProgramPhase.DescentArmed && command.RequiresActiveControl);

        static int IndexOf(ProgramPhase phase)
        {
            for (int i = 0; i < Order.Length; i++)
            {
                if (Order[i] == phase)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}

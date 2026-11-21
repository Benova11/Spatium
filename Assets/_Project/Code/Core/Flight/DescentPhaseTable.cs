using System;
using System.Collections.Generic;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IDescentPhaseTable"/>: the strategies given, one per phase, and DESCENT's sequence written once as
    /// data (<see cref="Sequence"/>): ARMED → BRAKING → APPROACH → TERMINAL → CONTACT → LANDED. Engagement may enter it part-way
    /// (<see cref="IDescentEngagement"/>); a phase never skips ahead.
    /// </summary>
    public sealed class DescentPhaseTable : IDescentPhaseTable
    {
        /// <summary>DESCENT's phases in flying order; each hands over to the next, LANDED is the last.</summary>
        public static readonly ProgramPhase[] Sequence =
        {
            ProgramPhase.DescentArmed, ProgramPhase.DescentBraking, ProgramPhase.DescentApproach, ProgramPhase.DescentTerminal,
            ProgramPhase.DescentContact, ProgramPhase.DescentLanded,
        };

        readonly IDescentPhase[] _phases;

        /// <param name="phases">One strategy for each phase of <see cref="Sequence"/>, in any order.</param>
        public DescentPhaseTable(IReadOnlyList<IDescentPhase> phases)
        {
            if (phases == null) throw new ArgumentNullException(nameof(phases));
            _phases = new IDescentPhase[Sequence.Length];
            for (int i = 0; i < phases.Count; i++)
            {
                int at = Array.IndexOf(Sequence, phases[i].Phase);
                if (at < 0 || _phases[at] != null) throw new ArgumentException($"{phases[i].Phase} is not a DESCENT phase, or is given twice", nameof(phases));
                _phases[at] = phases[i];
            }

            for (int i = 0; i < _phases.Length; i++)
            {
                if (_phases[i] == null) throw new ArgumentException($"no strategy for {Sequence[i]}", nameof(phases));
            }
        }

        public IDescentPhase Get(ProgramPhase phase)
        {
            int at = Array.IndexOf(Sequence, phase);
            return _phases[at < 0 ? 0 : at];
        }

        public ProgramPhase Next(ProgramPhase phase)
        {
            int at = Array.IndexOf(Sequence, phase);
            return Sequence[System.Math.Min(Sequence.Length - 1, at + 1)];
        }
    }
}

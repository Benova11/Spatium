using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Spatium.Core.Flight
{
    /// <summary>A program phase written as a strategy (a phase table's entry): the phase it flies.</summary>
    public interface IProgramPhaseStrategy
    {
        ProgramPhase Phase { get; }
    }

    /// <summary>
    /// A program's phases as data (the pattern of <see cref="DescentPhaseTable"/>, generic for the later programs: lunar ASCENT, ENTRY):
    /// the sequence written once, one strategy per phase, the transitions in order. A phase never skips ahead; the program may enter
    /// part-way. Immutable after construction.
    /// </summary>
    public sealed class ProgramPhaseTable<TPhase> where TPhase : class, IProgramPhaseStrategy
    {
        readonly ProgramPhase[] _order;
        readonly TPhase[] _phases;

        /// <param name="order">The program's phases in flying order.</param>
        /// <param name="phases">One strategy for each phase of <paramref name="order"/>, in any order.</param>
        public ProgramPhaseTable(IReadOnlyList<ProgramPhase> order, IReadOnlyList<TPhase> phases)
        {
            if (order == null) throw new ArgumentNullException(nameof(order));
            if (phases == null) throw new ArgumentNullException(nameof(phases));
            _order = new ProgramPhase[order.Count];
            for (int i = 0; i < _order.Length; i++)
            {
                _order[i] = order[i];
            }

            _phases = new TPhase[_order.Length];
            for (int i = 0; i < phases.Count; i++)
            {
                int at = IndexOf(phases[i].Phase);
                if (at < 0 || _phases[at] != null) throw new ArgumentException($"{phases[i].Phase} is not in the sequence, or is given twice", nameof(phases));
                _phases[at] = phases[i];
            }

            for (int i = 0; i < _phases.Length; i++)
            {
                if (_phases[i] == null) throw new ArgumentException($"no strategy for {_order[i]}", nameof(phases));
            }

            Sequence = Array.AsReadOnly(_order);
        }

        /// <summary>The phases in flying order (the UI's phase row).</summary>
        public ReadOnlyCollection<ProgramPhase> Sequence { get; }

        /// <summary>The strategy of <paramref name="phase"/> (the first phase's for <see cref="ProgramPhase.None"/>).</summary>
        public TPhase Get(ProgramPhase phase)
        {
            int at = phase == ProgramPhase.None ? 0 : IndexOf(phase);
            if (at < 0) throw new ArgumentOutOfRangeException(nameof(phase), phase, "not in this program's sequence");
            return _phases[at];
        }

        /// <summary>The phase after <paramref name="phase"/> (the last stays the last).</summary>
        public ProgramPhase Next(ProgramPhase phase)
        {
            int at = IndexOf(phase);
            if (at < 0) throw new ArgumentOutOfRangeException(nameof(phase), phase, "not in this program's sequence");
            return _order[System.Math.Min(_order.Length - 1, at + 1)];
        }

        int IndexOf(ProgramPhase phase)
        {
            for (int i = 0; i < _order.Length; i++)
            {
                if (_order[i] == phase)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}

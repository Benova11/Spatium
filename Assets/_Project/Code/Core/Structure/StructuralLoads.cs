using System;
using System.Collections;
using System.Collections.Generic;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// A vehicle's connection loads from its last evaluated step (derived, per-step data; not saved), in part order — one
    /// per non-root part. Written by <see cref="IStructuralModel"/>, read through <see cref="IStructureReader"/>; the
    /// mutators are internal to Core, so what the reader hands out is read-only outside the simulation. The buffer grows
    /// on demand and is reused: no allocation per step once warm.
    /// </summary>
    public sealed class StructuralLoads : IReadOnlyList<ConnectionLoad>
    {
        ConnectionLoad[] _loads = new ConnectionLoad[16];

        /// <summary>True when the last step computed loads (see <see cref="StructureReadout.IsLoaded"/>).</summary>
        public bool IsLoaded { get; private set; }

        /// <summary>Index of the worst-utilised connection; −1 when there is none.</summary>
        public int WorstIndex { get; private set; } = -1;

        public int Count { get; private set; }

        public ConnectionLoad this[int index] => index >= 0 && index < Count ? _loads[index] : throw new ArgumentOutOfRangeException(nameof(index));

        /// <summary>The worst-utilised connection (default when there is none).</summary>
        public ConnectionLoad Worst => WorstIndex >= 0 ? _loads[WorstIndex] : default;

        /// <summary>Empties the list and marks it not loaded (on rails, destroyed, before any step).</summary>
        internal void Clear()
        {
            Count = 0;
            WorstIndex = -1;
            IsLoaded = false;
        }

        /// <summary>Empties the list to be filled for a step.</summary>
        internal void Begin()
        {
            Count = 0;
            WorstIndex = -1;
            IsLoaded = true;
        }

        /// <summary>Appends one connection's load, keeping track of the worst.</summary>
        internal void Add(in ConnectionLoad load)
        {
            if (Count == _loads.Length)
            {
                Array.Resize(ref _loads, Count * 2);
            }

            if (WorstIndex < 0 || load.Utilisation > _loads[WorstIndex].Utilisation)
            {
                WorstIndex = Count;
            }

            _loads[Count++] = load;
        }

        public IEnumerator<ConnectionLoad> GetEnumerator()
        {
            for (int i = 0; i < Count; i++)
            {
                yield return _loads[i];
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

using System;

namespace Spatium.Gameplay.Session
{
    /// <summary>
    /// A reusable, growable array of one event type. Grows (doubling) only when a frame raises more events than ever
    /// before, so steady-state frames allocate nothing.
    /// </summary>
    public sealed class SimulationEventBuffer<T> where T : struct
    {
        T[] _items;

        public SimulationEventBuffer(int capacity)
        {
            _items = new T[Math.Max(1, capacity)];
        }

        /// <summary>Events held.</summary>
        public int Count { get; private set; }

        /// <summary>The held event at <paramref name="index"/> (0 = the first raised).</summary>
        public ref readonly T this[int index] => ref _items[index];

        public void Add(in T item)
        {
            if (Count == _items.Length)
            {
                Array.Resize(ref _items, _items.Length * 2);
            }

            _items[Count++] = item;
        }

        public void Clear() => Count = 0;
    }
}

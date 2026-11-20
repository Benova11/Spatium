using System;
using System.Collections.Generic;

namespace Spatium.Core.Random
{
    /// <summary>
    /// Named, seeded <see cref="Pcg32"/> child streams (architecture rules Sec.11.5). Each system
    /// draws from its own stream, so adding draws in one system never shifts another's sequence. The
    /// whole set exports to a <see cref="RandomStreamsState"/> and resumes from one, so a saved game
    /// continues the exact sequence it was on. Never <c>UnityEngine.Random</c> for anything seeded.
    /// </summary>
    public sealed class RandomStreams : IRandomStreams, IRandomStreamsSnapshot
    {
        // Mixed into the root seed to derive a stream's PCG sequence (increment) independently of
        // its PCG seed, so the two words of a stream never come from the same hash.
        const int SequenceSalt = unchecked((int)0x9E3779B9);

        readonly Dictionary<string, Pcg32> _streams = new(StringComparer.Ordinal);
        int _seed;

        public RandomStreams(int seed)
        {
            _seed = seed;
        }

        public int Seed => _seed;

        /// <summary>Rebuilds the streams exactly as they were when <see cref="Export"/> was called (tests, tools).</summary>
        public static RandomStreams Restore(in RandomStreamsState state)
        {
            var streams = new RandomStreams(state.Seed);
            streams.Import(in state);
            return streams;
        }

        /// <summary>
        /// Overwrites the live streams in place. Phases hold their <see cref="IRandomStream"/> from
        /// construction, so a loaded save must reach those same objects (rules Sec.11.5); a stream the save knows
        /// and this set has not handed out yet is created, a live stream the save does not know restarts
        /// from its derived state, and the seed must match the save's.
        /// </summary>
        public void Import(in RandomStreamsState state)
        {
            if (state.Seed != _seed)
            {
                throw new ArgumentException($"The saved streams belong to seed {state.Seed}, not {_seed}.", nameof(state));
            }

            // A live stream the save does not list was untouched when the save was made: it goes back
            // to its derived start, so loading is deterministic whatever was drawn since.
            foreach (var pair in _streams)
            {
                pair.Value.Restore(Derive(pair.Key));
            }

            var saved = state.Streams ?? Array.Empty<RandomStreamEntry>();
            for (var i = 0; i < saved.Length; i++)
            {
                ref readonly var entry = ref saved[i];
                if (string.IsNullOrEmpty(entry.Name))
                {
                    throw new ArgumentException("A saved stream needs a name.", nameof(state));
                }

                if (_streams.TryGetValue(entry.Name, out var existing))
                {
                    existing.Restore(in entry.State);
                }
                else
                {
                    _streams.Add(entry.Name, new Pcg32(in entry.State));
                }
            }
        }

        public void Reseed(int seed)
        {
            _seed = seed;
            foreach (var pair in _streams)
            {
                var fresh = Derive(pair.Key);
                pair.Value.Restore(fresh);
            }
        }

        public IRandomStream Get(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("A stream needs a name.", nameof(name));
            }

            if (!_streams.TryGetValue(name, out var stream))
            {
                stream = new Pcg32(Derive(name));
                _streams.Add(name, stream);
            }

            return stream;
        }

        /// <summary>The state a stream of this name starts from under the current seed.</summary>
        Pcg32State Derive(string name)
        {
            var pcgSeed = (ulong)(uint)DeriveSeed(_seed, name);
            var pcgSequence = (ulong)(uint)DeriveSeed(_seed ^ SequenceSalt, name);
            return new Pcg32(pcgSeed, pcgSequence).Export();
        }

        public RandomStreamsState Export()
        {
            var entries = new RandomStreamEntry[_streams.Count];
            var i = 0;
            foreach (var pair in _streams)
            {
                entries[i].Name = pair.Key;
                entries[i].State = pair.Value.Export();
                i++;
            }

            Array.Sort(entries, CompareByName);
            return new RandomStreamsState { Seed = _seed, Streams = entries };
        }

        static int CompareByName(RandomStreamEntry a, RandomStreamEntry b) => string.CompareOrdinal(a.Name, b.Name);

        /// <summary>
        /// Stable across runtimes and platforms (string.GetHashCode is not): FNV-1a over the name,
        /// mixed with the root seed.
        /// </summary>
        public static int DeriveSeed(int seed, string name)
        {
            unchecked
            {
                var hash = 2166136261u ^ (uint)seed;
                for (var i = 0; i < name.Length; i++)
                {
                    hash ^= name[i];
                    hash *= 16777619u;
                }

                return (int)hash;
            }
        }
    }
}

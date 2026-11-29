using System;
using System.Collections.Generic;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// The reference <see cref="IOrbitalAssetRegistry"/> over one <see cref="OrbitalAssetRegistryState"/>. Records stay in ascending id
    /// order whatever order they were added in, so the state (and its hash) depends on what is held, not on how it got there.
    /// </summary>
    public sealed class OrbitalAssetRegistry : IOrbitalAssetRegistry
    {
        readonly OrbitalAssetRegistryState _state;

        public OrbitalAssetRegistry(OrbitalAssetRegistryState state)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
        }

        public IReadOnlyList<OrbitalAssetRecord> Records => _state.Records;

        public bool TryGet(OrbitalAssetId id, out OrbitalAssetRecord record)
        {
            int index = IndexOf(id);
            record = index >= 0 ? _state.Records[index] : null;
            return index >= 0;
        }

        public OrbitalAssetId Reserve(int count)
        {
            if (count < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            var first = new OrbitalAssetId(_state.NextId);
            _state.NextId = checked(_state.NextId + count);
            return first;
        }

        public void Add(OrbitalAssetRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            if (record.Id.Value < 1)
            {
                throw new ArgumentException($"An asset's id is positive, not {record.Id.Value} (Reserve issues them).", nameof(record));
            }

            if (record.Id.Value >= _state.NextId)
            {
                throw new ArgumentException($"{record.Id} was never issued (Reserve first).", nameof(record));
            }

            int index = IndexOf(record.Id);
            if (index >= 0)
            {
                throw new ArgumentException($"{record.Id} is already held.", nameof(record));
            }

            _state.Records.Insert(~index, record);
        }

        public bool Remove(OrbitalAssetId id)
        {
            int index = IndexOf(id);
            if (index < 0)
            {
                return false;
            }

            _state.Records.RemoveAt(index);
            return true;
        }

        public void Restore(OrbitalAssetRegistryState saved)
        {
            if (saved == null)
            {
                throw new ArgumentNullException(nameof(saved));
            }

            if (ReferenceEquals(saved, _state))
            {
                return;
            }

            // Records are immutable: the references are shared, the list is not. Inserted in id order, so a hand-edited save cannot break it.
            _state.Records.Clear();
            int highest = 0;
            for (int i = 0; i < saved.Records.Count; i++)
            {
                OrbitalAssetRecord record = saved.Records[i];
                int index = IndexOf(record.Id);
                if (index >= 0)
                {
                    throw new ArgumentException($"{record.Id} appears twice.", nameof(saved));
                }

                _state.Records.Insert(~index, record);
                highest = System.Math.Max(highest, record.Id.Value);
            }

            _state.NextId = System.Math.Max(saved.NextId, highest + 1);
        }

        /// <summary>The index of <paramref name="id"/>, or the complement of where it would go.</summary>
        int IndexOf(OrbitalAssetId id)
        {
            List<OrbitalAssetRecord> records = _state.Records;
            int lo = 0, hi = records.Count - 1;
            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                int value = records[mid].Id.Value;
                if (value == id.Value)
                {
                    return mid;
                }

                if (value < id.Value)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            return ~lo;
        }
    }
}

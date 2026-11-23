using System;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The alert feed's store (split from <see cref="AlertFeed"/>, S5 T5): a fixed set of slots, each one alert as data; raising,
    /// holding while a condition is true, expiring by lifetime, and ranking the line (most severe, most recent) with the count behind
    /// the badge. Allocation-free.
    /// </summary>
    sealed class AlertBoard
    {
        public const int Capacity = 16;

        sealed class Slot
        {
            public bool Active;
            public int Serial;
            public AlertKind Kind;
            public AlertLevel Level;
            public bool Sticky;
            public string Subject;
            public string Subject2;
            public double Value;
            public double Value2;
            public double Value3;
            public double Value4;
            public int Code;
            public float Remaining;
        }

        readonly Slot[] _slots = new Slot[Capacity];
        int _nextSerial = 1;

        public AlertBoard()
        {
            for (int i = 0; i < Capacity; i++)
            {
                _slots[i] = new Slot();
            }
        }

        public bool HasAlert { get; private set; }
        public HudAlert Current { get; private set; }
        public int OthersCount { get; private set; }
        public AlertLevel HighestLevel { get; private set; }

        public bool IsActive(AlertKind kind) => Find(kind, null) != null;

        public bool IsActive(AlertKind kind, string subject) => Find(kind, subject) != null;

        /// <summary>Counts the event alerts' lifetimes down by a frame.</summary>
        public void Expire(float frameSeconds)
        {
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (slot.Active && !float.IsPositiveInfinity(slot.Remaining))
                {
                    slot.Remaining -= frameSeconds;
                    slot.Active = slot.Remaining > 0;
                }
            }
        }

        /// <summary>Every active alert of <paramref name="kind"/> quotes <paramref name="value"/> now.</summary>
        public void SetValue(AlertKind kind, double value)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_slots[i].Active && _slots[i].Kind == kind)
                {
                    _slots[i].Value = value;
                }
            }
        }

        /// <summary>Clears every alert, the sticky ones too (a checkpoint restore: the vehicle lost no longer is).</summary>
        public void ClearAll()
        {
            for (int i = 0; i < Capacity; i++)
            {
                _slots[i].Active = false;
            }
        }

        public void ClearKind(AlertKind kind)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_slots[i].Active && _slots[i].Kind == kind)
                {
                    _slots[i].Active = false;
                }
            }
        }

        public void SelectCurrent()
        {
            Slot best = null;
            int active = 0;
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Active)
                {
                    continue;
                }

                active++;
                if (best == null || slot.Level > best.Level || (slot.Level == best.Level && slot.Serial > best.Serial))
                {
                    best = slot;
                }
            }

            HasAlert = best != null;
            OthersCount = System.Math.Max(0, active - 1);
            if (best != null)
            {
                HighestLevel = best.Level;
                Current = new HudAlert(best.Serial, best.Kind, best.Level, best.Sticky, best.Subject, best.Subject2, best.Value, best.Value2, best.Code,
                    best.Value3, best.Value4);
            }
        }

        /// <summary>A condition alert: present while <paramref name="active"/>, its level, subjects and values refreshed each frame.</summary>
        public void Hold(AlertKind kind, AlertLevel level, bool active, string subject, string subject2, double value, double value2,
            double value3 = double.NaN, double value4 = double.NaN, int code = 0)
        {
            Slot slot = Find(kind, null);
            if (!active)
            {
                if (slot != null)
                {
                    slot.Active = false;
                }

                return;
            }

            if (slot == null)
            {
                Raise(kind, level, false, subject, subject2, value, value2, float.PositiveInfinity, code, value3, value4);
                return;
            }

            if (slot.Level != level)
            {
                // A change of level is a new alert on the line (it may now outrank another).
                slot.Level = level;
                slot.Serial = _nextSerial++;
            }

            slot.Subject = subject ?? string.Empty;
            slot.Subject2 = subject2 ?? string.Empty;
            slot.Value = value;
            slot.Value2 = value2;
            slot.Value3 = value3;
            slot.Value4 = value4;
            slot.Code = code;
        }

        public void Raise(AlertKind kind, AlertLevel level, bool sticky, string subject, string subject2, double value, double value2, float lifetime,
            int code = 0, double value3 = double.NaN, double value4 = double.NaN)
        {
            Slot slot = Find(kind, subject) ?? Free();
            bool fresh = !slot.Active || slot.Kind != kind;
            slot.Active = true;
            slot.Kind = kind;
            slot.Level = level;
            slot.Sticky = sticky;
            slot.Subject = subject ?? string.Empty;
            slot.Subject2 = subject2 ?? string.Empty;
            slot.Value = value;
            slot.Value2 = value2;
            slot.Value3 = value3;
            slot.Value4 = value4;
            slot.Code = code;
            slot.Remaining = sticky ? float.PositiveInfinity : lifetime;
            if (fresh)
            {
                slot.Serial = _nextSerial++;
            }
        }

        /// <summary>The active slot of this kind (and subject, unless null).</summary>
        Slot Find(AlertKind kind, string subject)
        {
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (slot.Active && slot.Kind == kind && (subject == null || string.Equals(slot.Subject, subject, StringComparison.Ordinal)))
                {
                    return slot;
                }
            }

            return null;
        }

        /// <summary>A free slot, or the oldest non-sticky one when all are in use.</summary>
        Slot Free()
        {
            Slot oldest = null;
            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Active)
                {
                    return slot;
                }

                if (!slot.Sticky && (oldest == null || slot.Serial < oldest.Serial))
                {
                    oldest = slot;
                }
            }

            return oldest ?? _slots[0];
        }
    }
}

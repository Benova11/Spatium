using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Which saves are kept and what they are called on disk (living-vehicle UX §11.2): per flight the newest <see cref="QuickKept"/>
    /// quicksaves; of the autosaves the launch one (kept for the flight's life: "Revert to launch" loads it), the newest
    /// <see cref="MilestonesKept"/> milestones and the newest <see cref="PeriodicKept"/> periodic/leaving ones; named saves until deleted.
    /// Pure: the saver asks it for an id before writing and for what to delete after.
    /// </summary>
    public sealed class SaveSlotPolicy
    {
        /// <summary>Quicksaves kept per flight (the newest and the previous: F5 never asks).</summary>
        public const int QuickKept = 2;

        /// <summary>Milestone autosaves kept per flight besides the launch one.</summary>
        public const int MilestonesKept = 10;

        /// <summary>Periodic and leaving-the-flight autosaves kept per flight.</summary>
        public const int PeriodicKept = 3;

        /// <summary>The longest name a named save takes (as a design's name, <c>DesignNames.MaxLength</c>).</summary>
        public const int MaxNameLength = 48;

        /// <summary>True for a name a named save accepts: not blank, at most <see cref="MaxNameLength"/> characters.</summary>
        public bool IsValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= MaxNameLength;

        /// <summary>
        /// The storage id for a new save: <c>q-</c>/<c>a-</c> + flight + UTC stamp for quick and auto saves (unique per moment, a suffix
        /// if taken), <c>n-</c> + a file-safe slug of the name + its hash for a named one (the same name maps to the same id, so saving
        /// again replaces it). File-name safe: letters, digits and dashes only.
        /// </summary>
        public string NewSlotId(SaveSlotKind kind, string flightId, string name, DateTime savedUtc, ICollection<string> taken)
        {
            if (kind == SaveSlotKind.Named)
            {
                return "n-" + Slug(name.Trim()) + "-" + Fnv(name.Trim()).ToString("x8", CultureInfo.InvariantCulture);
            }

            string stem = (kind == SaveSlotKind.Quick ? "q-" : "a-") + Slug(flightId) + "-" + savedUtc.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
            string id = stem;
            for (int n = 2; taken != null && taken.Contains(id); n++)
            {
                id = stem + "-" + n.ToString(CultureInfo.InvariantCulture);
            }

            return id;
        }

        /// <summary>
        /// The saves of <paramref name="written"/>'s flight and ring that fall out now that it was written (never <paramref name="written"/>
        /// itself, never a named save, never another flight's).
        /// </summary>
        public List<string> Expired(SaveEntry written, IReadOnlyList<SaveEntry> entries)
        {
            var expired = new List<string>();
            if (written.Kind == SaveSlotKind.Named)
            {
                return expired;
            }

            Ring ring = RingOf(written);
            var same = new List<SaveEntry>();
            for (int i = 0; i < entries.Count; i++)
            {
                SaveEntry entry = entries[i];
                if (entry.Kind == written.Kind && entry.FlightId == written.FlightId && RingOf(entry) == ring && entry.SlotId != written.SlotId)
                {
                    same.Add(entry);
                }
            }

            // Newest first; the one just written counts as the newest.
            same.Sort((a, b) => b.SavedUtc != a.SavedUtc ? b.SavedUtc.CompareTo(a.SavedUtc) : string.CompareOrdinal(b.SlotId, a.SlotId));
            int keep = KeptIn(ring) - 1;
            for (int i = keep; i < same.Count; i++)
            {
                expired.Add(same[i].SlotId);
            }

            return expired;
        }

        enum Ring
        {
            Quick,
            Launch,
            Milestone,
            Periodic,
        }

        static Ring RingOf(SaveEntry entry)
        {
            if (entry.Kind == SaveSlotKind.Quick)
            {
                return Ring.Quick;
            }

            switch (entry.Moment)
            {
                case AutosaveMoment.Launch:
                    return Ring.Launch;
                case AutosaveMoment.Periodic:
                case AutosaveMoment.LeavingFlight:
                    return Ring.Periodic;
                default:
                    return Ring.Milestone;
            }
        }

        static int KeptIn(Ring ring)
        {
            switch (ring)
            {
                case Ring.Quick:
                    return QuickKept;
                case Ring.Launch:
                    return 1;
                case Ring.Periodic:
                    return PeriodicKept;
                default:
                    return MilestonesKept;
            }
        }

        static string Slug(string text)
        {
            var slug = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    slug.Append(char.ToLowerInvariant(c));
                }
                else if (slug.Length > 0 && slug[slug.Length - 1] != '_')
                {
                    slug.Append('_');
                }

                if (slug.Length >= 32)
                {
                    break;
                }
            }

            return slug.Length == 0 ? "save" : slug.ToString().TrimEnd('_');
        }

        static uint Fnv(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text)
            {
                unchecked
                {
                    hash = (hash ^ c) * 16777619;
                }
            }

            return hash;
        }
    }
}

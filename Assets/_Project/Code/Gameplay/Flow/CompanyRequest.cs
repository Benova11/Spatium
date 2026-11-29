using System;

namespace Spatium.Gameplay.Flow
{
    /// <summary>
    /// What the company scene opens with, passed through the game flow as plain data (immutable): a new company from a seed, or the
    /// company save it takes up (the title screen's <c>New company</c> and <c>Continue</c>, UX year-one §10).
    /// </summary>
    public sealed class CompanyRequest
    {
        CompanyRequest(string seed, string resumeSlotId)
        {
            Seed = seed ?? string.Empty;
            ResumeSlotId = resumeSlotId ?? string.Empty;
        }

        /// <summary>The year's seed (a new company); empty when it comes from a save.</summary>
        public string Seed { get; }

        /// <summary>The company save to take up; empty for a new company.</summary>
        public string ResumeSlotId { get; }

        public bool Resumes => ResumeSlotId.Length > 0;

        public static CompanyRequest New(string seed)
        {
            if (string.IsNullOrEmpty(seed)) throw new ArgumentException("A new company needs a seed.", nameof(seed));
            return new CompanyRequest(seed, string.Empty);
        }

        public static CompanyRequest Resume(string slotId)
        {
            if (string.IsNullOrEmpty(slotId)) throw new ArgumentException("Name the save to take up.", nameof(slotId));
            return new CompanyRequest(string.Empty, slotId);
        }
    }

    /// <summary>The request the running (or loading) company scene was opened with. Read by its startup commands.</summary>
    public interface ICompanyRequestSource
    {
        /// <summary>Set by the game flow before the company scene loads.</summary>
        CompanyRequest CurrentCompany { get; }
    }
}

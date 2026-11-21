using System;

namespace Spatium.Core.Contact
{
    /// <summary>Contact v1 tunables (one home; the engine side maps them from the simulation settings asset).</summary>
    public sealed class ContactSettings
    {
        public ContactSettings(double destructionSpeed, ContactLaws laws, SettlingRule settling, TouchdownLimits limits, double reachMargin)
        {
            if (!(reachMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(reachMargin));
            ReachMargin = reachMargin;
            if (!(destructionSpeed > 0)) throw new ArgumentOutOfRangeException(nameof(destructionSpeed));
            DestructionSpeed = destructionSpeed;
            Laws = laws ?? throw new ArgumentNullException(nameof(laws));
            Settling = settling ?? throw new ArgumentNullException(nameof(settling));
            Limits = limits ?? throw new ArgumentNullException(nameof(limits));
        }

        /// <summary>
        /// The design values: a hull meeting the ground above 5 m/s is destroyed (T10 astrodynamics review: a crew vehicle's
        /// structure and occupants do not survive a 12 m/s hull impact; 5 m/s is (U) — Apollo CM land-landing tolerances were of that
        /// order, and the legs' own limits govern below it); the laws', settling rule's and limits' defaults; contact looked for within 100 m.
        /// </summary>
        public static ContactSettings Default => new ContactSettings(5.0, ContactLaws.Default, SettlingRule.Default, TouchdownLimits.Default, 100.0);

        /// <summary>Slack on the near-ground test (ground relief across the vehicle's footprint), m.</summary>
        public double ReachMargin { get; }

        /// <summary>A hull point meeting the ground faster than this (relative to the surface) destroys the vehicle, m/s.</summary>
        public double DestructionSpeed { get; }

        public ContactLaws Laws { get; }

        public SettlingRule Settling { get; }

        public TouchdownLimits Limits { get; }
    }
}

using System;

namespace Spatium.Core.Contact
{
    /// <summary>Contact v1 tunables (one home; the engine side maps them from the simulation settings asset).</summary>
    public sealed class ContactSettings
    {
        public ContactSettings(double destructionSpeed, double penetrationTolerance, ContactLaws laws, SettlingRule settling, TouchdownLimits limits)
        {
            if (!(destructionSpeed > 0)) throw new ArgumentOutOfRangeException(nameof(destructionSpeed));
            if (!(penetrationTolerance >= 0)) throw new ArgumentOutOfRangeException(nameof(penetrationTolerance));
            DestructionSpeed = destructionSpeed;
            PenetrationTolerance = penetrationTolerance;
            Laws = laws ?? throw new ArgumentNullException(nameof(laws));
            Settling = settling ?? throw new ArgumentNullException(nameof(settling));
            Limits = limits ?? throw new ArgumentNullException(nameof(limits));
        }

        /// <summary>The design values: destroyed above 12 m/s, a touchdown starts 1 mm deep; the laws, settling and limits' defaults.</summary>
        public static ContactSettings Default => new ContactSettings(12.0, 1e-3, ContactLaws.Default, SettlingRule.Default, TouchdownLimits.Default);

        /// <summary>A hull point meeting the ground faster than this (relative to the surface) destroys the vehicle, m/s.</summary>
        public double DestructionSpeed { get; }

        /// <summary>How deep a point must be before its contact starts a touchdown, m (rounding-level touches do not).</summary>
        public double PenetrationTolerance { get; }

        public ContactLaws Laws { get; }

        public SettlingRule Settling { get; }

        public TouchdownLimits Limits { get; }
    }
}

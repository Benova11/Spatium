using System;

namespace Spatium.Core.Contact
{
    /// <summary>Contact v0 tunables (one home; the engine side maps them from an asset).</summary>
    public sealed class ContactSettings
    {
        public ContactSettings(double destructionSpeed, double penetrationTolerance)
        {
            if (!(destructionSpeed > 0)) throw new ArgumentOutOfRangeException(nameof(destructionSpeed));
            if (!(penetrationTolerance >= 0)) throw new ArgumentOutOfRangeException(nameof(penetrationTolerance));
            DestructionSpeed = destructionSpeed;
            PenetrationTolerance = penetrationTolerance;
        }

        /// <summary>The design values: destroyed above 12 m/s, contact once 1 mm below the ground.</summary>
        public static ContactSettings Default => new ContactSettings(12.0, 1e-3);

        /// <summary>Impact speed relative to the surface above which a vehicle is destroyed, m/s.</summary>
        public double DestructionSpeed { get; }

        /// <summary>How far below the ground the lowest point must be before contact counts, m (absorbs rounding at the pad).</summary>
        public double PenetrationTolerance { get; }
    }
}

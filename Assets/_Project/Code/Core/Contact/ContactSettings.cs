using System;

namespace Spatium.Core.Contact
{
    /// <summary>Contact v1 tunables (one home; the engine side maps them from the simulation settings asset).</summary>
    public sealed class ContactSettings
    {
        public ContactSettings(SurfaceContactTable surfaces, ContactLaws laws, SettlingRule settling, TouchdownLimits limits, double reachMargin)
        {
            if (!(reachMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(reachMargin));
            ReachMargin = reachMargin;
            Surfaces = surfaces ?? throw new ArgumentNullException(nameof(surfaces));
            Laws = laws ?? throw new ArgumentNullException(nameof(laws));
            Settling = settling ?? throw new ArgumentNullException(nameof(settling));
            Limits = limits ?? throw new ArgumentNullException(nameof(limits));
        }

        /// <summary>
        /// The design values: the default hull limits by surface of <see cref="SurfaceContactTable.Default"/> (destroyed above 5 m/s on
        /// land, 15 m/s on water; a hull may carry its own — the capsule's 9 m/s on land — and the legs' own limits govern a legged
        /// touchdown below them); the laws', settling rule's and limits' defaults; contact looked for within 100 m.
        /// </summary>
        public static ContactSettings Default => new ContactSettings(SurfaceContactTable.Default, ContactLaws.Default, SettlingRule.Default, TouchdownLimits.Default, 100.0);

        /// <summary>Slack on the near-ground test (ground relief across the vehicle's footprint), m.</summary>
        public double ReachMargin { get; }

        /// <summary>The default hull touchdown limits by surface kind (hard, destroyed), for hulls without their own.</summary>
        public SurfaceContactTable Surfaces { get; }

        public ContactLaws Laws { get; }

        public SettlingRule Settling { get; }

        public TouchdownLimits Limits { get; }
    }
}

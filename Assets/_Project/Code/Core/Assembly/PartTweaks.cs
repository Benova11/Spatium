using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A design part's tweakables (immutable): tank fill per resource (a resource not listed is full), the engine thrust
    /// limit, and the deployed-preview flag (visual only: it reaches neither the blueprint nor the craft file, UX §10).
    /// </summary>
    public sealed class PartTweaks : IEquatable<PartTweaks>
    {
        /// <summary>Full tanks, no thrust limit, stowed.</summary>
        public static readonly PartTweaks Default = new PartTweaks(Array.Empty<ResourceFill>(), 1.0, false);

        public PartTweaks(IReadOnlyList<ResourceFill> fills, double thrustLimit, bool previewDeployed)
        {
            Fills = fills ?? Array.Empty<ResourceFill>();
            ThrustLimit = thrustLimit;
            PreviewDeployed = previewDeployed;
        }

        /// <summary>Fills set by the player, at most one per resource, in the order first set.</summary>
        public IReadOnlyList<ResourceFill> Fills { get; }
        /// <summary>Engine thrust limit, a fraction of full throttle (1 = none).</summary>
        public double ThrustLimit { get; }
        /// <summary>Show deployables (legs, panels, chutes) deployed in the hall. Visual only.</summary>
        public bool PreviewDeployed { get; }

        /// <summary>The loaded fraction of <paramref name="resource"/> (1 when not set).</summary>
        public double FillOf(ResourceId resource)
        {
            for (int i = 0; i < Fills.Count; i++)
            {
                if (Fills[i].Resource == resource)
                {
                    return Fills[i].Fraction;
                }
            }

            return 1.0;
        }

        /// <summary>A copy with <paramref name="resource"/> loaded to <paramref name="fraction"/> (clamped to 0..1).</summary>
        public PartTweaks WithFill(ResourceId resource, double fraction)
        {
            fraction = fraction < 0 ? 0 : fraction > 1 ? 1 : fraction;
            var fills = new List<ResourceFill>(Fills.Count + 1);
            bool replaced = false;
            for (int i = 0; i < Fills.Count; i++)
            {
                bool match = Fills[i].Resource == resource;
                fills.Add(match ? new ResourceFill(resource, fraction) : Fills[i]);
                replaced |= match;
            }

            if (!replaced)
            {
                fills.Add(new ResourceFill(resource, fraction));
            }

            return new PartTweaks(fills, ThrustLimit, PreviewDeployed);
        }

        /// <summary>A copy with the thrust limit <paramref name="limit"/>.</summary>
        public PartTweaks WithThrustLimit(double limit) => new PartTweaks(Fills, limit, PreviewDeployed);

        /// <summary>A copy with the preview flag set.</summary>
        public PartTweaks WithPreviewDeployed(bool deployed) => new PartTweaks(Fills, ThrustLimit, deployed);

        public bool Equals(PartTweaks other)
        {
            if (other == null || !ThrustLimit.Equals(other.ThrustLimit) || PreviewDeployed != other.PreviewDeployed || Fills.Count != other.Fills.Count)
            {
                return false;
            }

            for (int i = 0; i < Fills.Count; i++)
            {
                if (Fills[i].Resource != other.Fills[i].Resource || !Fills[i].Fraction.Equals(other.Fills[i].Fraction))
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object obj) => obj is PartTweaks other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(ThrustLimit, PreviewDeployed, Fills.Count);
    }
}

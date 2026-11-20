using System;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// The loads a part's joints carry before they fail (immutable, SI; ADR-0018, spec §5). A connection's limit is the
    /// weaker of its two parts' for each component. Authored per part, or derived from the part by
    /// <see cref="StructuralLimitRules.For"/> when none are given.
    /// </summary>
    public sealed class StructuralLimits
    {
        public StructuralLimits(double maxCompression, double maxTension, double maxShear, double maxBending, double maxTorsion)
        {
            if (!(maxCompression > 0) || !(maxTension > 0) || !(maxShear > 0) || !(maxBending > 0) || !(maxTorsion > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(maxCompression), "Structural limits are positive.");
            }

            MaxCompression = maxCompression;
            MaxTension = maxTension;
            MaxShear = maxShear;
            MaxBending = maxBending;
            MaxTorsion = maxTorsion;
        }

        /// <summary>Largest axial force pushing the joint together, N.</summary>
        public double MaxCompression { get; }

        /// <summary>Largest axial force pulling the joint apart, N.</summary>
        public double MaxTension { get; }

        /// <summary>Largest force across the joint axis, N.</summary>
        public double MaxShear { get; }

        /// <summary>Largest moment about an axis across the joint, N·m.</summary>
        public double MaxBending { get; }

        /// <summary>Largest moment about the joint axis, N·m.</summary>
        public double MaxTorsion { get; }
    }
}

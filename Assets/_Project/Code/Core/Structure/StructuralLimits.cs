using System;

namespace Spatium.Core.Structure
{
    /// <summary>
    /// The loads a part's joints carry before they fail (immutable, SI; ADR-0018, spec §5) — failure (ultimate) loads, not
    /// design limits (those are these over <see cref="StructuralLimitRules.UltimateFactor"/>). A connection is checked
    /// against each of its two parts' limits, the part's own <see cref="PressurePreload"/> added to the load its barrel
    /// carries. Authored per part, or derived from the part by <see cref="StructuralLimitRules"/>.
    /// </summary>
    public sealed class StructuralLimits
    {
        public StructuralLimits(double maxCompression, double maxTension, double maxShear, double maxBending, double maxTorsion,
            double pressurePreload = 0)
        {
            if (!(maxCompression > 0) || !(maxTension > 0) || !(maxShear > 0) || !(maxBending > 0) || !(maxTorsion > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(maxCompression), "Structural limits are positive.");
            }

            if (!(pressurePreload >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(pressurePreload), "A pressure preload is a tension, 0 or more.");
            }

            MaxCompression = maxCompression;
            MaxTension = maxTension;
            MaxShear = maxShear;
            MaxBending = maxBending;
            MaxTorsion = maxTorsion;
            PressurePreload = pressurePreload;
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

        /// <summary>
        /// Axial tension the part's barrel carries from its internal pressure, N (p·πr² — the pressure on the domes, reacted
        /// by the wall); 0 for an unpressurised part. It is subtracted from the compression the joint passes through this
        /// part's wall.
        /// </summary>
        public double PressurePreload { get; }
    }
}

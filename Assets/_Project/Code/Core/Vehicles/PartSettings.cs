using System;
using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A blueprint part's settings from the assembly screen (immutable): tank fills (a resource not listed is loaded full)
    /// and the engine thrust limit. The factory applies them when it builds the vehicle, so what flies is what was analysed.
    /// </summary>
    public sealed class PartSettings
    {
        /// <summary>Tanks full, no thrust limit.</summary>
        public static readonly PartSettings Default = new PartSettings(Array.Empty<ResourceFill>(), 1.0);

        public PartSettings(IReadOnlyList<ResourceFill> fills, double thrustLimit)
        {
            Fills = fills ?? Array.Empty<ResourceFill>();
            ThrustLimit = thrustLimit;
        }

        /// <summary>Fills that differ from full, at most one per resource.</summary>
        public IReadOnlyList<ResourceFill> Fills { get; }
        /// <summary>Engine thrust limit, a fraction of full throttle (1 = none; see <c>EnginePerformance.LimitedThrottle</c>).</summary>
        public double ThrustLimit { get; }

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
    }
}

using System;

namespace Spatium.Core.Bodies
{
    /// <summary>
    /// A body's atmosphere (immutable). Airless bodies use the Null Object <see cref="None"/>, never <c>null</c>.
    /// The density/temperature profile is added by the milestone that needs aerodynamics.
    /// </summary>
    public sealed class AtmosphereDefinition
    {
        /// <summary>No atmosphere.</summary>
        public static readonly AtmosphereDefinition None = new AtmosphereDefinition();

        AtmosphereDefinition()
        {
            HasAtmosphere = false;
            Height = 0.0;
        }

        /// <param name="height">Top of the atmosphere above the reference radius, m (&gt; 0).</param>
        public AtmosphereDefinition(double height)
        {
            if (!(height > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "An atmosphere needs a positive height; use AtmosphereDefinition.None for none.");
            }

            HasAtmosphere = true;
            Height = height;
        }

        /// <summary>False for <see cref="None"/>.</summary>
        public bool HasAtmosphere { get; }

        /// <summary>Top of the atmosphere above the reference radius, m; 0 when airless.</summary>
        public double Height { get; }
    }
}

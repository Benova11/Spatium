using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A descent gate (brief §D): a state relative to the site, in the site frame — <see cref="Height"/> above the site,
    /// <see cref="Uprange"/> before it along the approach, moving downrange at <see cref="HorizontalSpeed"/> and vertically at
    /// <see cref="VerticalSpeed"/> relative to the surface — and the tilt limit flown on the way to it. Immutable, SI.
    /// </summary>
    public sealed class DescentGate
    {
        public DescentGate(double height, double uprange, double horizontalSpeed, double verticalSpeed, double maxTilt)
        {
            if (!(height > 0)) throw new ArgumentOutOfRangeException(nameof(height));
            if (!(uprange >= 0)) throw new ArgumentOutOfRangeException(nameof(uprange));
            if (!(horizontalSpeed >= 0)) throw new ArgumentOutOfRangeException(nameof(horizontalSpeed));
            if (!(verticalSpeed <= 0)) throw new ArgumentOutOfRangeException(nameof(verticalSpeed));
            if (!(maxTilt > 0)) throw new ArgumentOutOfRangeException(nameof(maxTilt));
            Height = height;
            Uprange = uprange;
            HorizontalSpeed = horizontalSpeed;
            VerticalSpeed = verticalSpeed;
            MaxTilt = maxTilt;
        }

        /// <summary>m above the site.</summary>
        public double Height { get; }

        /// <summary>m before the site along the approach direction.</summary>
        public double Uprange { get; }

        /// <summary>m/s downrange, surface-relative.</summary>
        public double HorizontalSpeed { get; }

        /// <summary>m/s, positive up (negative: descending).</summary>
        public double VerticalSpeed { get; }

        /// <summary>The thrust's tilt from the local vertical is held under this on the way to the gate, rad (APPROACH; brief 45°).</summary>
        public double MaxTilt { get; }
    }
}

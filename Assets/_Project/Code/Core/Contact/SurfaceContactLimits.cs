using System;
using Spatium.Core.Terrain;

namespace Spatium.Core.Contact
{
    /// <summary>
    /// How a hull meets one kind of surface (immutable data; one row of <see cref="SurfaceContactTable"/>, M5 brief §G): above
    /// <see cref="HardSpeed"/> (sink rate) the touchdown is hard — reported, not enforced — and above <see cref="DestructionSpeed"/> the
    /// vehicle is destroyed. A legged vehicle is judged by its legs' limits (<see cref="TouchdownLimits"/>); these are the hull's.
    /// </summary>
    public sealed class SurfaceContactLimits
    {
        public SurfaceContactLimits(SurfaceKind kind, double hardSpeed, double destructionSpeed)
        {
            if (!(hardSpeed > 0) || !(destructionSpeed >= hardSpeed))
            {
                throw new ArgumentOutOfRangeException(nameof(hardSpeed), "0 < hard ≤ destruction speed.");
            }

            Kind = kind;
            HardSpeed = hardSpeed;
            DestructionSpeed = destructionSpeed;
        }

        public SurfaceKind Kind { get; }

        /// <summary>Sink rate above which a hull touchdown is hard, m/s.</summary>
        public double HardSpeed { get; }

        /// <summary>Impact speed above which the vehicle is destroyed, m/s (on land a hull point's speed into the ground; on water the sink rate).</summary>
        public double DestructionSpeed { get; }
    }
}

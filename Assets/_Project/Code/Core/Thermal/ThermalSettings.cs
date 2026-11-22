using System;

namespace Spatium.Core.Thermal
{
    /// <summary>The part-heating tunables (one home; M5 brief §E "heating on other parts", all (U)).</summary>
    public sealed class ThermalSettings
    {
        public ThermalSettings(double faceRadiusFactor, double sideFluxFactor)
        {
            if (!(faceRadiusFactor > 0) || !(sideFluxFactor >= 0)) throw new ArgumentOutOfRangeException(nameof(faceRadiusFactor));
            FaceRadiusFactor = faceRadiusFactor;
            SideFluxFactor = sideFluxFactor;
        }

        /// <summary>The brief's values: a flat end face heats like a sphere of 3 × its radius; an exposed side at 0.1 × that flux.</summary>
        public static ThermalSettings Default => new ThermalSettings(3.0, 0.1);

        /// <summary>The effective nose radius of a flat windward end face, as a multiple of the part's radius (R_eff ≈ 3r, flat face).</summary>
        public double FaceRadiusFactor { get; }

        /// <summary>An exposed side's flux as a share of its part's windward-face flux.</summary>
        public double SideFluxFactor { get; }
    }
}

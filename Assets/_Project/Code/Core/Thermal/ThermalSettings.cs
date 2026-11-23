using System;

namespace Spatium.Core.Thermal
{
    /// <summary>The heating tunables (one home; M5 brief §E "heating on other parts", all (U); S5 T9 the radiative term).</summary>
    public sealed class ThermalSettings
    {
        public ThermalSettings(double faceRadiusFactor, double sideFluxFactor, double radiativeFactor, double radiativeMinSpeed, double radiativeMaxSpeed)
        {
            if (!(faceRadiusFactor > 0) || !(sideFluxFactor >= 0)) throw new ArgumentOutOfRangeException(nameof(faceRadiusFactor));
            if (!(radiativeFactor >= 0) || !(radiativeMinSpeed > 0) || !(radiativeMaxSpeed > radiativeMinSpeed))
            {
                throw new ArgumentOutOfRangeException(nameof(radiativeFactor));
            }

            FaceRadiusFactor = faceRadiusFactor;
            SideFluxFactor = sideFluxFactor;
            RadiativeFactor = radiativeFactor;
            RadiativeMinSpeed = radiativeMinSpeed;
            RadiativeMaxSpeed = radiativeMaxSpeed;
        }

        /// <summary>
        /// The brief's values: a flat end face heats like a sphere of 3 × its radius; an exposed side at 0.1 × that flux. Radiative heating
        /// (S5 T9, astrodynamics review A4): half the Tauber–Sutton correlation (<see cref="TauberSutton"/>, conservative at lunar return)
        /// over its table's speeds, 9–16 km/s.
        /// </summary>
        public static ThermalSettings Default => new ThermalSettings(3.0, 0.1, 0.5, 9000.0, 16000.0);

        /// <summary>The effective nose radius of a flat windward end face, as a multiple of the part's radius (R_eff ≈ 3r, flat face).</summary>
        public double FaceRadiusFactor { get; }

        /// <summary>An exposed side's flux as a share of its part's windward-face flux.</summary>
        public double SideFluxFactor { get; }

        /// <summary>The share of the Tauber–Sutton radiative flux flown (0.5).</summary>
        public double RadiativeFactor { get; }

        /// <summary>Below this air-relative speed the radiative flux is zero (the correlation's table starts here), m/s.</summary>
        public double RadiativeMinSpeed { get; }

        /// <summary>Above this air-relative speed the correlation is held at its value here (the table's end), m/s.</summary>
        public double RadiativeMaxSpeed { get; }
    }
}

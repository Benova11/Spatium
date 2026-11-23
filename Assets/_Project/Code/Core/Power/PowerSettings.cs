using System;

namespace Spatium.Core.Power
{
    /// <summary>
    /// The electrical power tunables (M6 brief §1; one home, mapped from the simulation settings asset): the solar constant at 1 AU
    /// (Kopp &amp; Lean 2011), the battery's charge and discharge efficiencies, the bus floor (the bus drops) and restart level (it comes
    /// back in sunlight), as fractions of capacity, and the sin ψ below which deployed wings count as edge-on (UX living-vehicle §2.3).
    /// </summary>
    public sealed class PowerSettings
    {
        public PowerSettings(double solarConstant, double astronomicalUnit, double chargeEfficiency, double dischargeEfficiency, double floor,
            double restart, double edgeOnSine)
        {
            if (!(solarConstant > 0) || !(astronomicalUnit > 0)) throw new ArgumentOutOfRangeException(nameof(solarConstant));
            if (!(chargeEfficiency > 0) || chargeEfficiency > 1 || !(dischargeEfficiency > 0) || dischargeEfficiency > 1) throw new ArgumentOutOfRangeException(nameof(chargeEfficiency));
            if (!(floor >= 0) || !(restart > floor) || restart > 1) throw new ArgumentOutOfRangeException(nameof(restart));
            SolarConstant = solarConstant;
            AstronomicalUnit = astronomicalUnit;
            ChargeEfficiency = chargeEfficiency;
            DischargeEfficiency = dischargeEfficiency;
            Floor = floor;
            Restart = restart;
            EdgeOnSine = edgeOnSine;
        }

        public static PowerSettings Default { get; } = new PowerSettings(1361.0, 1.495978707e11, 0.95, 0.95, 0.10, 0.20, 0.5);

        /// <summary>Solar flux at 1 AU, W/m².</summary>
        public double SolarConstant { get; }

        /// <summary>The astronomical unit, m.</summary>
        public double AstronomicalUnit { get; }

        public double ChargeEfficiency { get; }

        public double DischargeEfficiency { get; }

        /// <summary>State of charge at which the bus drops, 0..1.</summary>
        public double Floor { get; }

        /// <summary>State of charge at which a dead bus restarts (with net charge), 0..1.</summary>
        public double Restart { get; }

        /// <summary>Deployed wings with sin ψ below this are edge-on to the Sun.</summary>
        public double EdgeOnSine { get; }

        /// <summary>The solar flux at <paramref name="distance"/> m from the Sun, W/m².</summary>
        public double FluxAt(double distance) => SolarConstant * (AstronomicalUnit / distance) * (AstronomicalUnit / distance);
    }
}

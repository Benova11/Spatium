using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A vehicle's entry as the instruments show it (UX §9.2, §17 <c>entry.*</c>; an immutable snapshot, SI, angles in rad). The
    /// thermal figures come from the thermal phase's state (<c>EntryRecord</c>, the heat shield's module state, the parts'
    /// temperatures); the attitude ones from the air-relative flow now.
    /// </summary>
    public readonly struct EntryReadout
    {
        public EntryReadout(double sensedAcceleration, double peakAcceleration, double stagnationFlux, double heatLoad, double peakFlux, bool hasShield,
            double ablator, double ablatorInitial, double shieldSurfaceTemperature, double shieldTemperatureLimit, double hottestTemperature,
            double hottestLimit, double bank, double bankCommand, double angleOfAttack, double flightPathAngle, Vector3d liftDirection,
            double radiativeFlux = 0, double radiativeHeatLoad = 0, double peakConvectiveFlux = double.NaN, double peakRadiativeFlux = double.NaN,
            double peakAccelerationTime = double.NegativeInfinity)
        {
            PeakAccelerationTime = peakAccelerationTime;
            PeakConvectiveFlux = peakConvectiveFlux;
            PeakRadiativeFlux = peakRadiativeFlux;
            RadiativeFlux = radiativeFlux;
            RadiativeHeatLoad = radiativeHeatLoad;
            SensedAcceleration = sensedAcceleration;
            PeakAcceleration = peakAcceleration;
            StagnationFlux = stagnationFlux;
            HeatLoad = heatLoad;
            PeakFlux = peakFlux;
            HasShield = hasShield;
            Ablator = ablator;
            AblatorInitial = ablatorInitial;
            ShieldSurfaceTemperature = shieldSurfaceTemperature;
            ShieldTemperatureLimit = shieldTemperatureLimit;
            HottestTemperature = hottestTemperature;
            HottestLimit = hottestLimit;
            Bank = bank;
            BankCommand = bankCommand;
            AngleOfAttack = angleOfAttack;
            FlightPathAngle = flightPathAngle;
            LiftDirection = liftDirection;
        }

        /// <summary>The entry's peak convective and radiative stagnation fluxes, W/m² (each its own peak; S5 T8, the round trip's report).</summary>
        public double PeakConvectiveFlux { get; }

        public double PeakRadiativeFlux { get; }

        /// <summary>Sensed (proper) acceleration, m/s² (<c>entry.g</c> × g₀).</summary>
        public double SensedAcceleration { get; }

        /// <summary>Its peak in the air so far, m/s².</summary>
        public double PeakAcceleration { get; }

        /// <summary>When <see cref="PeakAcceleration"/> was reached, s (simulation time; −∞ when unknown).</summary>
        public double PeakAccelerationTime { get; }

        /// <summary>Total stagnation flux (convective cold wall, Sutton–Graves, + radiative, ½ Tauber–Sutton; S5 T9), W/m².</summary>
        public double StagnationFlux { get; }

        /// <summary>Its radiative part, W/m².</summary>
        public double RadiativeFlux { get; }

        /// <summary>Its convective part, W/m².</summary>
        public double ConvectiveFlux => StagnationFlux - RadiativeFlux;

        /// <summary>∫ total stagnation flux dt, J/m².</summary>
        public double HeatLoad { get; }

        /// <summary>∫ radiative stagnation flux dt, J/m².</summary>
        public double RadiativeHeatLoad { get; }

        /// <summary>Peak total stagnation flux so far, W/m².</summary>
        public double PeakFlux { get; }

        /// <summary>True when the vehicle carries a heat shield (the shield figures below mean something).</summary>
        public bool HasShield { get; }

        /// <summary>Ablator left, kg.</summary>
        public double Ablator { get; }

        /// <summary>Ablator the shield started with, kg.</summary>
        public double AblatorInitial { get; }

        /// <summary>The shield's surface temperature (radiative equilibrium), K.</summary>
        public double ShieldSurfaceTemperature { get; }

        /// <summary>The shield's surface limit, K.</summary>
        public double ShieldTemperatureLimit { get; }

        /// <summary>
        /// The temperature of the part nearest its limit (by T/T_limit; the shield excluded), K — the "BOND"/"HEAT" read-out: the bondline
        /// itself is not modelled (M5 brief §E), the lumped part temperature stands in.
        /// </summary>
        public double HottestTemperature { get; }

        /// <summary>That part's limit, K.</summary>
        public double HottestLimit { get; }

        /// <summary>The bank angle now (lift from lift-up about v_rel, + right), rad; NaN with no angle of attack.</summary>
        public double Bank { get; }

        /// <summary>The commanded bank, rad.</summary>
        public double BankCommand { get; }

        /// <summary>Total angle of attack of the heat shield (−Z) to the flow, rad.</summary>
        public double AngleOfAttack { get; }

        /// <summary>Air-relative flight-path angle, rad.</summary>
        public double FlightPathAngle { get; }

        /// <summary>The lift direction (unit, BCI); zero with no angle of attack.</summary>
        public Vector3d LiftDirection { get; }
    }
}

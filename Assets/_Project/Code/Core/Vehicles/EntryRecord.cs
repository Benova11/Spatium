namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// What a vehicle's flight through an atmosphere has done to it so far (saved; written by <c>Thermal.ThermalPhase</c>; UX §17
    /// <c>entry.*</c>, the mission record's peaks): the stagnation flux at its windward nose the last step — the total and its convective
    /// and radiative parts (S5 T9) — the heat loads and the peaks of flux and of sensed acceleration (g). The heat shield's own figures are
    /// on its module state.
    /// </summary>
    public sealed class EntryRecord
    {
        /// <summary>Total stagnation flux the last step (convective + radiative), W/m² (the heat shield's, else the hottest windward face's); 0 out of the air.</summary>
        public double StagnationFlux { get; set; }

        /// <summary>Its convective part (cold wall, Sutton–Graves), W/m².</summary>
        public double ConvectiveFlux { get; set; }

        /// <summary>Its radiative part (½ Tauber–Sutton), W/m².</summary>
        public double RadiativeFlux { get; set; }

        /// <summary>∫ total stagnation flux dt so far, J/m².</summary>
        public double HeatLoad { get; set; }

        /// <summary>∫ radiative stagnation flux dt so far, J/m² (the convective load is <see cref="HeatLoad"/> − this).</summary>
        public double RadiativeHeatLoad { get; set; }

        /// <summary>The highest total stagnation flux so far, W/m².</summary>
        public double PeakFlux { get; set; }

        /// <summary>The highest convective stagnation flux so far, W/m².</summary>
        public double PeakConvectiveFlux { get; set; }

        /// <summary>The highest radiative stagnation flux so far, W/m².</summary>
        public double PeakRadiativeFlux { get; set; }

        /// <summary>Altitude of <see cref="PeakFlux"/>, m.</summary>
        public double PeakFluxAltitude { get; set; }

        /// <summary>The highest sensed (proper) acceleration in the air so far, m/s².</summary>
        public double PeakAcceleration { get; set; }

        /// <summary>Altitude of <see cref="PeakAcceleration"/>, m.</summary>
        public double PeakAccelerationAltitude { get; set; }

        /// <summary>Time of <see cref="PeakAcceleration"/>, s.</summary>
        public double PeakAccelerationTime { get; set; }
    }
}

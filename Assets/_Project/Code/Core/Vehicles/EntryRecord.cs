namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// What a vehicle's flight through an atmosphere has done to it so far (saved; written by <c>Thermal.ThermalPhase</c>; UX §17
    /// <c>entry.*</c>, the mission record's peaks): the stagnation flux at its windward nose the last step, the heat load and the
    /// peaks of flux and of sensed acceleration (g). The heat shield's own figures are on its module state.
    /// </summary>
    public sealed class EntryRecord
    {
        /// <summary>Stagnation convective flux the last step, W/m² (the heat shield's, else the hottest windward face's); 0 out of the air.</summary>
        public double StagnationFlux { get; set; }

        /// <summary>∫ stagnation flux dt so far, J/m².</summary>
        public double HeatLoad { get; set; }

        /// <summary>The highest stagnation flux so far, W/m².</summary>
        public double PeakFlux { get; set; }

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

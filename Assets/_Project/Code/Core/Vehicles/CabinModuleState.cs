namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A crew cabin's state (saved; <c>LifeSupport.LifeSupportRule</c>): the cabin's O₂ and CO₂ masses (NaN until the rule first meets
    /// the cabin and fills it at the nominal partial pressures), the time spent without water, the crew's condition and, once lost,
    /// why and when; the highest CO₂ partial pressure flown (the summary's peak).
    /// </summary>
    public sealed class CabinModuleState : IPartModuleState, ISystemStateCapture
    {
        public double OxygenMass { get; set; } = double.NaN;
        public double CarbonDioxideMass { get; set; } = double.NaN;

        /// <summary>Seconds without water so far.</summary>
        public double DryTime { get; set; }

        public CrewCondition Condition { get; set; }

        public CrewLossCause LossCause { get; set; }

        /// <summary>When the crew was lost, s (NaN while alive).</summary>
        public double LostAt { get; set; } = double.NaN;

        /// <summary>Whether CO₂ removal ran in the last segment: −1 not yet known, 0 stopped, 1 running.</summary>
        public int Scrubbing { get; set; } = -1;

        /// <summary>The highest cabin CO₂ partial pressure so far, Pa.</summary>
        public double PeakCarbonDioxidePressure { get; set; }

        public int CaptureLength => 8;

        public int Capture(double[] buffer, int at)
        {
            buffer[at] = OxygenMass;
            buffer[at + 1] = CarbonDioxideMass;
            buffer[at + 2] = DryTime;
            buffer[at + 3] = (int)Condition;
            buffer[at + 4] = (int)LossCause;
            buffer[at + 5] = LostAt;
            buffer[at + 6] = PeakCarbonDioxidePressure;
            buffer[at + 7] = Scrubbing;
            return at + 8;
        }

        public int Restore(double[] buffer, int at)
        {
            OxygenMass = buffer[at];
            CarbonDioxideMass = buffer[at + 1];
            DryTime = buffer[at + 2];
            Condition = (CrewCondition)(int)buffer[at + 3];
            LossCause = (CrewLossCause)(int)buffer[at + 4];
            LostAt = buffer[at + 5];
            PeakCarbonDioxidePressure = buffer[at + 6];
            Scrubbing = (int)buffer[at + 7];
            return at + 8;
        }
    }
}

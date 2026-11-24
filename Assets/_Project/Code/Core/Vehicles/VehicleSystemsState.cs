namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A vehicle's systems memory (saved; M6 brief §7): the bus (up, or dead since when and why — the restart latch is "dead"), the last
    /// sunlight and link states seen (so eclipse and LOS/AOS events publish once, at their times), the link coverage counted, and the
    /// lowest state of charge flown. A piece split off starts fresh (its bus judged from its own batteries at its first advance).
    /// Batteries, stores, the cabin and RCS propellant live on their parts and go with them.
    /// </summary>
    public sealed class VehicleSystemsState : ISystemStateCapture
    {
        /// <summary>The bus is up (false: dead, waiting for the restart level in sunlight).</summary>
        public bool BusUp { get; set; } = true;

        /// <summary>When the bus last failed, s (NaN: never).</summary>
        public double BusDeadAt { get; set; } = double.NaN;

        /// <summary>Why it failed.</summary>
        public PowerShortfall BusDeadCause { get; set; }

        /// <summary>Last sunlight seen: −1 unknown, 0 shadow, 1 sunlit.</summary>
        public int Sunlit { get; set; } = -1;

        /// <summary>Last link tier seen (<c>Comms.LinkTier</c> as an int); −1 unknown.</summary>
        public int LinkTier { get; set; } = -1;

        /// <summary>Seconds flown with a link, and seconds counted (coverage = the ratio).</summary>
        public double LinkedTime { get; set; }

        public double CountedTime { get; set; }

        /// <summary>The lowest state of charge flown (1 before), and when, s.</summary>
        public double MinimumStateOfCharge { get; set; } = 1;

        public double MinimumStateOfChargeAt { get; set; } = double.NaN;

        /// <summary>Last edge-on state seen (wings deployed, sunlit, load above generation for incidence): −1 unknown, 0 no, 1 yes.</summary>
        public int EdgeOn { get; set; } = -1;

        public int CaptureLength => 10;

        public int Capture(double[] buffer, int at)
        {
            buffer[at] = BusUp ? 1 : 0;
            buffer[at + 1] = BusDeadAt;
            buffer[at + 2] = (int)BusDeadCause;
            buffer[at + 3] = Sunlit;
            buffer[at + 4] = LinkTier;
            buffer[at + 5] = LinkedTime;
            buffer[at + 6] = CountedTime;
            buffer[at + 7] = MinimumStateOfCharge;
            buffer[at + 8] = MinimumStateOfChargeAt;
            buffer[at + 9] = EdgeOn;
            return at + 10;
        }

        public int Restore(double[] buffer, int at)
        {
            BusUp = buffer[at] > 0.5;
            BusDeadAt = buffer[at + 1];
            BusDeadCause = (PowerShortfall)(int)buffer[at + 2];
            Sunlit = (int)buffer[at + 3];
            LinkTier = (int)buffer[at + 4];
            LinkedTime = buffer[at + 5];
            CountedTime = buffer[at + 6];
            MinimumStateOfCharge = buffer[at + 7];
            MinimumStateOfChargeAt = buffer[at + 8];
            EdgeOn = (int)buffer[at + 9];
            return at + 10;
        }
    }
}

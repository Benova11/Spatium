using Spatium.Core.Bodies;

namespace Spatium.Core.Comms
{
    /// <summary>
    /// A vehicle's link at one instant (<see cref="ILinkModel"/>): the tier, the best C/N₀ (dB-Hz) and data rate, the station and antenna
    /// that give it, the range and one-way light time, and — with no link — why (the body hiding every station, none when simply no
    /// station is above its mask, or the bus being dead).
    /// </summary>
    public readonly struct LinkState
    {
        public LinkState(LinkTier tier, double carrierToNoise, double dataRate, string station, int antennaPart, double range, double lightTime,
            BodyId occulter, bool unpowered)
        {
            Tier = tier;
            CarrierToNoise = carrierToNoise;
            DataRate = dataRate;
            Station = station;
            AntennaPart = antennaPart;
            Range = range;
            LightTime = lightTime;
            Occulter = occulter;
            Unpowered = unpowered;
        }

        public LinkTier Tier { get; }

        /// <summary>Best C/N₀, dB-Hz (−∞ with none).</summary>
        public double CarrierToNoise { get; }

        /// <summary>bit/s.</summary>
        public double DataRate { get; }

        /// <summary>The station in contact (or the nearest visible one), null with none.</summary>
        public string Station { get; }

        /// <summary>Instance id of the antenna's part, −1 with none.</summary>
        public int AntennaPart { get; }

        /// <summary>Range to the station, m (NaN with none).</summary>
        public double Range { get; }

        /// <summary>One-way light time, s (NaN with none).</summary>
        public double LightTime { get; }

        /// <summary>With no link: the body between the vehicle and every station above its mask; <see cref="BodyId.None"/> otherwise.</summary>
        public BodyId Occulter { get; }

        /// <summary>With no link: the bus is dead.</summary>
        public bool Unpowered { get; }
    }
}

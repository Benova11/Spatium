namespace Spatium.Core.Vehicles
{
    /// <summary>One leg's peaks over a touchdown.</summary>
    public readonly struct LegTouchdown
    {
        public LegTouchdown(int partInstanceId, double peakCompression, double peakLoad, bool bottomed, bool overloaded)
        {
            PartInstanceId = partInstanceId;
            PeakCompression = peakCompression;
            PeakLoad = peakLoad;
            Bottomed = bottomed;
            Overloaded = overloaded;
        }

        public int PartInstanceId { get; }

        /// <summary>The deepest strut compression, m (clamped to the stroke).</summary>
        public double PeakCompression { get; }

        /// <summary>The largest pad load, N.</summary>
        public double PeakLoad { get; }

        /// <summary>Did the strut reach the end of its stroke?</summary>
        public bool Bottomed { get; }

        /// <summary>Did the pad load exceed the leg's rated <see cref="LandingLegModuleDefinition.MaxLoad"/>?</summary>
        public bool Overloaded { get; }
    }
}

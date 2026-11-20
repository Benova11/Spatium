namespace Spatium.Core.Terrain
{
    /// <summary>A height-field value and its analytic slopes at one place.</summary>
    public readonly struct HeightSample
    {
        public HeightSample(double height, double dLatitude, double dLongitude)
        {
            Height = height;
            DLatitude = dLatitude;
            DLongitude = dLongitude;
        }

        /// <summary>Height above the reference radius, m.</summary>
        public double Height { get; }

        /// <summary>∂h/∂latitude, m/rad.</summary>
        public double DLatitude { get; }

        /// <summary>∂h/∂longitude, m/rad.</summary>
        public double DLongitude { get; }
    }
}

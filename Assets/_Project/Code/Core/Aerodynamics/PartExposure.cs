namespace Spatium.Core.Aerodynamics
{
    /// <summary>
    /// How much of one part's bounding cylinder meets the air (vehicle frame; <see cref="IStackShadowing"/>). End faces are
    /// named by the vehicle axis: <see cref="UpperArea"/> faces +Z (the nose direction), <see cref="LowerArea"/> faces −Z.
    /// </summary>
    public readonly struct PartExposure
    {
        public PartExposure(double upperArea, double lowerArea, double sideLength, double sideCentre)
        {
            UpperArea = upperArea;
            LowerArea = lowerArea;
            SideLength = sideLength;
            SideCentre = sideCentre;
        }

        /// <summary>Exposed area of the end face facing vehicle +Z, m².</summary>
        public double UpperArea { get; }

        /// <summary>Exposed area of the end face facing vehicle −Z, m².</summary>
        public double LowerArea { get; }

        /// <summary>Length of the cylinder's side not enclosed by a wider part, m.</summary>
        public double SideLength { get; }

        /// <summary>Vehicle-frame Z of the centre of the exposed side, m (the part's centre when nothing is exposed).</summary>
        public double SideCentre { get; }
    }
}

using System;

namespace Spatium.Core.Simulation
{
    /// <summary>The on-rails rule's tunables (one home; the engine side maps them from an asset).</summary>
    public sealed class RailsSettings
    {
        public RailsSettings(double attitudeTolerance, double angularRateTolerance, double surfaceMargin, double boundaryTolerance)
        {
            if (!(attitudeTolerance > 0)) throw new ArgumentOutOfRangeException(nameof(attitudeTolerance));
            if (!(angularRateTolerance > 0)) throw new ArgumentOutOfRangeException(nameof(angularRateTolerance));
            if (!(surfaceMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(surfaceMargin));
            if (!(boundaryTolerance >= 0)) throw new ArgumentOutOfRangeException(nameof(boundaryTolerance));
            AttitudeTolerance = attitudeTolerance;
            AngularRateTolerance = angularRateTolerance;
            SurfaceMargin = surfaceMargin;
            BoundaryTolerance = boundaryTolerance;
        }

        /// <summary>The design values: 2°, 0.01 rad/s, 5 km above the highest ground, 1 m.</summary>
        public static RailsSettings Default => new RailsSettings(2.0 * System.Math.PI / 180.0, 0.01, 5000.0, 1.0);

        /// <summary>A pointing hold must be within this angle of its target, rad, before the vehicle goes on rails.</summary>
        public double AttitudeTolerance { get; }

        /// <summary>…and turning slower than this, rad/s.</summary>
        public double AngularRateTolerance { get; }

        /// <summary>Above an airless body, the coasting floor is this far above its highest ground, m.</summary>
        public double SurfaceMargin { get; }

        /// <summary>A vehicle descending within this distance above its floor, m, counts as at the floor (no re-entry loop at a boundary).</summary>
        public double BoundaryTolerance { get; }
    }
}

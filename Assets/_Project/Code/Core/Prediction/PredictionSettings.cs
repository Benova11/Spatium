using System;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// The predictor's tunables (one home per number; the engine side maps them from an asset). <see cref="Default"/> holds
    /// the M4 brief §H values.
    /// </summary>
    public sealed class PredictionSettings
    {
        public PredictionSettings(
            int defaultPatchLimit,
            int maxPatchLimit,
            double maxHorizon,
            double fineTimeTolerance,
            double draggingTimeTolerance,
            double scanStepsPerOrbit,
            int maxScanSamples,
            double terrainSampleSpacing,
            int maxTerrainSamples,
            double conicMatchTolerance)
        {
            if (defaultPatchLimit < 1) throw new ArgumentOutOfRangeException(nameof(defaultPatchLimit));
            if (maxPatchLimit < defaultPatchLimit) throw new ArgumentOutOfRangeException(nameof(maxPatchLimit));
            if (!(maxHorizon > 0)) throw new ArgumentOutOfRangeException(nameof(maxHorizon));
            if (!(fineTimeTolerance > 0)) throw new ArgumentOutOfRangeException(nameof(fineTimeTolerance));
            if (!(draggingTimeTolerance >= fineTimeTolerance)) throw new ArgumentOutOfRangeException(nameof(draggingTimeTolerance));
            if (!(scanStepsPerOrbit >= 8)) throw new ArgumentOutOfRangeException(nameof(scanStepsPerOrbit));
            if (maxScanSamples < 16) throw new ArgumentOutOfRangeException(nameof(maxScanSamples));
            if (!(terrainSampleSpacing > 0)) throw new ArgumentOutOfRangeException(nameof(terrainSampleSpacing));
            if (maxTerrainSamples < 2) throw new ArgumentOutOfRangeException(nameof(maxTerrainSamples));
            if (!(conicMatchTolerance > 0)) throw new ArgumentOutOfRangeException(nameof(conicMatchTolerance));
            DefaultPatchLimit = defaultPatchLimit;
            MaxPatchLimit = maxPatchLimit;
            MaxHorizon = maxHorizon;
            FineTimeTolerance = fineTimeTolerance;
            DraggingTimeTolerance = draggingTimeTolerance;
            ScanStepsPerOrbit = scanStepsPerOrbit;
            MaxScanSamples = maxScanSamples;
            TerrainSampleSpacing = terrainSampleSpacing;
            MaxTerrainSamples = maxTerrainSamples;
            ConicMatchTolerance = conicMatchTolerance;
        }

        /// <summary>
        /// Brief §H and UX §3.3: current + 3 patches by default, at most 6; a 30-day horizon; 1e-6 s fine and 1e-3 s dragging
        /// tolerance; 180 scan steps per orbit, 2e5 samples per scan; terrain sampled every 500 m of track, at most 4,096
        /// samples per arc; a start state matching the cached conic to 1e-9 (relative) reuses the cache.
        /// </summary>
        public static PredictionSettings Default => new PredictionSettings(4, 6, 30.0 * 86400.0, 1e-6, 1e-3, 180.0, 200_000, 500.0, 4096, 1e-9);

        /// <summary>Patches predicted when the caller does not choose (the current one plus three — the free return needs three).</summary>
        public int DefaultPatchLimit { get; }

        /// <summary>The most patches a request may ask for.</summary>
        public int MaxPatchLimit { get; }

        /// <summary>The longest horizon a request may ask for, s.</summary>
        public double MaxHorizon { get; }

        /// <summary>Root-finding time tolerance at <see cref="PredictionPrecision.Fine"/>, s.</summary>
        public double FineTimeTolerance { get; }

        /// <summary>Root-finding time tolerance at <see cref="PredictionPrecision.Dragging"/>, s.</summary>
        public double DraggingTimeTolerance { get; }

        /// <summary>Closest-approach scan steps per the shorter of the vehicle's and the target's orbital time scales.</summary>
        public double ScanStepsPerOrbit { get; }

        /// <summary>The most scan samples one closest-approach search takes (beyond, the rest of the arc is not searched).</summary>
        public int MaxScanSamples { get; }

        /// <summary>Along-track spacing of terrain samples when refining an impact, m.</summary>
        public double TerrainSampleSpacing { get; }

        /// <summary>The most terrain samples per impact search (the spacing widens to fit).</summary>
        public int MaxTerrainSamples { get; }

        /// <summary>Relative position/velocity mismatch under which a new start state counts as on the cached first conic.</summary>
        public double ConicMatchTolerance { get; }

        /// <summary>The time tolerance for <paramref name="precision"/>, s (the one table for the precision kinds).</summary>
        public double TimeTolerance(PredictionPrecision precision)
        {
            switch (precision)
            {
                case PredictionPrecision.Dragging:
                    return DraggingTimeTolerance;
                default:
                    return FineTimeTolerance;
            }
        }
    }
}

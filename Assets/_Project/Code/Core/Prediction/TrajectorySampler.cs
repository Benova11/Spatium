using System;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>The reference <see cref="ITrajectorySampler"/>: even steps in eccentric (or hyperbolic) anomaly.</summary>
    public sealed class TrajectorySampler : ITrajectorySampler
    {
        readonly IBodyCatalog _catalog;
        readonly IOrbitMath _orbitMath;

        public TrajectorySampler(IBodyCatalog catalog, IOrbitMath orbitMath)
        {
            _catalog = catalog;
            _orbitMath = orbitMath;
        }

        public void Sample(TrajectoryPatch patch, Vector3d[] destination, int count)
        {
            if (destination == null || count < 2 || count > destination.Length)
            {
                throw new ArgumentException("Sampling needs a destination holding at least two points.", nameof(count));
            }

            double mu = _catalog.Get(patch.Body).GravitationalParameter;
            OrbitalElements el = patch.Elements;
            double e = el.Eccentricity;
            double n = _orbitMath.MeanMotion(el, mu);
            double startAnomaly = _orbitMath.EccentricAnomalyFromMean(el.MeanAnomalyAtEpoch, e);
            double sweep;

            if (e < 1.0)
            {
                double period = MathD.TwoPi / n;
                if (patch.Duration >= period * (1.0 - 1e-12))
                {
                    sweep = MathD.TwoPi;
                }
                else
                {
                    double endAnomaly = _orbitMath.EccentricAnomalyFromMean(el.MeanAnomalyAtEpoch + n * patch.Duration, e);
                    sweep = MathD.WrapTwoPi(endAnomaly - startAnomaly);
                }
            }
            else
            {
                sweep = _orbitMath.EccentricAnomalyFromMean(el.MeanAnomalyAtEpoch + n * patch.Duration, e) - startAnomaly;
            }

            for (int k = 0; k < count; k++)
            {
                double anomaly = startAnomaly + sweep * k / (count - 1);
                destination[k] = _orbitMath.PositionAtTrueAnomaly(el, _orbitMath.TrueAnomalyFromEccentric(anomaly, e));
            }
        }

        public void SampleInFrame(TrajectoryPatch patch, BodyId frameBody, Vector3d[] destination, int count) =>
            throw new NotSupportedException("Sprint 4 T2: implemented in the next commit.");

        public void SampleInFrameAt(TrajectoryPatch patch, BodyId frameBody, double frameEpoch, Vector3d[] destination, int count) =>
            throw new NotSupportedException("Sprint 4 T2: implemented in the next commit.");

        public bool TrySampleAt(TrajectoryPrediction prediction, double time, BodyId frameBody, out TrajectoryPoint point) =>
            throw new NotSupportedException("Sprint 4 T2: implemented in the next commit.");
    }
}

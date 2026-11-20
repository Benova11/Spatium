using System;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Prediction
{
    /// <summary>
    /// The reference <see cref="ITrajectorySampler"/>: even steps in eccentric (or hyperbolic) anomaly; each point's time from
    /// Kepler's equation (t = t₀ + ΔM/n), so a point can be re-expressed in another body's frame at its own instant.
    /// </summary>
    public sealed class TrajectorySampler : ITrajectorySampler
    {
        readonly IBodyCatalog _catalog;
        readonly IOrbitMath _orbitMath;
        readonly IEphemeris _ephemeris;

        public TrajectorySampler(IBodyCatalog catalog, IOrbitMath orbitMath, IEphemeris ephemeris)
        {
            _catalog = catalog;
            _orbitMath = orbitMath;
            _ephemeris = ephemeris;
        }

        public void Sample(TrajectoryPatch patch, Vector3d[] destination, int count) =>
            Fill(patch, BodyId.None, double.NaN, destination, count, Offset.None);

        public void SampleInFrame(TrajectoryPatch patch, BodyId frameBody, Vector3d[] destination, int count) =>
            Fill(patch, frameBody, double.NaN, destination, count, Offset.AtEachPoint);

        public void SampleInFrameAt(TrajectoryPatch patch, BodyId frameBody, double frameEpoch, Vector3d[] destination, int count) =>
            Fill(patch, frameBody, frameEpoch, destination, count, Offset.AtEpoch);

        public bool TrySampleAt(TrajectoryPrediction prediction, double time, BodyId frameBody, out TrajectoryPoint point)
        {
            point = default;
            if (prediction == null || !prediction.TryGetPatchAt(time, out int index))
            {
                return false;
            }

            TrajectoryPatch patch = prediction.Patches[index];
            double mu = _catalog.Get(patch.Body).GravitationalParameter;
            StateVector state = _orbitMath.Propagate(patch.StartState, mu, time - patch.StartTime);
            BodyId frame = frameBody.IsNone ? patch.Body : frameBody;
            StateVector inFrame = frame == patch.Body ? state : state + _ephemeris.StateRelativeTo(patch.Body, frame, time);
            point = new TrajectoryPoint(index, time, patch.Body, state, frame, inFrame);
            return true;
        }

        public void SampleTimes(TrajectoryPatch patch, double[] destination, int count)
        {
            if (destination == null || count < 2 || count > destination.Length)
            {
                throw new ArgumentException("Sampling needs a destination holding at least two points.", nameof(count));
            }

            double mu = _catalog.Get(patch.Body).GravitationalParameter;
            Sweep(patch, mu, out double startAnomaly, out double sweep, out double n);
            double e = patch.Elements.Eccentricity;
            double startMean = _orbitMath.MeanAnomalyFromEccentric(startAnomaly, e);
            for (int k = 0; k < count; k++)
            {
                double anomaly = startAnomaly + sweep * k / (count - 1);
                destination[k] = patch.StartTime + (_orbitMath.MeanAnomalyFromEccentric(anomaly, e) - startMean) / n;
            }
        }

        /// <summary>The one spacing rule: the start anomaly, the anomaly swept over the patch (one revolution at most) and the mean motion.</summary>
        void Sweep(TrajectoryPatch patch, double mu, out double startAnomaly, out double sweep, out double n)
        {
            OrbitalElements el = patch.Elements;
            double e = el.Eccentricity;
            n = _orbitMath.MeanMotion(el, mu);
            startAnomaly = _orbitMath.EccentricAnomalyFromMean(el.MeanAnomalyAtEpoch, e);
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
        }

        void Fill(TrajectoryPatch patch, BodyId frameBody, double frameEpoch, Vector3d[] destination, int count, Offset offset)
        {
            if (destination == null || count < 2 || count > destination.Length)
            {
                throw new ArgumentException("Sampling needs a destination holding at least two points.", nameof(count));
            }

            if (offset != Offset.None && (frameBody.IsNone || frameBody == patch.Body))
            {
                offset = Offset.None;
            }

            double mu = _catalog.Get(patch.Body).GravitationalParameter;
            OrbitalElements el = patch.Elements;
            double e = el.Eccentricity;
            Sweep(patch, mu, out double startAnomaly, out double sweep, out double n);

            Vector3d fixedOffset = offset == Offset.AtEpoch ? _ephemeris.StateRelativeTo(patch.Body, frameBody, frameEpoch).Position : Vector3d.Zero;
            double startMean = _orbitMath.MeanAnomalyFromEccentric(startAnomaly, e);
            for (int k = 0; k < count; k++)
            {
                double anomaly = startAnomaly + sweep * k / (count - 1);
                Vector3d position = _orbitMath.PositionAtTrueAnomaly(el, _orbitMath.TrueAnomalyFromEccentric(anomaly, e));
                if (offset == Offset.AtEachPoint)
                {
                    double time = patch.StartTime + (_orbitMath.MeanAnomalyFromEccentric(anomaly, e) - startMean) / n;
                    position += _ephemeris.StateRelativeTo(patch.Body, frameBody, time).Position;
                }
                else
                {
                    position += fixedOffset;
                }

                destination[k] = position;
            }
        }

        enum Offset
        {
            None,
            AtEachPoint,
            AtEpoch,
        }
    }
}

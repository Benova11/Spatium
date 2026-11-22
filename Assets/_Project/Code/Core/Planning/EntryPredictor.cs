using System.Collections.Generic;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Prediction;
using Spatium.Core.Terrain;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="IEntryPredictor"/> (M5 brief §B). On each patch in order, about a body whose atmosphere has an
    /// <see cref="EntryCorridor"/>: the conic's next inward crossing of r_EI = R + h_EI (<see cref="IOrbitMath.TryGetTimeToRadius"/>),
    /// taken when it falls inside the patch; the state there by propagation. γ_EI = asin(r̂·v̂) (inertial, as TN D-6725 defines the
    /// corridor), its fit by <see cref="EntryFitRule"/>; the air-relative v − ω × r and its γ and heading in the local east/north/up
    /// frame. <b>Landing point:</b> the interface point in the body-fixed frame at t_EI, flown along the air-relative heading by the
    /// body's <see cref="EntryFootprint.NominalRange"/> on a great circle (<see cref="GreatCircle"/>) — in the body-fixed frame, so the
    /// body's rotation during the entry is included (the ~2° of an 8-min entry) — with its surface kind from the terrain; the
    /// footprint's ends likewise at the short and long ranges; landing time t_EI + the footprint's duration. The ballistic peak-g
    /// bound uses the atmosphere's scale height fitted over <see cref="ScaleHeightBandLow"/>…<see cref="ScaleHeightBandHigh"/> of its
    /// height: H = Δh / ln(ρ_low/ρ_high). Stated: the ground track is a great circle (no crossrange steering, no Coriolis curvature).
    /// </summary>
    public sealed class EntryPredictor : IEntryPredictor
    {
        /// <summary>Lower edge of the scale-height fit, as a fraction of the atmosphere's height (Earth: 35 km).</summary>
        public const double ScaleHeightBandLow = 0.25;

        /// <summary>Upper edge of the scale-height fit, as a fraction of the atmosphere's height (Earth: 70 km).</summary>
        public const double ScaleHeightBandHigh = 0.5;

        readonly IBodyCatalog _catalog;
        readonly IOrbitMath _orbitMath;
        readonly IBodyFrames _frames;
        readonly ITerrainModel _terrain;
        readonly IAtmosphereModel _atmosphere;

        public EntryPredictor(IBodyCatalog catalog, IOrbitMath orbitMath, IBodyFrames frames, ITerrainModel terrain, IAtmosphereModel atmosphere)
        {
            _catalog = catalog;
            _orbitMath = orbitMath;
            _frames = frames;
            _terrain = terrain;
            _atmosphere = atmosphere;
        }

        public void Predict(TrajectoryPrediction prediction, EntryPrediction into) => Predict(prediction, 0, prediction.Patches.Count, into);

        public void Predict(TrajectoryPrediction prediction, int firstPatch, int endPatch, EntryPrediction into)
        {
            into.Clear();
            IReadOnlyList<TrajectoryPatch> patches = prediction.Patches;
            int end = System.Math.Min(endPatch, patches.Count);
            for (int i = System.Math.Max(0, firstPatch); i < end; i++)
            {
                if (TryFill(patches[i], i, into))
                {
                    return;
                }
            }
        }

        bool TryFill(TrajectoryPatch patch, int index, EntryPrediction into)
        {
            CelestialBodyDefinition body = _catalog.Get(patch.Body);
            EntryCorridor corridor = body.Atmosphere.Entry;
            if (!corridor.Exists)
            {
                return false;
            }

            double mu = body.GravitationalParameter;
            double radius = body.Radius + corridor.InterfaceAltitude;
            StateVector start = patch.StartState;
            if (!(start.Position.Magnitude > radius) ||
                !_orbitMath.TryGetTimeToRadius(start, mu, radius, RadialDirection.Inward, out double dt) || patch.StartTime + dt > patch.EndTime)
            {
                return false;
            }

            double time = patch.StartTime + dt;
            StateVector state = _orbitMath.Propagate(start, mu, dt);
            Vector3d up = state.Position.Normalized;
            double speed = state.Velocity.Magnitude;
            double gamma = System.Math.Asin(MathD.Clamp(Vector3d.Dot(up, state.Velocity) / speed, -1, 1));
            Vector3d relative = state.Velocity - _frames.RotationVelocityAt(patch.Body, state.Position);
            double relativeSpeed = relative.Magnitude;
            GeodeticCoordinate where = _frames.ToGeodetic(patch.Body, state.Position, time);
            Vector3d local = _frames.LocalFrameToInertial(patch.Body, where, time).Inverse.Rotate(relative);

            into.HasEntry = true;
            into.Body = patch.Body;
            into.PatchIndex = index;
            into.InterfaceTime = time;
            into.InterfaceState = state;
            into.InterfaceAltitude = corridor.InterfaceAltitude;
            into.Speed = speed;
            into.FlightPathAngle = gamma;
            into.RelativeSpeed = relativeSpeed;
            into.RelativeFlightPathAngle = System.Math.Asin(MathD.Clamp(local.Z / relativeSpeed, -1, 1));
            into.SuperCircular = speed > EntryFitRule.CircularSpeed(mu, radius);
            into.Fit = EntryFitRule.Fit(corridor, mu, radius, gamma, speed);
            into.PeriapsisAltitude = _orbitMath.PeriapsisRadius(patch.Elements) - body.Radius;
            into.InterfacePoint = where;
            into.Heading = System.Math.Atan2(local.X, local.Y);
            double scaleHeight = ScaleHeight(patch.Body, body.Atmosphere.Height);
            into.BallisticPeakDeceleration = scaleHeight > 0
                ? EntryEstimates.BallisticPeakDeceleration(relativeSpeed, into.RelativeFlightPathAngle, scaleHeight)
                : double.NaN;

            EntryFootprint footprint = corridor.Footprint;
            if (footprint != null)
            {
                into.HasLandingPoint = true;
                into.LandingPoint = GreatCircle.Destination(where, into.Heading, footprint.NominalRange / body.Radius);
                into.LandingKind = _terrain.KindAt(patch.Body, into.LandingPoint);
                into.LandingTime = time + footprint.Duration;
                into.FootprintShort = GreatCircle.Destination(where, into.Heading, footprint.ShortRange / body.Radius);
                into.FootprintLong = GreatCircle.Destination(where, into.Heading, footprint.LongRange / body.Radius);
            }

            return true;
        }

        /// <summary>The atmosphere's scale height fitted over the band, m; 0 when it cannot be fitted.</summary>
        double ScaleHeight(BodyId body, double height)
        {
            double low = ScaleHeightBandLow * height, high = ScaleHeightBandHigh * height;
            double ratio = _atmosphere.At(body, low).Density / _atmosphere.At(body, high).Density;
            return ratio > 1 ? (high - low) / System.Math.Log(ratio) : 0;
        }
    }
}

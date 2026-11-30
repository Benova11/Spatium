using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Proving;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// The reference <see cref="IAssetRecorder"/>. Elements always come out of the one <see cref="IOrbitMath"/> (from a state), so every
    /// record follows its conventions for circular and equatorial orbits; an equatorial-frame orbit is built as a state in the body's
    /// equatorial axes and turned into the shared axes by <see cref="IBodyFrames.EquatorToInertial"/>.
    /// </summary>
    public sealed class AssetRecorder : IAssetRecorder
    {
        readonly IBodyCatalog _catalog;
        readonly IOrbitMath _orbits;
        readonly IBodyFrames _frames;

        public AssetRecorder(IBodyCatalog catalog, IOrbitMath orbits, IBodyFrames frames)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _orbits = orbits ?? throw new ArgumentNullException(nameof(orbits));
            _frames = frames ?? throw new ArgumentNullException(nameof(frames));
        }

        public OrbitalAssetRecord FromState(OrbitalAssetId id, string kind, BodyId body, StateVector state, double time) =>
            new OrbitalAssetRecord(id, kind, body, _orbits.ElementsFromState(state, _catalog.Get(body).GravitationalParameter, time));

        public OrbitalAssetRecord FromOrbit(OrbitalAssetId id, string kind, BodyId body, EquatorialOrbit orbit, double epoch)
        {
            CelestialBodyDefinition definition = _catalog.Get(body);
            double periapsis = definition.Radius + orbit.PeriapsisAltitude;
            double apoapsis = definition.Radius + orbit.ApoapsisAltitude;
            if (!(periapsis > 0) || double.IsInfinity(apoapsis))
            {
                throw new ArgumentOutOfRangeException(nameof(orbit), "A recorded orbit is closed, with its periapsis outside the body's centre.");
            }

            // In the equatorial axes these are ordinary elements; the solver gives the state there, the frame turns it, the solver reads it back.
            var equatorial = new OrbitalElements(
                0.5 * (periapsis + apoapsis),
                (apoapsis - periapsis) / (apoapsis + periapsis),
                orbit.Inclination,
                orbit.Placement.NodeAngle,
                orbit.Placement.ArgumentOfPeriapsis,
                orbit.Placement.MeanAnomaly,
                epoch);
            double mu = definition.GravitationalParameter;
            StateVector inEquator = _orbits.StateFromElements(equatorial, mu, epoch);
            QuaternionD toInertial = _frames.EquatorToInertial(body);
            var state = new StateVector(toInertial.Rotate(inEquator.Position), toInertial.Rotate(inEquator.Velocity));
            return new OrbitalAssetRecord(id, kind, body, _orbits.ElementsFromState(state, mu, epoch));
        }

        public bool TryFromAscent(OrbitalAssetId id, string kind, BodyId body, AscentOutcome outcome, OrbitPlacement placement, double epoch, out OrbitalAssetRecord record)
        {
            if (outcome == null || !outcome.ReachedOrbit)
            {
                record = null;
                return false;
            }

            record = FromOrbit(id, kind, body, new EquatorialOrbit(outcome.ApoapsisAltitude, outcome.PeriapsisAltitude, outcome.Inclination, placement), epoch);
            return true;
        }

        public bool TryFromAscent(OrbitalAssetId id, string kind, AscentOutcome outcome, out OrbitalAssetRecord record)
        {
            if (outcome == null || !outcome.ReachedOrbit || !outcome.End.Known)
            {
                record = null;
                return false;
            }

            record = FromState(id, kind, outcome.End.Body, outcome.End.State, outcome.End.Time);
            return true;
        }

        public bool TryFromAscent(OrbitalAssetId id, string kind, AscentOutcome outcome, double liftOffTime, out OrbitalAssetRecord record)
        {
            if (outcome == null || !outcome.ReachedOrbit || !outcome.End.Known)
            {
                record = null;
                return false;
            }

            AscentEndState end = outcome.End;
            double time = liftOffTime + outcome.FlightTime;
            record = FromState(id, kind, end.Body, _frames.CarriedWithRotation(end.Body, end.State, end.Time, time), time);
            return true;
        }

        public void Constellation(OrbitalAssetId firstId, string kind, BodyId body, EquatorialOrbit seed, ConstellationLayout layout, double epoch, List<OrbitalAssetRecord> into)
        {
            if (into == null)
            {
                throw new ArgumentNullException(nameof(into));
            }

            if (layout.Count < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(layout), "An empty layout (use ConstellationLayout's constructor).");
            }

            double nodeStep = MathD.TwoPi / layout.Planes;
            double phaseStep = MathD.TwoPi / layout.SatellitesPerPlane;
            for (int plane = 0; plane < layout.Planes; plane++)
            {
                for (int slot = 0; slot < layout.SatellitesPerPlane; slot++)
                {
                    var placement = new OrbitPlacement(
                        seed.Placement.NodeAngle + plane * nodeStep,
                        seed.Placement.ArgumentOfPeriapsis,
                        seed.Placement.MeanAnomaly + slot * phaseStep + plane * layout.PhaseStepBetweenPlanes);
                    var orbit = new EquatorialOrbit(seed.ApoapsisAltitude, seed.PeriapsisAltitude, seed.Inclination, placement);
                    into.Add(FromOrbit(firstId.Offset(plane * layout.SatellitesPerPlane + slot), kind, body, orbit, epoch));
                }
            }
        }
    }
}

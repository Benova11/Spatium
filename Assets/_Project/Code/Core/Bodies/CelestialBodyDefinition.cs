using System;
using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Bodies
{
    /// <summary>
    /// One celestial body (immutable): a spherical point mass on rails about its parent.
    /// <see cref="SphereOfInfluenceRadius"/> is derived by the <see cref="IBodyCatalog"/> that holds the body
    /// (a·(μ/μ_parent)^(2/5), +∞ for the root); on a definition not yet in a catalog it is NaN.
    /// </summary>
    public sealed class CelestialBodyDefinition
    {
        /// <param name="id">Stable id.</param>
        /// <param name="name">Display name.</param>
        /// <param name="parent">The body this one orbits; <see cref="BodyId.None"/> for the root.</param>
        /// <param name="gravitationalParameter">μ = GM, m³/s².</param>
        /// <param name="radius">Reference (mean equatorial) radius, m.</param>
        /// <param name="siderealRotationPeriod">Rotation period relative to the inertial axes, s (negative = retrograde).</param>
        /// <param name="rotationAngleAtEpoch">Prime-meridian angle at t = 0, rad (see <see cref="IBodyFrames"/>).</param>
        /// <param name="rotationAxis">North pole direction in the inertial axes (normalised here).</param>
        /// <param name="orbit">Mean elements about the parent at their epoch (ignored for the root).</param>
        /// <param name="atmosphere">The atmosphere, or <see cref="AtmosphereDefinition.None"/>.</param>
        public CelestialBodyDefinition(
            BodyId id,
            string name,
            BodyId parent,
            double gravitationalParameter,
            double radius,
            double siderealRotationPeriod,
            double rotationAngleAtEpoch,
            Vector3d rotationAxis,
            OrbitalElements orbit,
            AtmosphereDefinition atmosphere)
            : this(id, name, parent, gravitationalParameter, radius, siderealRotationPeriod, rotationAngleAtEpoch,
                rotationAxis, orbit, atmosphere, double.NaN, null)
        {
        }

        CelestialBodyDefinition(
            BodyId id,
            string name,
            BodyId parent,
            double gravitationalParameter,
            double radius,
            double siderealRotationPeriod,
            double rotationAngleAtEpoch,
            Vector3d rotationAxis,
            OrbitalElements orbit,
            AtmosphereDefinition atmosphere,
            double sphereOfInfluenceRadius,
            IReadOnlyList<GroundStationDefinition> groundStations)
        {
            if (id.IsNone)
            {
                throw new ArgumentException("A body needs an id.", nameof(id));
            }

            if (!(gravitationalParameter > 0) || !(radius > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(gravitationalParameter), $"Body '{id}' needs positive μ and radius.");
            }

            if (rotationAxis.SqrMagnitude <= 0 || siderealRotationPeriod == 0 || double.IsNaN(siderealRotationPeriod))
            {
                throw new ArgumentException($"Body '{id}' needs a rotation axis and a non-zero rotation period.");
            }

            Id = id;
            Name = name ?? id.Value;
            Parent = parent;
            GravitationalParameter = gravitationalParameter;
            Radius = radius;
            SiderealRotationPeriod = siderealRotationPeriod;
            RotationAngleAtEpoch = rotationAngleAtEpoch;
            RotationAxis = rotationAxis.Normalized;
            Orbit = orbit;
            Atmosphere = atmosphere ?? AtmosphereDefinition.None;
            SphereOfInfluenceRadius = sphereOfInfluenceRadius;
            GroundStations = groundStations ?? Array.Empty<GroundStationDefinition>();
        }

        /// <summary>Stable id.</summary>
        public BodyId Id { get; }

        /// <summary>Display name.</summary>
        public string Name { get; }

        /// <summary>The body this one orbits; <see cref="BodyId.None"/> for the root.</summary>
        public BodyId Parent { get; }

        /// <summary>μ = GM, m³/s².</summary>
        public double GravitationalParameter { get; }

        /// <summary>Reference radius, m.</summary>
        public double Radius { get; }

        /// <summary>Sidereal rotation period, s (negative = retrograde).</summary>
        public double SiderealRotationPeriod { get; }

        /// <summary>Prime-meridian angle at t = 0, rad.</summary>
        public double RotationAngleAtEpoch { get; }

        /// <summary>Unit north-pole direction in the inertial axes.</summary>
        public Vector3d RotationAxis { get; }

        /// <summary>Mean elements about <see cref="Parent"/> (ignored for the root).</summary>
        public OrbitalElements Orbit { get; }

        /// <summary>The sphere-of-influence radius, m: a·(μ/μ_parent)^(2/5), +∞ for the root, NaN outside a catalog.</summary>
        public double SphereOfInfluenceRadius { get; }

        /// <summary>The atmosphere (Null Object when airless).</summary>
        public AtmosphereDefinition Atmosphere { get; }

        /// <summary>True for the root body (no parent).</summary>
        public bool IsRoot => Parent.IsNone;

        /// <summary>A copy carrying the catalog-derived sphere-of-influence radius.</summary>
        /// <summary>
        /// The ground stations on this body (M6 brief §3: the Earth's three DSN-like sites); empty for none. Set with
        /// <see cref="WithGroundStations"/>.
        /// </summary>
        public IReadOnlyList<GroundStationDefinition> GroundStations { get; }

        /// <summary>This body with <paramref name="stations"/> as its ground stations.</summary>
        public CelestialBodyDefinition WithGroundStations(IReadOnlyList<GroundStationDefinition> stations) => new CelestialBodyDefinition(
            Id, Name, Parent, GravitationalParameter, Radius, SiderealRotationPeriod, RotationAngleAtEpoch,
            RotationAxis, Orbit, Atmosphere, SphereOfInfluenceRadius, stations);

        internal CelestialBodyDefinition WithSphereOfInfluenceRadius(double radius) => new CelestialBodyDefinition(
            Id, Name, Parent, GravitationalParameter, Radius, SiderealRotationPeriod, RotationAngleAtEpoch,
            RotationAxis, Orbit, Atmosphere, radius, GroundStations);
    }
}

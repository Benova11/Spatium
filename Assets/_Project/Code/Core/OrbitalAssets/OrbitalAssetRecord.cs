using System;
using Spatium.Core.Bodies;
using Spatium.Core.Orbits;

namespace Spatium.Core.OrbitalAssets
{
    /// <summary>
    /// Something left in orbit (a satellite, a spent upper stage, later a station) as a <b>light record</b>, not a vehicle (ADR-0025): the
    /// body it orbits and its elements at an epoch — all an <see cref="IAssetEphemeris"/> needs to place it at any time. Immutable and
    /// serializable. Names, owners, income and health belong to the company game, keyed by <see cref="Id"/>; Core keeps none of them.
    /// </summary>
    public sealed class OrbitalAssetRecord
    {
        // The save reads into a blank instance (StateFieldMap.NewInstance).
        OrbitalAssetRecord()
        {
            Kind = string.Empty;
        }

        /// <param name="id">Its stable id (not <see cref="OrbitalAssetId.None"/>).</param>
        /// <param name="kind">A stable tag for whoever draws or counts it ("satellite", "upper-stage"); data, never switched on in Core.</param>
        /// <param name="body">The body it orbits.</param>
        /// <param name="elements">Its elements about <paramref name="body"/> in the shared J2000 ecliptic axes; their epoch is the record's.</param>
        public OrbitalAssetRecord(OrbitalAssetId id, string kind, BodyId body, OrbitalElements elements)
        {
            if (id.IsNone)
            {
                throw new ArgumentException("An orbital asset needs an id.", nameof(id));
            }

            if (body.IsNone)
            {
                throw new ArgumentException("An orbital asset orbits a body.", nameof(body));
            }

            if (double.IsNaN(elements.SemiMajorAxis) || double.IsInfinity(elements.SemiMajorAxis) || elements.SemiMajorAxis == 0 ||
                !(elements.Eccentricity >= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(elements), "An orbital asset needs a finite, non-zero semi-major axis and e ≥ 0.");
            }

            Id = id;
            Kind = kind ?? string.Empty;
            Body = body;
            Elements = elements;
        }

        public OrbitalAssetId Id { get; private set; }

        /// <summary>A stable tag ("satellite", "upper-stage"); empty for none.</summary>
        public string Kind { get; private set; }

        /// <summary>The body it orbits.</summary>
        public BodyId Body { get; private set; }

        /// <summary>The elements about <see cref="Body"/> (J2000 ecliptic axes) at <see cref="Epoch"/>.</summary>
        public OrbitalElements Elements { get; private set; }

        /// <summary>The time the elements hold at, s since J2000 (the one home of it: <see cref="OrbitalElements.Epoch"/>).</summary>
        public double Epoch => Elements.Epoch;

        public override string ToString() => $"{Id} [{Kind}] about {Body}: {Elements}";
    }
}

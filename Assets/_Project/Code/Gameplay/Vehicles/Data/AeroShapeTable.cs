using System;
using System.Collections.Generic;
using Spatium.Core.Aerodynamics;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// The one table from a part's aero shape id (<see cref="PartAeroData.shape"/>) to Core's <see cref="AeroCoefficients"/>
    /// (rules §7: a kind becomes code in one table only). A row is a builder of the part's coefficients from its data and
    /// size: a fixed preset for most shapes, a part-specific one where the geometry enters (a conical transition). A new
    /// shape is a new row.
    /// </summary>
    public static class AeroShapeTable
    {
        /// <summary>Flat-ended cylinder: tanks, interstages, structure, engines, enclosed payloads.</summary>
        public const string Cylinder = "cylinder";

        /// <summary>A cylinder with a tangent-ogive nose on its +Z end: payload fairings.</summary>
        public const string OgiveNose = "ogive-nose";

        /// <summary>A cylinder with a blunt (conical) capsule nose on its +Z end.</summary>
        public const string BluntNose = "blunt-nose";

        /// <summary>
        /// A conical transition (adapter, flare): narrow end +Z of diameter <see cref="PartAeroData.narrowDiameter"/>, wide
        /// end −Z of the part's bounding diameter (<see cref="AeroCoefficients.ConicalTransition"/>).
        /// </summary>
        public const string ConicalTransition = "conical-transition";

        /// <summary>A capsule's spherical-segment heat shield on its −Z end (<see cref="AeroCoefficients.HeatShield"/>).</summary>
        public const string HeatShield = "heat-shield";

        /// <summary>
        /// A deployable appendage authored deployed but stowed for flight through air (legs, solar wings, the antenna dish):
        /// no drag of its own, no shadow (<see cref="AeroCoefficients.Stowed"/>).
        /// </summary>
        public const string Stowed = "stowed";

        /// <summary>One row: a shape id and the builder of its coefficients from the part's data, radius and length.</summary>
        readonly struct Row
        {
            public Row(string id, Func<PartAeroData, double, double, AeroCoefficients> build)
            {
                Id = id;
                Build = build;
            }

            public string Id { get; }
            public Func<PartAeroData, double, double, AeroCoefficients> Build { get; }
        }

        static readonly Row[] Rows =
        {
            new Row(Cylinder, (data, radius, length) => AeroCoefficients.Cylinder),
            new Row(OgiveNose, (data, radius, length) => AeroCoefficients.OgiveNose),
            new Row(BluntNose, (data, radius, length) => AeroCoefficients.BluntNose),
            new Row(ConicalTransition, (data, radius, length) => AeroCoefficients.ConicalTransition(0.5 * data.narrowDiameter, radius, length)),
            new Row(HeatShield, (data, radius, length) => AeroCoefficients.HeatShield),
            new Row(Stowed, (data, radius, length) => AeroCoefficients.Stowed),
        };

        static readonly string[] ShapeIds = Array.ConvertAll(Rows, row => row.Id);

        /// <summary>Every shape id the table knows.</summary>
        public static IReadOnlyList<string> Ids => ShapeIds;

        /// <summary>
        /// The Core coefficients for a part's data and its bounding <paramref name="radius"/> and <paramref name="length"/>, m:
        /// its shape's, with the scalar overrides applied (a new record only when an override is set). Throws for an unknown
        /// shape id or shape data that does not fit the part, naming the part — bad content fails at load, not in flight.
        /// </summary>
        public static AeroCoefficients Resolve(PartAeroData data, string partId, double radius, double length)
        {
            string shapeId = data == null || string.IsNullOrEmpty(data.shape) ? Cylinder : data.shape;
            int index = Array.IndexOf(ShapeIds, shapeId);
            if (index < 0)
            {
                throw new ArgumentException($"Part '{partId}' names aero shape '{shapeId}', which is not in {nameof(AeroShapeTable)} ({string.Join(", ", ShapeIds)}).");
            }

            AeroCoefficients aero;
            try
            {
                aero = Rows[index].Build(data ?? new PartAeroData(), radius, length);
            }
            catch (ArgumentOutOfRangeException e)
            {
                throw new ArgumentException($"Part '{partId}': its aero shape '{shapeId}' does not fit it ({e.Message}).", e);
            }

            if (data != null && data.skinFriction >= 0)
            {
                aero = aero.WithSkinFriction(data.skinFriction);
            }

            if (data != null && data.normalForce >= 0)
            {
                aero = aero.WithNormalForce(data.normalForce);
            }

            return aero;
        }
    }
}

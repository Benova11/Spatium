using System;
using System.Collections.Generic;
using Spatium.Core.Aerodynamics;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// The one table from a part's aero shape id (<see cref="PartAeroData.shape"/>) to Core's
    /// <see cref="AeroCoefficients"/> presets (rules §7: a kind becomes code in one table only). A new shape is a new row.
    /// </summary>
    public static class AeroShapeTable
    {
        /// <summary>Flat-ended cylinder: tanks, interstages, structure, engines, enclosed payloads.</summary>
        public const string Cylinder = "cylinder";

        /// <summary>A cylinder with an ogive nose on its +Z end: payload fairings.</summary>
        public const string OgiveNose = "ogive-nose";

        /// <summary>A cylinder with a blunt capsule nose on its +Z end.</summary>
        public const string BluntNose = "blunt-nose";

        static readonly string[] ShapeIds = { Cylinder, OgiveNose, BluntNose };
        static readonly AeroCoefficients[] Presets = { AeroCoefficients.Cylinder, AeroCoefficients.OgiveNose, AeroCoefficients.BluntNose };

        /// <summary>Every shape id the table knows.</summary>
        public static IReadOnlyList<string> Ids => ShapeIds;

        /// <summary>The preset for <paramref name="shapeId"/>; false for an unknown id.</summary>
        public static bool TryGetPreset(string shapeId, out AeroCoefficients preset)
        {
            int index = Array.IndexOf(ShapeIds, shapeId);
            preset = index >= 0 ? Presets[index] : null;
            return index >= 0;
        }

        /// <summary>
        /// The Core coefficients for a part's data: its preset, with the scalar overrides applied (a new record only when an
        /// override is set). Throws for an unknown shape id, naming the part — bad content fails at load, not in flight.
        /// </summary>
        public static AeroCoefficients Resolve(PartAeroData data, string partId)
        {
            string shapeId = data == null || string.IsNullOrEmpty(data.shape) ? Cylinder : data.shape;
            if (!TryGetPreset(shapeId, out AeroCoefficients preset))
            {
                throw new ArgumentException($"Part '{partId}' names aero shape '{shapeId}', which is not in {nameof(AeroShapeTable)} ({string.Join(", ", ShapeIds)}).");
            }

            bool skin = data != null && data.skinFriction >= 0;
            bool normal = data != null && data.normalForce >= 0;
            if (!skin && !normal)
            {
                return preset;
            }

            return new AeroCoefficients(preset.TopFaceDrag, preset.BottomFaceDrag, preset.BaseDrag,
                skin ? data.skinFriction : preset.SkinFriction, normal ? data.normalForce : preset.NormalForce,
                preset.TopNoseLength, preset.BottomNoseLength, preset.NormalForceSlope);
        }
    }
}

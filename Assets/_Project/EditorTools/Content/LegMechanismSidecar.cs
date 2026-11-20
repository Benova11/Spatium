using System;
using System.Collections.Generic;
using System.IO;
using Spatium.Gameplay.Vehicles.Data;
using UnityEditor;
using UnityEngine;

namespace Spatium.EditorTools.Content
{
    /// <summary>
    /// Reads a landing leg's numbers from its art sidecar (<c>Art/Parts/&lt;id&gt;/&lt;id&gt;.part.json</c>, written by
    /// <c>tools/blender</c>): the sidecar's <c>mechanism.shock_absorber</c> (stroke, axis, k, c), the deploy time and the pad's
    /// position are the one home of those numbers; the catalogue builder turns them into the leg's module data here.
    /// Positions move from the sidecar's frame (origin at the hinge) to the part frame (origin at the bounding cylinder's
    /// centre, <c>ArtImportBuilder</c>'s rule): z − ½(z_min + z_max).
    /// </summary>
    public static class LegMechanismSidecar
    {
        /// <summary>The pad load a leg is rated for, N (M4 flight-dynamics brief §D: above 150 kN the leg fails).</summary>
        public const double RatedPadLoad = 150e3;

        const string PartsRoot = "Assets/_Project/Art/Parts";

        [Serializable] sealed class Sidecar { public Cylinder bounding_cylinder; public Mechanism mechanism; }
        [Serializable] sealed class Cylinder { public double z_min, z_max; }
        [Serializable] sealed class Mechanism { public double deploy_time_s; public double pad_bottom_below_hinge_m; public Objects objects; public Shock shock_absorber; }
        [Serializable] sealed class Objects { public Pivoted footpad; }
        [Serializable] sealed class Pivoted { public double[] pivot; }
        [Serializable] sealed class Shock { public double stroke_m; public double[] axis; public double k_n_per_m; public double c_ns_per_m; }

        /// <summary>
        /// Gives <paramref name="part"/> its leg module from its sidecar, every run (the sidecar is the home of the numbers, so a
        /// re-exported leg updates the asset without forcing the catalogue).
        /// </summary>
        public static PartAsset WithLeg(PartAsset part)
        {
            part.EditorSetModules(new List<PartModuleData> { Read(part.Id) });
            EditorUtility.SetDirty(part);
            return part;
        }

        /// <summary>The leg module of part <paramref name="partId"/>, from its sidecar.</summary>
        public static LandingLegModuleData Read(string partId)
        {
            string path = $"{PartsRoot}/{partId}/{partId}.part.json";
            Sidecar sidecar = JsonUtility.FromJson<Sidecar>(File.ReadAllText(path));
            Mechanism mechanism = sidecar.mechanism ?? throw new InvalidDataException($"{path} has no mechanism.");
            Shock shock = mechanism.shock_absorber ?? throw new InvalidDataException($"{path} has no shock_absorber.");
            double[] pad = mechanism.objects?.footpad?.pivot ?? throw new InvalidDataException($"{path} has no footpad pivot.");
            double centre = 0.5 * (sidecar.bounding_cylinder.z_min + sidecar.bounding_cylinder.z_max);
            return new LandingLegModuleData
            {
                springStiffness = shock.k_n_per_m,
                damping = shock.c_ns_per_m,
                stroke = shock.stroke_m,
                footX = pad[0],
                footY = pad[1],
                footZ = -mechanism.pad_bottom_below_hinge_m - centre,
                strutAxisX = shock.axis[0],
                strutAxisY = shock.axis[1],
                strutAxisZ = shock.axis[2],
                deployTime = mechanism.deploy_time_s,
                maxLoad = RatedPadLoad,
            };
        }
    }
}

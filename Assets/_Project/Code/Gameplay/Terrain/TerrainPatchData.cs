using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Terrain;
using UnityEngine;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// One patch's mesh as built off the main thread (a reusable buffer, sized once for a <see cref="TerrainMeshShape"/>):
    /// vertices relative to the patch centre in body-fixed axes written in scene order (Core x, z, y), so the patch's scene
    /// rotation is the body's; normals from the height field's analytic gradient; tangents along the detail coordinate's u;
    /// UV0 the shader's detail coordinate (metres on the face, less a whole number of detail periods); UV1 the equirectangular
    /// map coordinate (longitude unwrapped about the patch centre). The job fields say what to build.
    /// </summary>
    public sealed class TerrainPatchData
    {
        public TerrainPatchData(int vertexCount)
        {
            Positions = new Vector3[vertexCount];
            Normals = new Vector3[vertexCount];
            Tangents = new Vector4[vertexCount];
            Detail = new Vector2[vertexCount];
            Scales = new Color[vertexCount];
            Map = new Vector2[vertexCount];
        }

        /// <summary>The body the patch belongs to (job input).</summary>
        public BodyId Body { get; set; }

        /// <summary>Which patch (job input).</summary>
        public TerrainPatchKey Key { get; set; }

        /// <summary>The body's height field (job input; immutable, safe to read from any thread).</summary>
        public BodyHeightField Field { get; set; }

        /// <summary>The body's reference radius, m (job input).</summary>
        public double Radius { get; set; }

        /// <summary>
        /// The direction to the Sun, body-fixed unit (job input): the horizon is baked along its azimuth; zero for none (the body is
        /// the Sun, or no light to shade).
        /// </summary>
        public Vector3d SunDirection { get; set; }

        /// <summary>True when the build threw (job output); the buffer's contents are then meaningless.</summary>
        public bool Failed { get; set; }

        /// <summary>Why the build threw (job output; null when it did not).</summary>
        public string Error { get; set; }

        /// <summary>The patch centre on the ground, body-fixed, m (job output).</summary>
        public Vector3d Centre { get; set; }

        /// <summary>The lowest and highest ground of the patch's grid vertices above the reference radius, m (job output).</summary>
        public double MinHeight { get; set; }

        /// <inheritdoc cref="MinHeight"/>
        public double MaxHeight { get; set; }

        /// <summary>Local bounds of the vertices (job output).</summary>
        public Vector3 BoundsMin { get; set; }

        /// <inheritdoc cref="BoundsMin"/>
        public Vector3 BoundsMax { get; set; }

        public Vector3[] Positions { get; }
        public Vector3[] Normals { get; }
        public Vector4[] Tangents { get; }

        /// <summary>UV0: the detail coordinate, metres.</summary>
        public Vector2[] Detail { get; }

        /// <summary>
        /// The vertex colour, used as data (HDRP Lit passes only two components of each UV): r the height data's sample spacing
        /// there, m; g the detail period, m; b 1 on a skirt's lower edge, 0 on the ground; a the sine of the horizon's elevation
        /// toward the Sun's azimuth (−1 when none was baked): the Sun is hidden while its own elevation's sine is below it.
        /// </summary>
        public Color[] Scales { get; }

        /// <summary>UV1: the equirectangular map coordinate.</summary>
        public Vector2[] Map { get; }
    }
}

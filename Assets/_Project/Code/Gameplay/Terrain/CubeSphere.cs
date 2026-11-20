using Spatium.Core.Math;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>
    /// The cube-to-sphere map of the terrain quadtree (pure). Six faces in Core's body-fixed axes (Z north, X through latitude 0
    /// longitude 0); a face point (s, t) ∈ [−1, 1]² is warped equi-angularly (tan(s·π/4)) before it is projected onto the unit
    /// sphere, so cells are close to the same size everywhere. Points on a shared cube edge map to the same direction from both
    /// faces, so neighbouring patches meet exactly. <see cref="FaceMetres"/> gives a planar coordinate per face (angle × radius)
    /// that the surface shader's procedural detail is anchored to.
    /// </summary>
    public static class CubeSphere
    {
        /// <summary>The number of cube faces.</summary>
        public const int FaceCount = 6;

        const double QuarterPi = System.Math.PI / 4.0;

        // Face normal, s axis, t axis (right-handed: s × t = normal).
        static readonly Vector3d[] Normals = { Vector3d.UnitX, -Vector3d.UnitX, Vector3d.UnitY, -Vector3d.UnitY, Vector3d.UnitZ, -Vector3d.UnitZ };
        static readonly Vector3d[] SAxes = { Vector3d.UnitY, -Vector3d.UnitY, -Vector3d.UnitX, Vector3d.UnitX, Vector3d.UnitY, Vector3d.UnitY };
        static readonly Vector3d[] TAxes = { Vector3d.UnitZ, Vector3d.UnitZ, Vector3d.UnitZ, Vector3d.UnitZ, -Vector3d.UnitX, Vector3d.UnitX };

        /// <summary>The unit direction (body-fixed) of face point (<paramref name="s"/>, <paramref name="t"/>).</summary>
        public static Vector3d Direction(int face, double s, double t)
        {
            Vector3d p = Normals[face] + SAxes[face] * System.Math.Tan(s * QuarterPi) + TAxes[face] * System.Math.Tan(t * QuarterPi);
            return p / p.Magnitude;
        }

        /// <summary>The direction face coordinate s grows in (body-fixed unit vector; project it on the ground's plane for a tangent).</summary>
        public static Vector3d SAxis(int face) => SAxes[face];

        /// <summary>The direction face coordinate t grows in (body-fixed unit vector).</summary>
        public static Vector3d TAxis(int face) => TAxes[face];

        /// <summary>The face's planar coordinate of (s, t) in metres for a sphere of <paramref name="radius"/>: the warp angles times the radius.</summary>
        public static void FaceMetres(double s, double t, double radius, out double u, out double v)
        {
            u = s * QuarterPi * radius;
            v = t * QuarterPi * radius;
        }
    }
}

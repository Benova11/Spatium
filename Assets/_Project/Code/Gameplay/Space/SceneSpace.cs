using Spatium.Core.Math;
using UnityEngine;

namespace Spatium.Gameplay.Space
{
    /// <summary>
    /// The one mapping between Core's right-handed double-precision axes and Unity's left-handed float scene
    /// axes: Core (x, y, z) ↔ scene (x, z, y). Core +Z (north / a vehicle's nose) is scene +Y. Offsets must
    /// already be relative to the floating origin before they are narrowed to float (rules §11.4).
    /// </summary>
    public static class SceneSpace
    {
        public static Vector3 ToScene(Vector3d v) => new Vector3((float)v.X, (float)v.Z, (float)v.Y);

        public static Vector3d ToCore(Vector3 v) => new Vector3d(v.x, v.z, v.y);

        /// <summary>
        /// The same rotation expressed in scene axes. The axis swap is a reflection, so the vector part of the
        /// quaternion flips sign as well as swapping.
        /// </summary>
        public static Quaternion ToScene(QuaternionD q) => new Quaternion(-(float)q.X, -(float)q.Z, -(float)q.Y, (float)q.W);

        public static QuaternionD ToCore(Quaternion q) => new QuaternionD(-q.x, -q.z, -q.y, q.w);
    }
}

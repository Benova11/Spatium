using Spatium.Core.Math;
using UnityEngine;

namespace Spatium.Gameplay.Terrain
{
    /// <summary>One scattered rock: where on the body it sits (body-fixed, m), how it is turned (body-fixed axes in scene order), its size and shape.</summary>
    public struct RockInstance
    {
        /// <summary>The rock's origin, body-fixed, m from the body's centre (below the ground by its sink).</summary>
        public Vector3d Position;

        /// <summary>Its orientation in body-fixed axes written in scene order (as the terrain patches' vertices).</summary>
        public Quaternion Rotation;

        /// <summary>Its size along each axis, m.</summary>
        public Vector3 Scale;

        /// <summary>Which of the body's rock meshes.</summary>
        public int Mesh;
    }
}

using Spatium.Core.Assembly;
using Spatium.Core.Math;
using UnityEngine;

namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// Where the presented design stands in the hall: the design and geometry last presented, and the scene transform of
    /// each tree — the vehicle on the stand with its datum on the stand plane, each loose sub-assembly on the floor beside it.
    /// Read-only; <see cref="Revision"/> increments on every rebuild.
    /// </summary>
    public interface IDesignLayout
    {
        /// <summary>The design last presented.</summary>
        VehicleDesign Design { get; }

        /// <summary>Its derived geometry (Core vehicle frame).</summary>
        DesignGeometry Geometry { get; }

        /// <summary>Increments on every rebuild.</summary>
        int Revision { get; }

        /// <summary>A point of tree <paramref name="treeRoot"/>'s frame (Core, metres) in the hall's scene.</summary>
        Vector3 ToScene(int treeRoot, Vector3d point);

        /// <summary>A direction or rotation of tree <paramref name="treeRoot"/>'s frame in the hall's scene (the trees stand unrotated).</summary>
        Quaternion ToScene(QuaternionD rotation);

        /// <summary>A direction of a tree's frame in the scene.</summary>
        Vector3 DirectionToScene(Vector3d direction);

        /// <summary>The scene pose of a placed part; false when it is not in the design.</summary>
        bool TryGetPartPose(int instanceId, out Vector3 position, out Quaternion rotation);
    }
}

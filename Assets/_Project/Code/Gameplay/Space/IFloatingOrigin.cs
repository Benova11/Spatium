using Spatium.Core.Bodies;
using Spatium.Core.Math;
using UnityEngine;

namespace Spatium.Gameplay.Space
{
    /// <summary>
    /// The world-to-scene transform (rules §11.4, ADR-0012). The scene's axes are the inertial axes (through
    /// <see cref="SceneSpace"/>); its origin is a point in one body's body-centred inertial frame, kept at the
    /// focus. Every view gets its scene position from here — all subtraction happens in double precision.
    /// </summary>
    public interface IFloatingOrigin
    {
        /// <summary>The body whose inertial frame the origin is expressed in.</summary>
        BodyId Body { get; }

        /// <summary>The origin's position in <see cref="Body"/>'s frame, metres.</summary>
        Vector3d Position { get; }

        /// <summary>The simulation time the origin was set for.</summary>
        double Time { get; }

        /// <summary>Scene position of a point given in <paramref name="frame"/>'s body-centred inertial frame.</summary>
        Vector3 ToScene(BodyId frame, Vector3d position);

        /// <summary>The offset from the origin to that point in Core axes, metres — for distances and directions.</summary>
        Vector3d OffsetTo(BodyId frame, Vector3d position);
    }
}

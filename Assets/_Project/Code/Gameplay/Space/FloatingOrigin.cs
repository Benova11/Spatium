using Spatium.Core.Bodies;
using Spatium.Core.Math;
using UnityEngine;

namespace Spatium.Gameplay.Space
{
    /// <inheritdoc cref="IFloatingOrigin" />
    public sealed class FloatingOrigin : IFloatingOrigin, IFloatingOriginControl
    {
        readonly IEphemeris _ephemeris;

        public FloatingOrigin(IEphemeris ephemeris, IBodyCatalog bodies)
        {
            _ephemeris = ephemeris;
            Body = bodies.Root;
        }

        public BodyId Body { get; private set; }

        public Vector3d Position { get; private set; }

        public double Time { get; private set; }

        public void Set(BodyId body, Vector3d position, double time)
        {
            Body = body;
            Position = position;
            Time = time;
        }

        public Vector3 ToScene(BodyId frame, Vector3d position) => SceneSpace.ToScene(OffsetTo(frame, position));

        public Vector3d OffsetTo(BodyId frame, Vector3d position)
        {
            if (frame == Body)
            {
                return position - Position;
            }

            Vector3d frameOrigin = _ephemeris.StateRelativeTo(frame, Body, Time).Position;
            return frameOrigin + position - Position;
        }
    }
}

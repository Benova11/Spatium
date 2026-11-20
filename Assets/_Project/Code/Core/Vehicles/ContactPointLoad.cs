using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>One loaded contact point of the last contact evaluation (derived; read by the support rule, read-outs and views).</summary>
    public readonly struct ContactPointLoad
    {
        public ContactPointLoad(int partInstanceId, ContactElement element, Vector3d point, double normalLoad, double compression, bool bottomed)
        {
            PartInstanceId = partInstanceId;
            Element = element;
            Point = point;
            NormalLoad = normalLoad;
            Compression = compression;
            Bottomed = bottomed;
        }

        public int PartInstanceId { get; }
        public ContactElement Element { get; }

        /// <summary>The contact point (uncompressed pad or rim point), m, vehicle frame.</summary>
        public Vector3d Point { get; }

        /// <summary>The ground's normal force on the point, N (≥ 0).</summary>
        public double NormalLoad { get; }

        /// <summary>A leg's strut compression (clamped to its stroke), or a hull point's penetration, m.</summary>
        public double Compression { get; }

        /// <summary>A leg at the end of its stroke (on its bump stop).</summary>
        public bool Bottomed { get; }
    }
}

using Spatium.Core.Math;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// One external (non-gravitational) force on one part during a step: what the structural model (ADR-0018) needs to
    /// compute connection loads. <b>Force and point are in the vehicle frame</b> (the frame part placements are in), the
    /// point measured from the vehicle-frame origin like <see cref="PartState.Position"/>.
    /// </summary>
    public readonly struct PartForceRecord
    {
        public PartForceRecord(int partIndex, int partInstanceId, PartForceSource source, Vector3d force, Vector3d point)
        {
            PartIndex = partIndex;
            PartInstanceId = partInstanceId;
            Source = source;
            Force = force;
            Point = point;
        }

        /// <summary>Index of the part in <see cref="VehicleState.Parts"/> during that step.</summary>
        public int PartIndex { get; }

        /// <summary>The part's instance id (stable across separations).</summary>
        public int PartInstanceId { get; }

        public PartForceSource Source { get; }

        /// <summary>Force, N, vehicle frame.</summary>
        public Vector3d Force { get; }

        /// <summary>Application point, m, vehicle frame.</summary>
        public Vector3d Point { get; }
    }
}

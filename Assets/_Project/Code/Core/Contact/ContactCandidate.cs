using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Contact
{
    /// <summary>A point of a vehicle that can touch the ground: a deployed leg's pad or a hull rim point.</summary>
    public readonly struct ContactCandidate
    {
        public ContactCandidate(int partIndex, int partInstanceId, int key, Vector3d point, LandingLegModuleDefinition leg)
        {
            PartIndex = partIndex;
            PartInstanceId = partInstanceId;
            Key = key;
            Point = point;
            Leg = leg;
        }

        public int PartIndex { get; }
        public int PartInstanceId { get; }

        /// <summary>Identifies the point from step to step (its part instance and its place on the part): friction's stick anchor is kept by it.</summary>
        public int Key { get; }

        /// <summary>m, vehicle frame (a pad at full extension).</summary>
        public Vector3d Point { get; }

        /// <summary>The leg whose pad this is; null for a hull point.</summary>
        public LandingLegModuleDefinition Leg { get; }

        public ContactElement Element => Leg != null ? ContactElement.Leg : ContactElement.Hull;
    }
}

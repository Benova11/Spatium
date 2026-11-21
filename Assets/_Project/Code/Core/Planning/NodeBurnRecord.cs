using Spatium.Core.Math;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// Where a node's burn began on a vehicle (<c>VehicleState.BurnRecord</c>; <b>saved</b>): the node, the sensed Δv and the time when
    /// thrust first started inside its ignition window — or EXEC's ignition, which seeds it. The one baseline of the burn's remaining
    /// Δv whoever flies it (<c>Flight.BurnRemaining.SinceStart</c>): a take-over keeps it, so the remaining Δv continues. An
    /// immutable value; <c>default</c> (<see cref="IsSet"/> false) is "no burn begun".
    /// </summary>
    public readonly struct NodeBurnRecord
    {
        public NodeBurnRecord(int nodeId, Vector3d sensedAtStart, double startTime)
        {
            NodeId = nodeId;
            SensedAtStart = sensedAtStart;
            StartTime = startTime;
            IsSet = true;
        }

        /// <summary>The plan node whose burn this is.</summary>
        public int NodeId { get; }

        /// <summary>The vehicle's sensed Δv when the burn began, m/s (inertial).</summary>
        public Vector3d SensedAtStart { get; }

        /// <summary>When the burn began, s.</summary>
        public double StartTime { get; }

        /// <summary>True once a burn has been recorded.</summary>
        public bool IsSet { get; }

        /// <summary>True when this records the burn of node <paramref name="nodeId"/>.</summary>
        public bool Covers(int nodeId) => IsSet && NodeId == nodeId;
    }
}

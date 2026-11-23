using Spatium.Core.Math;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// Where a node's burn began on a vehicle (<c>VehicleState.BurnRecord</c>; <b>saved</b>): the node, the sensed Δv and the time when
    /// thrust first started inside its ignition window — or EXEC's ignition, which seeds it. The one baseline of the burn's remaining
    /// Δv whoever flies it (<c>Flight.BurnRemaining.SinceStart</c>): a take-over keeps it, so the remaining Δv continues. An
    /// immutable value; <c>default</c> (<see cref="IsSet"/> false) is "no burn begun".
    /// <para><b>Credit window</b> (S4 review, routed to S5 T4): a hand-flown burn is credited to its node only until
    /// <see cref="CreditUntil"/> (t_n + t½ + the imminent window); the recorder then closes the record (<see cref="WithClosed"/>), freezing
    /// the sensed Δv at the close, so later thrust — a powered descent after a hand-flown deorbit — is never counted against the node.</para>
    /// </summary>
    public readonly struct NodeBurnRecord
    {
        public NodeBurnRecord(int nodeId, Vector3d sensedAtStart, double startTime)
            : this(nodeId, sensedAtStart, startTime, double.PositiveInfinity, false, Vector3d.Zero)
        {
        }

        public NodeBurnRecord(int nodeId, Vector3d sensedAtStart, double startTime, double creditUntil)
            : this(nodeId, sensedAtStart, startTime, creditUntil, false, Vector3d.Zero)
        {
        }

        NodeBurnRecord(int nodeId, Vector3d sensedAtStart, double startTime, double creditUntil, bool closed, Vector3d sensedAtClose)
        {
            NodeId = nodeId;
            SensedAtStart = sensedAtStart;
            StartTime = startTime;
            CreditUntil = creditUntil;
            IsClosed = closed;
            SensedAtClose = sensedAtClose;
            IsSet = true;
        }

        /// <summary>The plan node whose burn this is.</summary>
        public int NodeId { get; }

        /// <summary>The vehicle's sensed Δv when the burn began, m/s (inertial).</summary>
        public Vector3d SensedAtStart { get; }

        /// <summary>When the burn began, s.</summary>
        public double StartTime { get; }

        /// <summary>The end of the node's credit window, s (+∞: open — EXEC's own burn, which ends with the program).</summary>
        public double CreditUntil { get; }

        /// <summary>True once the credit window has closed: thrust after <see cref="SensedAtClose"/> is not this node's.</summary>
        public bool IsClosed { get; }

        /// <summary>The sensed Δv when the window closed, m/s (meaningful with <see cref="IsClosed"/>).</summary>
        public Vector3d SensedAtClose { get; }

        /// <summary>True once a burn has been recorded.</summary>
        public bool IsSet { get; }

        /// <summary>True when this records the burn of node <paramref name="nodeId"/>.</summary>
        public bool Covers(int nodeId) => IsSet && NodeId == nodeId;

        /// <summary>The Δv credited to the node with the vehicle's sensed Δv at <paramref name="sensed"/>: since the start, frozen at the close.</summary>
        public Vector3d Credited(Vector3d sensed) => (IsClosed ? SensedAtClose : sensed) - SensedAtStart;

        /// <summary>This record with its credit window closed at the sensed Δv <paramref name="sensed"/>.</summary>
        public NodeBurnRecord WithClosed(Vector3d sensed) => new NodeBurnRecord(NodeId, SensedAtStart, StartTime, CreditUntil, true, sensed);
    }
}

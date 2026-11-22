using Spatium.Core.Math;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// The burn read-out (planning UX §4.2, §12 <c>burn.*</c>) for the next node, owned and refilled by the read model. Under EXEC the
    /// remaining Δv, time left and firing state are Core's (<c>INodeExecutionStatus</c>); flown by hand the remaining Δv is the planned
    /// vector less the sensed Δv since ignition (one code path chooses). The residual is the program's report (the HUD reads it).
    /// </summary>
    public sealed class BurnReadout
    {
        /// <summary>A future node exists (the burn block and the ADI marker show).</summary>
        public bool HasNode { get; internal set; }

        /// <summary><c>burn.node_id</c>.</summary>
        public int NodeId { get; internal set; }

        /// <summary>The node's number (1-based, time order).</summary>
        public int NodeNumber { get; internal set; }

        /// <summary><c>burn.time_to_ignition_s</c> (negative once past).</summary>
        public double TimeToIgnition { get; internal set; } = double.NaN;

        /// <summary>Seconds to the node itself.</summary>
        public double TimeToNode { get; internal set; } = double.NaN;

        /// <summary>The node's planned Δv, m/s.</summary>
        public double DeltaVPlanned { get; internal set; } = double.NaN;

        /// <summary><c>burn.dv_remaining_mps</c>: planned less sensed since ignition (the planned Δv until sensed Δv exists).</summary>
        public double DeltaVRemaining { get; internal set; } = double.NaN;

        /// <summary><c>burn.remaining_dir</c>: unit inertial direction of the remaining Δv (the ADI marker, the MNV hold).</summary>
        public Vector3d RemainingDirection { get; internal set; }

        /// <summary>The same in the vehicle's axes (nose +Z, top +Y), for the ADI.</summary>
        public Vector3d RemainingInVehicle { get; internal set; }

        /// <summary>Seconds to the node's engage-by (UX return-and-entry §4: <c>burn.engage_by_s</c> − now; negative once past); NaN when unknown.</summary>
        public double TimeToEngageBy { get; internal set; } = double.NaN;

        /// <summary><c>burn.orient_time_s</c>: the turn to the burn vector from the attitude now, s.</summary>
        public double OrientTime { get; internal set; } = double.NaN;

        /// <summary>Burn time at full throttle, s.</summary>
        public double BurnTime { get; internal set; } = double.NaN;

        /// <summary><c>burn.time_left_s</c> at current thrust; NaN until the burn's progress is sensed.</summary>
        public double TimeLeft { get; internal set; } = double.NaN;

        /// <summary><c>burn.attitude_error_rad</c>: nose off the remaining vector.</summary>
        public double AttitudeError { get; internal set; } = double.NaN;

        /// <summary><c>burn.residual_mps</c>; NaN until the execution program reports one.</summary>
        public double Residual { get; internal set; } = double.NaN;

        /// <summary><c>burn.is_firing</c>: the execution program reports the node burning.</summary>
        public bool IsFiring { get; internal set; }

        /// <summary>The remaining Δv comes from sensed thrust (false: the planned vector is shown).</summary>
        public bool IsSensed { get; internal set; }

        /// <summary>The EXEC program flies this node (its remaining Δv, time left and baseline are Core's).</summary>
        public bool IsExecuted { get; internal set; }

        /// <summary>The Δv the burn line shows (<see cref="BurnDeltaVDisplay"/>): planned until ignition, to-go once the burn has begun.</summary>
        public double DeltaVShown { get; internal set; } = double.NaN;

        /// <summary>Resets to "no node".</summary>
        internal void Clear()
        {
            HasNode = false;
            NodeId = NodeNumber = 0;
            TimeToIgnition = TimeToEngageBy = OrientTime = TimeToNode = DeltaVPlanned = DeltaVRemaining = DeltaVShown = BurnTime = TimeLeft = AttitudeError = Residual = double.NaN;
            RemainingDirection = RemainingInVehicle = Vector3d.Zero;
            IsFiring = IsSensed = IsExecuted = false;
        }
    }
}

using Spatium.Core.Bodies;
using Spatium.Core.Math;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The burn the execution program is flying (UX §12 "Burn": <c>burn.node_id</c>, <c>time_to_ignition_s</c>,
    /// <c>dv_remaining_mps</c>, <c>remaining_dir</c>, <c>time_left_s</c>, <c>attitude_error_rad</c>, <c>is_firing</c>), an
    /// immutable value from <see cref="INodeExecutionStatus.TryGetBurn"/>. The residual after the burn is the program's report
    /// (<c>Flight.ProgramStatus.Report</c>).
    /// </summary>
    public readonly struct BurnProgress
    {
        public BurnProgress(int nodeId, BodyId body, double timeToIgnition, Vector3d remaining, double remainingMagnitude, double timeLeft,
            double attitudeError, bool isFiring)
        {
            NodeId = nodeId;
            Body = body;
            TimeToIgnition = timeToIgnition;
            Remaining = remaining;
            RemainingMagnitude = remainingMagnitude;
            TimeLeft = timeLeft;
            AttitudeError = attitudeError;
            IsFiring = isFiring;
        }

        /// <summary>The plan node being flown.</summary>
        public int NodeId { get; }

        /// <summary>The body whose inertial frame <see cref="Remaining"/> is in.</summary>
        public BodyId Body { get; }

        /// <summary>Seconds to ignition (t_n − t½ − now); negative once lit.</summary>
        public double TimeToIgnition { get; }

        /// <summary>
        /// The remaining Δv as an inertial vector, m/s (the ADI manoeuvre marker): Δv_go across the held node vector û plus
        /// <see cref="RemainingMagnitude"/> along it — so it drifts when the burn is off-axis; under an energy cut-off its direction is
        /// the held node vector. The node's vector before ignition.
        /// </summary>
        public Vector3d Remaining { get; }

        /// <summary>
        /// The remaining Δv along the burn, m/s: the <c>rem</c> read-out. On Δv_go: (Δv_node − (sensed − sensed at ignition))·û; on an
        /// energy cut-off (burns of 100 m/s and more, mostly along-track): the energy-equivalent Δv to go (ε_target − ε)/|v| — it
        /// reaches 0 at the planned post-node energy, where the sensed |Δv| has passed the node's by the gravity loss. Negative past
        /// the target.
        /// </summary>
        public double RemainingMagnitude { get; }

        /// <summary>Time left at the current thrust, s (NaN without thrust).</summary>
        public double TimeLeft { get; }

        /// <summary>The nose's angle off the burn vector, rad.</summary>
        public double AttitudeError { get; }

        /// <summary>The engines give thrust for the burn now.</summary>
        public bool IsFiring { get; }
    }
}

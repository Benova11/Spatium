using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The pilot's latest commands for one vehicle, written by the engine side, read by the Control phase at step time.
    /// Rotation input (vehicle frame, +Z nose, +Y up, +X right): pitch +1 = nose up, yaw +1 = nose right, roll +1 = roll
    /// right (clockwise seen from behind). <c>default</c> is throttle 0, no rotation, <see cref="AttitudeMode.Free"/>, no program.
    /// <para>With <see cref="Ascent"/> set the ascent program is engaged: <see cref="GuidancePhase"/> replaces the input every
    /// step with the program's command (carrying the program on) until it completes, then with a disengaged input.</para>
    /// </summary>
    public readonly struct ControlInput
    {
        public ControlInput(
            double throttle,
            double pitch,
            double yaw,
            double roll,
            AttitudeMode attitudeMode,
            Vector3d holdDirection,
            int stageRequestCount,
            AscentParameters ascent = null)
            : this(throttle, pitch, yaw, roll, attitudeMode, holdDirection, stageRequestCount, ascent, NotStamped, AscentOutcome.None, default)
        {
        }

        ControlInput(
            double throttle,
            double pitch,
            double yaw,
            double roll,
            AttitudeMode attitudeMode,
            Vector3d holdDirection,
            int stageRequestCount,
            AscentParameters ascent,
            int ascentBreakStamp,
            AscentOutcome ascentOutcome,
            in PoweredGuidanceMemory guidance)
        {
            Guidance = ascent != null ? guidance : default;
            Ascent = ascent;
            Throttle = throttle;
            Pitch = pitch;
            Yaw = yaw;
            Roll = roll;
            AttitudeMode = attitudeMode;
            HoldDirection = holdDirection;
            StageRequestCount = stageRequestCount;
            // default(ControlInput) carries 0, which a program never runs with (no Ascent); engaged inputs always come
            // through a constructor and start unstamped.
            AscentBreakStamp = ascent != null ? ascentBreakStamp : NotStamped;
            AscentOutcome = ascent == null ? ascentOutcome : AscentOutcome.None;
        }

        /// <summary><see cref="AscentBreakStamp"/> of a program the simulation has not run yet.</summary>
        public const int NotStamped = -1;

        /// <summary>Main throttle, 0..1.</summary>
        public double Throttle { get; }

        /// <summary>−1..1.</summary>
        public double Pitch { get; }

        /// <summary>−1..1.</summary>
        public double Yaw { get; }

        /// <summary>−1..1.</summary>
        public double Roll { get; }

        public AttitudeMode AttitudeMode { get; }

        /// <summary>Target direction (BCI) for <see cref="Flight.AttitudeMode.HoldDirection"/> and <see cref="Flight.AttitudeMode.Manoeuvre"/>.</summary>
        public Vector3d HoldDirection { get; }

        /// <summary>
        /// How many times staging has been requested for this vehicle, counted from 0. Each increase activates one stage
        /// (one per step), so a press is never lost or repeated however frames and steps line up.
        /// </summary>
        public int StageRequestCount { get; }

        /// <summary>The engaged ascent program's parameters; null when no program is engaged (see <see cref="AscentEngaged"/>).</summary>
        public AscentParameters Ascent { get; }

        /// <summary>True when the ascent program flies the vehicle.</summary>
        public bool AscentEngaged => Ascent != null;

        /// <summary>
        /// The vehicle's <c>VehicleState.StructuralBreaks</c> when the engaged program first ran (<see cref="NotStamped"/>
        /// until <see cref="GuidancePhase"/> has run it): the program disengages once the vehicle's count differs.
        /// </summary>
        public int AscentBreakStamp { get; }

        /// <summary>
        /// Why the program last let go, when <see cref="GuidancePhase"/> disengaged it itself (completed, or the vehicle broke
        /// up); <see cref="Flight.AscentOutcome.None"/> while engaged and for any input the engine side wrote.
        /// </summary>
        public AscentOutcome AscentOutcome { get; }

        /// <summary>
        /// The engaged program's memory (powered guidance, carried from step to step: the program keeps no state of its own);
        /// <c>default</c> when no program is engaged or it has not run yet.
        /// </summary>
        public PoweredGuidanceMemory Guidance { get; }

        /// <summary>This input with the ascent program engaged with <paramref name="ascent"/> (or disengaged, for null), not yet run.</summary>
        public ControlInput WithAscent(AscentParameters ascent) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, ascent, NotStamped, AscentOutcome.None, default);

        /// <summary>
        /// The engaged program's command for this step — throttle, a held direction, the stage-request count — carrying the
        /// program, its <paramref name="guidance"/> memory and the vehicle's <paramref name="structuralBreaks"/> count.
        /// </summary>
        internal ControlInput Commanded(double throttle, Vector3d direction, int stageRequestCount, in PoweredGuidanceMemory guidance, int structuralBreaks) =>
            new ControlInput(throttle, 0, 0, 0, AttitudeMode.HoldDirection, direction.Normalized, stageRequestCount, Ascent, structuralBreaks,
                AscentOutcome.None, in guidance);

        /// <summary>This input with the program disengaged by the simulation, for <paramref name="outcome"/>.</summary>
        internal ControlInput DisengagedBy(AscentOutcome outcome) =>
            new ControlInput(Throttle, Pitch, Yaw, Roll, AttitudeMode, HoldDirection, StageRequestCount, null, NotStamped, outcome, default);

        /// <summary>True when any rotation axis is commanded.</summary>
        public bool HasRotationInput => Pitch != 0 || Yaw != 0 || Roll != 0;
    }
}

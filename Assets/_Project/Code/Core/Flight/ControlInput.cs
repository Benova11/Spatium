using Spatium.Core.Math;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The pilot's latest commands for one vehicle, written by the engine side, read by the Control phase at step time.
    /// Rotation input (vehicle frame, +Z nose, +Y up, +X right): pitch +1 = nose up, yaw +1 = nose right, roll +1 = roll
    /// right (clockwise seen from behind). <c>default</c> is throttle 0, no rotation, <see cref="AttitudeMode.Free"/>.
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
            int stageRequestCount)
        {
            Throttle = throttle;
            Pitch = pitch;
            Yaw = yaw;
            Roll = roll;
            AttitudeMode = attitudeMode;
            HoldDirection = holdDirection;
            StageRequestCount = stageRequestCount;
        }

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

        /// <summary>True when any rotation axis is commanded.</summary>
        public bool HasRotationInput => Pitch != 0 || Yaw != 0 || Roll != 0;
    }
}

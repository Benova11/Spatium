namespace Spatium.Services.Input
{
    /// <summary>The player's flight intents for one frame, as plain values (UX spec §5).</summary>
    public readonly struct FlightInputFrame
    {
        public FlightInputFrame(float pitch, float yaw, float roll, float throttleRate, bool throttleFull, bool throttleCut,
            bool stage, bool stabilityToggle, bool fineControl, int holdSelection, bool ascentToggle)
        {
            Pitch = pitch;
            Yaw = yaw;
            Roll = roll;
            ThrottleRate = throttleRate;
            ThrottleFull = throttleFull;
            ThrottleCut = throttleCut;
            Stage = stage;
            StabilityToggle = stabilityToggle;
            FineControl = fineControl;
            HoldSelection = holdSelection;
            AscentToggle = ascentToggle;
        }

        /// <summary>−1 (nose down) … +1 (nose up).</summary>
        public float Pitch { get; }

        /// <summary>−1 (left) … +1 (right).</summary>
        public float Yaw { get; }

        /// <summary>−1 (left) … +1 (right).</summary>
        public float Roll { get; }

        /// <summary>−1 … +1: throttle down / up held.</summary>
        public float ThrottleRate { get; }

        public bool ThrottleFull { get; }

        public bool ThrottleCut { get; }

        /// <summary>Stage pressed this frame.</summary>
        public bool Stage { get; }

        public bool StabilityToggle { get; }

        public bool FineControl { get; }

        /// <summary>Hold-mode key pressed this frame: 0 = off, 1–8 per the UX table; −1 = none.</summary>
        public int HoldSelection { get; }

        /// <summary>Guidance key (G) pressed this frame: engage or disengage the ascent program.</summary>
        public bool AscentToggle { get; }
    }
}

namespace Spatium.Services.Input
{
    /// <summary>The player's flight intents for one frame, as plain values (UX spec §5).</summary>
    public readonly struct FlightInputFrame
    {
        public FlightInputFrame(float pitch, float yaw, float roll, float throttleRate, bool throttleFull, bool throttleCut,
            bool stage, bool stabilityToggle, bool fineControl, int holdSelection, bool ascentToggle, bool programSelect = false,
            bool gearToggle = false, int redesignateDownrange = 0, int redesignateCrossrange = 0, bool coarse = false, bool hint = false,
            bool chuteDeploy = false, bool chuteArmToggle = false, bool wingsToggle = false, bool antennaToggle = false, bool deadBandCycle = false,
            bool systemsToggle = false)
        {
            WingsToggle = wingsToggle;
            AntennaToggle = antennaToggle;
            DeadBandCycle = deadBandCycle;
            SystemsToggle = systemsToggle;
            ChuteDeploy = chuteDeploy;
            ChuteArmToggle = chuteArmToggle;
            ProgramSelect = programSelect;
            GearToggle = gearToggle;
            RedesignateDownrange = redesignateDownrange;
            RedesignateCrossrange = redesignateCrossrange;
            Coarse = coarse;
            Hint = hint;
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

        /// <summary>Program key (G) pressed this frame: engage or disengage the selected program (planning UX §6.1).</summary>
        public bool AscentToggle { get; }

        /// <summary><c>C</c> pressed this frame: step the flight computer's program selection (planning UX §6.1).</summary>
        public bool ProgramSelect { get; }

        /// <summary><c>U</c> pressed this frame: deploy or stow the landing legs (planning UX §7.2).</summary>
        public bool GearToggle { get; }

        /// <summary>Arrow up/down pressed this frame (+1 / −1): move the landing site downrange in APPROACH (planning UX §7.5); 0 none.</summary>
        public int RedesignateDownrange { get; }

        /// <summary>Arrow left/right pressed this frame (+1 left / −1 right): move the landing site crossrange; 0 none.</summary>
        public int RedesignateCrossrange { get; }

        /// <summary><c>Alt</c> held: the redesignation step ×5.</summary>
        public bool Coarse { get; }

        /// <summary><c>F1</c> pressed this frame: dismiss the hint line, or recall the last one (planning UX §10).</summary>
        public bool Hint { get; }

        /// <summary><c>O</c> pressed this frame: deploy the next parachute set (UX return-and-entry §10.1, §13).</summary>
        public bool ChuteDeploy { get; }

        /// <summary><c>Alt+O</c> pressed this frame: arm or disarm the parachutes' barometric switch.</summary>
        public bool ChuteArmToggle { get; }

        /// <summary><c>Alt+U</c> pressed this frame: deploy or stow the solar wings (UX living-vehicle §4).</summary>
        public bool WingsToggle { get; }

        /// <summary><c>Alt+H</c> pressed this frame: deploy or stow the high-gain antenna.</summary>
        public bool AntennaToggle { get; }

        /// <summary><c>Alt+B</c> pressed this frame: the next dead-band (AUTO → 0.5 → 0.1 TIGHT → 5.0 WIDE → AUTO).</summary>
        public bool DeadBandCycle { get; }

        /// <summary><c>F6</c> pressed this frame: expand or collapse the SYSTEMS block.</summary>
        public bool SystemsToggle { get; }
    }
}

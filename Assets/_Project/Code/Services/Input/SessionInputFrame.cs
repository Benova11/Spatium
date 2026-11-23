namespace Spatium.Services.Input
{
    /// <summary>Session-level intents pressed this frame: warp, views, pause, the menu (UX spec §5).</summary>
    public readonly struct SessionInputFrame
    {
        public SessionInputFrame(bool warpUp, bool warpDown, bool warpReset, bool mapToggle, bool pause, bool hideHud,
            bool frameToggle, bool cameraMode, bool cameraReset, bool focusNext, bool focusPrevious, bool revertToLaunch, bool menu = false,
            bool panelLighting = false, bool confirm = false, bool quicksave = false, bool quickload = false)
        {
            Quicksave = quicksave;
            Quickload = quickload;
            Confirm = confirm;
            PanelLighting = panelLighting;
            Menu = menu;
            WarpUp = warpUp;
            WarpDown = warpDown;
            WarpReset = warpReset;
            MapToggle = mapToggle;
            Pause = pause;
            HideHud = hideHud;
            FrameToggle = frameToggle;
            CameraMode = cameraMode;
            CameraReset = cameraReset;
            FocusNext = focusNext;
            FocusPrevious = focusPrevious;
            RevertToLaunch = revertToLaunch;
        }

        public bool WarpUp { get; }
        public bool WarpDown { get; }
        public bool WarpReset { get; }
        public bool MapToggle { get; }
        public bool Pause { get; }
        public bool HideHud { get; }
        public bool FrameToggle { get; }
        public bool CameraMode { get; }
        public bool CameraReset { get; }
        public bool FocusNext { get; }
        public bool FocusPrevious { get; }

        /// <summary>Revert to launch pressed this frame (F10): restart the session from the pad.</summary>
        public bool RevertToLaunch { get; }

        /// <summary>The flight menu key pressed this frame (<c>Esc</c>): open or close the menu.</summary>
        public bool Menu { get; }

        /// <summary>The cockpit's panel lighting key pressed this frame (<c>F4</c>, return UX §13): DAY / DIM / NIGHT.</summary>
        public bool PanelLighting { get; }

        /// <summary><c>Enter</c> pressed this frame (UX return-and-entry §10.4: the mission summary's "Return to the hall").</summary>
        public bool Confirm { get; }

        /// <summary><c>F5</c> pressed this frame (living-vehicle UX §11.2): quicksave.</summary>
        public bool Quicksave { get; }

        /// <summary><c>F9</c> pressed this frame (UX §11.2): load the newest save of this flight — the first press arms, the second loads.</summary>
        public bool Quickload { get; }
    }
}

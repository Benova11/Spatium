namespace Spatium.Services.Input
{
    /// <summary>Session-level intents pressed this frame: warp, views, pause (UX spec §5).</summary>
    public readonly struct SessionInputFrame
    {
        public SessionInputFrame(bool warpUp, bool warpDown, bool warpReset, bool mapToggle, bool pause, bool hideHud,
            bool frameToggle, bool cameraMode, bool cameraReset, bool focusNext, bool focusPrevious)
        {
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
    }
}

namespace Spatium.Gameplay.Hud
{
    /// <summary>One landing leg on the HUD (planning UX §7.2 LEGS): its state, the seconds its deploy or stow has left, its extension
    /// (0..1) and where it stands in plan view (rad from the vehicle's +X towards +Y), an immutable value.</summary>
    public readonly struct LegReadout
    {
        public LegReadout(LegState state, double secondsLeft, double extension, double azimuth)
        {
            State = state;
            SecondsLeft = secondsLeft;
            Extension = extension;
            Azimuth = azimuth;
        }

        public LegState State { get; }

        /// <summary>Seconds until the leg's travel ends (0 at rest).</summary>
        public double SecondsLeft { get; }

        public double Extension { get; }

        /// <summary>The leg's bearing in plan view, rad (vehicle frame: +X right, +Y top).</summary>
        public double Azimuth { get; }
    }
}

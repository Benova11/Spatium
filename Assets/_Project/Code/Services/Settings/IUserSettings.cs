namespace Spatium.Services.Settings
{
    /// <summary>The cockpit view's HUD overlay the player chose (living-vehicle UX §12). Stable values: the settings file records the name.</summary>
    public enum OverlayChoice
    {
        Minimal = 0,
        Full = 1,
        None = 2,
    }

    /// <summary>The graphics quality tier the player chose (UX §12). Stable values.</summary>
    public enum QualityChoice
    {
        Low = 0,
        Medium = 1,
        High = 2,
    }

    /// <summary>The settings screen's sections, each with its own <c>[Reset to defaults]</c> (UX §12).</summary>
    public enum SettingsSection
    {
        Display = 0,
        Graphics = 1,
        Audio = 2,
    }

    /// <summary>
    /// The player's settings (living-vehicle UX §12; S6 T6b), read: what the screens and the services that apply them read. Everything
    /// applies at once: readers poll <see cref="Revision"/>. Values are always inside their limits (<see cref="UserSettingsLimits"/>).
    /// </summary>
    public interface IUserSettings
    {
        /// <summary>The HUD's scale, 0.8 … 1.5 (1 = the panel's reference size).</summary>
        double HudScale { get; }

        OverlayChoice CockpitOverlay { get; }

        /// <summary>No fades, flashes, shakes, flicker or camera eases (UX gate: reduce motion removes every motion listed).</summary>
        bool ReduceMotion { get; }

        /// <summary>The HUD's panels drawn on near-opaque plates.</summary>
        bool HighContrast { get; }

        /// <summary>The hint line shows its hints.</summary>
        bool Hints { get; }

        QualityChoice Quality { get; }

        /// <summary>Linear gains, 0 … 1.</summary>
        double MasterVolume { get; }

        double EffectsVolume { get; }

        double AmbienceVolume { get; }

        /// <summary>Moves on every change (and on <see cref="HintResets"/>).</summary>
        int Revision { get; }

        /// <summary>How many times the player asked to see the hints again this run (not stored: the hint owner clears its flags when it moves).</summary>
        int HintResets { get; }
    }

    /// <summary>Changes the player's settings (the settings screen only); each change applies at once and is written to the settings file.</summary>
    public interface IUserSettingsWriter
    {
        /// <summary>Snapped to <see cref="UserSettingsLimits.HudScaleStep"/> inside the limits.</summary>
        void SetHudScale(double scale);

        void SetCockpitOverlay(OverlayChoice overlay);

        void SetReduceMotion(bool reduce);

        void SetHighContrast(bool highContrast);

        void SetHints(bool shown);

        /// <summary>Every hint may show again (the current flight's given flags clear).</summary>
        void ShowHintsAgain();

        void SetQuality(QualityChoice quality);

        /// <summary>Clamped to 0 … 1.</summary>
        void SetMasterVolume(double gain);

        void SetEffectsVolume(double gain);

        void SetAmbienceVolume(double gain);

        /// <summary>Puts one section back to its defaults.</summary>
        void Reset(SettingsSection section);
    }

    /// <summary>The settings' defaults and limits, the one home of each (UX §12).</summary>
    public static class UserSettingsLimits
    {
        public const double HudScaleMin = 0.8, HudScaleMax = 1.5, HudScaleStep = 0.1, HudScaleDefault = 1.0;
        public const OverlayChoice CockpitOverlayDefault = OverlayChoice.Minimal;
        public const bool ReduceMotionDefault = false, HighContrastDefault = false, HintsDefault = true;
        public const QualityChoice QualityDefault = QualityChoice.High;
        public const double VolumeDefault = 1.0;

        /// <summary>A HUD scale inside the limits, on the step.</summary>
        public static double HudScale(double scale)
        {
            if (double.IsNaN(scale))
            {
                return HudScaleDefault;
            }

            double clamped = System.Math.Min(HudScaleMax, System.Math.Max(HudScaleMin, scale));
            return System.Math.Round(System.Math.Round(clamped / HudScaleStep) * HudScaleStep, 2);
        }

        /// <summary>A gain inside 0 … 1 (NaN: the default).</summary>
        public static double Volume(double gain) => double.IsNaN(gain) ? VolumeDefault : System.Math.Min(1.0, System.Math.Max(0.0, gain));
    }
}

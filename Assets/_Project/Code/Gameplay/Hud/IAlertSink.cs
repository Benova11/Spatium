namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Raising alerts into the one alert feed from outside it (the landing alerts, the redesignation's refusal): the feed keeps,
    /// expires and ranks them with its own. Alerts are data (kind, level, subjects, SI values, code); the UI words them.
    /// </summary>
    public interface IAlertSink
    {
        /// <summary>An event alert: shown for the feed's advisory, caution or warning time by <paramref name="level"/>.</summary>
        void Raise(AlertKind kind, AlertLevel level, string subject, string subject2, double value, double value2, int code);

        /// <summary>A condition alert: present while <paramref name="active"/>, its values refreshed each call.</summary>
        void Hold(AlertKind kind, AlertLevel level, bool active, string subject, double value, double value2);
    }
}

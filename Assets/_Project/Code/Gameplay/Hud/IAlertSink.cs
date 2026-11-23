namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// Raising alerts into the one alert feed from outside it (the landing alerts, the redesignation's refusal): the feed keeps,
    /// expires and ranks them with its own. Alerts are data (kind, level, subjects, SI values, code); the UI words them.
    /// </summary>
    public interface IAlertSink
    {
        /// <summary>An event alert: shown for the feed's advisory, caution or warning time by <paramref name="level"/>.</summary>
        void Raise(AlertKind kind, AlertLevel level, string subject, string subject2, double value, double value2, int code,
            double value3 = double.NaN, double value4 = double.NaN);

        /// <summary>A sticky alert: it stays until the situation is resolved (the vehicle lost; a revert clears the session).</summary>
        void RaiseSticky(AlertKind kind, AlertLevel level, string subject, string subject2, double value, double value2, int code,
            double value3 = double.NaN, double value4 = double.NaN);

        /// <summary>A condition alert: present while <paramref name="active"/>, its values refreshed each call.</summary>
        void Hold(AlertKind kind, AlertLevel level, bool active, string subject, double value, double value2, int code = 0, double value3 = double.NaN,
            double value4 = double.NaN);

        /// <summary>
        /// Takes the active vehicle's structural failure into the caller's line (planning UX §7.6: a touchdown that breaks a part says so
        /// on its own line, not behind the badge): when a part broke at or after <paramref name="since"/> (simulation time, s), clears the
        /// structural-failure alerts and gives the broken part's label; false (nothing cleared) otherwise.
        /// </summary>
        bool TryTakeStructuralFailure(double since, out string part);
    }
}

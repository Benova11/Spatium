namespace Spatium.Gameplay.Hud
{
    /// <summary>Alert levels (UX spec §2.5), lowest first. Shown with a word and a shape, never colour alone.</summary>
    public enum AlertLevel
    {
        Advisory,
        Caution,
        Warning,
    }

    /// <summary>What an alert is about. The UI's text table is the one place each kind becomes words.</summary>
    public enum AlertKind
    {
        ImpactPredicted,
        PeriapsisInAtmosphere,
        PropellantDepleted,
        WarpLimited,
        SphereOfInfluenceEntered,
        SphereOfInfluenceLeft,
        VehicleDestroyed,
        SpeedFrameSwitched,
        AscentEngaged,
        AscentDisengaged,

        /// <summary>The ascent program reached orbit and disengaged itself. Values: apoapsis, periapsis altitude (m).</summary>
        AscentComplete,
    }

    /// <summary>
    /// One alert as data: the physical cause (kind), its subject (body or stage, e.g. <c>Earth</c>, <c>S1</c>) and the
    /// values the text quotes, in SI. <see cref="Serial"/> changes whenever a different alert becomes current.
    /// </summary>
    public readonly struct HudAlert
    {
        public HudAlert(int serial, AlertKind kind, AlertLevel level, bool sticky, string subject, string subject2, double value, double value2, int code)
        {
            Code = code;
            Serial = serial;
            Kind = kind;
            Level = level;
            Sticky = sticky;
            Subject = subject;
            Subject2 = subject2;
            Value = value;
            Value2 = value2;
        }

        public int Serial { get; }
        public AlertKind Kind { get; }
        public AlertLevel Level { get; }

        /// <summary>Stays until the situation is resolved (e.g. vehicle lost).</summary>
        public bool Sticky { get; }

        public string Subject { get; }
        public string Subject2 { get; }
        public double Value { get; }
        public double Value2 { get; }

        /// <summary>A kind-specific code (for <see cref="AlertKind.WarpLimited"/>: the <c>WarpLimitReason</c>).</summary>
        public int Code { get; }
    }

    /// <summary>The alert line's source (UX spec §2.5): the most severe, most recent alert and how many others are active.</summary>
    public interface IAlertFeed
    {
        bool HasAlert { get; }

        HudAlert Current { get; }

        /// <summary>Other active alerts (the <c>+2</c> badge).</summary>
        int OthersCount { get; }

        /// <summary>The highest level among active alerts; meaningful only when <see cref="HasAlert"/>.</summary>
        AlertLevel HighestLevel { get; }
    }
}

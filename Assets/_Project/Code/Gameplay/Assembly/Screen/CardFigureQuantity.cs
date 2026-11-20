namespace Spatium.Gameplay.Assembly
{
    /// <summary>What a catalogue card figure measures (the formatter picks its unit).</summary>
    public enum CardFigureQuantity
    {
        None = 0,
        /// <summary>kg.</summary>
        Mass = 1,
        /// <summary>N.</summary>
        Thrust = 2,
        /// <summary>s.</summary>
        Isp = 3,
        /// <summary>Crew seats (a count).</summary>
        Seats = 4,
    }
}

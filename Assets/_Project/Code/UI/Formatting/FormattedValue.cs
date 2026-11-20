namespace Spatium.UI.Formatting
{
    /// <summary>
    /// One on-screen read-out's formatted text and unit, with the state the formatter keeps per read-out: the quantised
    /// value last shown (so an unchanged value builds no string) and the unit in use (so unit switches have hysteresis).
    /// </summary>
    public sealed class FormattedValue
    {
        public const string Unknown = "—";
        const long UnknownKey = long.MinValue;

        long _key = UnknownKey;
        bool _initialised;

        /// <summary>The number as shown, e.g. <c>7 712.4</c> (or <c>—</c>).</summary>
        public string Text { get; private set; } = Unknown;

        /// <summary>The unit as shown, e.g. <c>m/s</c>; empty for unit-less read-outs.</summary>
        public string Unit { get; private set; } = string.Empty;

        /// <summary>The unit step in use (formatter-owned, for hysteresis); −1 before the first value.</summary>
        internal int UnitIndex { get; set; } = -1;

        internal bool Matches(long key) => _initialised && key == _key;

        internal bool Set(long key, string text, string unit)
        {
            // The first value always counts as a change, so the view replaces whatever its layout shipped with.
            bool changed = !_initialised || !string.Equals(text, Text, System.StringComparison.Ordinal)
                           || !string.Equals(unit, Unit, System.StringComparison.Ordinal);
            _initialised = true;
            _key = key;
            Text = text;
            Unit = unit;
            return changed;
        }

        /// <summary>Shows <c>—</c> with no unit (spec §7: unknown is a dash, never a number).</summary>
        internal bool SetUnknown()
        {
            return !Matches(UnknownKey) && Set(UnknownKey, Unknown, string.Empty);
        }
    }
}

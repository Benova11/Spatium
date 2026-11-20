namespace Spatium.Gameplay.Assembly
{
    /// <summary>
    /// One of the two numbers a catalogue card shows (UX §3): what it measures, its value (SI) and the condition it is quoted
    /// at. Chosen once, by <see cref="ICatalogueEntryFactory"/>'s table; the UI only words it.
    /// </summary>
    public readonly struct CardFigure
    {
        public CardFigure(CardFigureQuantity quantity, double value, CardFigureQualifier qualifier)
        {
            Quantity = quantity;
            Value = value;
            Qualifier = qualifier;
        }

        /// <summary>No figure (the card's second line stays empty).</summary>
        public static CardFigure None => default;

        public CardFigureQuantity Quantity { get; }

        /// <summary>kg, N, s or a count, by <see cref="Quantity"/>.</summary>
        public double Value { get; }

        public CardFigureQualifier Qualifier { get; }
    }
}

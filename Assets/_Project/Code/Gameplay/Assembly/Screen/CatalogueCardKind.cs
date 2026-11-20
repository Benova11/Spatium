namespace Spatium.Gameplay.Assembly
{
    /// <summary>Which two numbers a part card shows (UX §3), from the part's modules.</summary>
    public enum CatalogueCardKind
    {
        /// <summary>Mass only.</summary>
        Other = 0,
        /// <summary>Thrust vac kN · Isp vac s.</summary>
        Engine = 1,
        /// <summary>Wet t · dry t.</summary>
        Tank = 2,
        /// <summary>Mass t · axial limit kN.</summary>
        Decoupler = 3,
        /// <summary>Mass t · seats.</summary>
        Command = 4,
    }
}

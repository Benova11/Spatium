namespace Spatium.Core.Vehicles
{
    /// <summary>The crew's condition (M6 brief §2 consequences): impaired is a warning; lost ends the mission (producer decision).</summary>
    public enum CrewCondition
    {
        Nominal = 0,
        Impaired = 1,
        Lost = 2,
    }

    /// <summary>What incapacitated the crew.</summary>
    public enum CrewLossCause
    {
        None = 0,

        /// <summary>Cabin CO₂ reached the incapacitation level (8 kPa).</summary>
        CarbonDioxide = 1,

        /// <summary>Cabin O₂ fell to the incapacitation level (10 kPa).</summary>
        Hypoxia = 2,

        /// <summary>Three days without water.</summary>
        Dehydration = 3,
    }
}

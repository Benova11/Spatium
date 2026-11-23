namespace Spatium.Core.Vehicles
{
    /// <summary>The families of deployable appendages the controls and read-outs name (UX living-vehicle §4: Alt+U the wings, Alt+H the antenna).</summary>
    public enum AppendageKind
    {
        None = 0,
        Wings = 1,
        Antenna = 2,
    }

    /// <summary>The one category query for a deployable's family (rules §7: category checks behind one query).</summary>
    public static class AppendageFamilies
    {
        public static AppendageKind Of(IPartModuleDefinition module) =>
            module is SolarPanelModuleDefinition ? AppendageKind.Wings : module is AntennaModuleDefinition ? AppendageKind.Antenna : AppendageKind.None;
    }
}

using Spatium.Gameplay.Hud;

namespace Spatium.Gameplay.Cockpit
{
    /// <summary>
    /// When each panel lamp is lit (return UX §11.2), decided once here from the HUD's read models: MASTER ALARM with a warning,
    /// MASTER CAUTION with a caution (the highest active level, the word on the lamp), CONTACT with the landing contact light, STAGE
    /// while a spent stage waits for the next activation, DROGUE and MAIN while their set is out of its pack (deploying, open or torn; not once cut away).
    /// </summary>
    public static class CockpitLampRules
    {
        public static bool MasterAlarm(bool hasAlert, AlertLevel highest) => hasAlert && highest == AlertLevel.Warning;

        public static bool MasterCaution(bool hasAlert, AlertLevel highest) => hasAlert && highest == AlertLevel.Caution;

        public static bool Stage(bool propellantDepleted, int nextActivation) => propellantDepleted && nextActivation >= 0;

        public static bool ChuteOut(Spatium.Core.Vehicles.ParachuteCanopyState state) =>
            state != Spatium.Core.Vehicles.ParachuteCanopyState.Packed && state != Spatium.Core.Vehicles.ParachuteCanopyState.Cut;
    }
}

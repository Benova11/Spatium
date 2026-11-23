namespace Spatium.Gameplay.Cockpit
{
    /// <summary>The panel's three displays (return UX §11.2), left to right.</summary>
    public enum DisplaySlot
    {
        Left = 0,
        Centre = 1,
        Right = 2,
    }

    /// <summary>Every display page. The entry pages (corridor gauge, bank indicator, G/HEAT/SHIELD/CHUTES) are a later task's: they are listed so the rule names them, and shown once registered.</summary>
    public enum DisplayPageId
    {
        Orbit = 0,
        Attitude = 1,
        Telemetry = 2,
        EntryCorridor = 3,
        EntryBank = 4,
        EntryTelemetry = 5,
    }

    /// <summary>The mission phase as the displays see it.</summary>
    public enum CockpitPhase
    {
        Flight = 0,
        Entry = 1,
    }

    /// <summary>The pages a session has (the UI's registered pages).</summary>
    public interface IDisplayPageSet
    {
        bool Has(DisplayPageId page);
    }

    /// <summary>
    /// The one page-selection rule (return UX §11.2: "display pages switch by mission phase, no page keys"), pure: each display's page
    /// for the phase from one table, falling back to the display's flight page while the phase's page is not registered.
    /// </summary>
    public static class DisplayPageRule
    {
        // [slot, phase]: left ORBIT / corridor, centre ATTITUDE / bank, right TELEMETRY / entry telemetry.
        static readonly DisplayPageId[,] Pages =
        {
            { DisplayPageId.Orbit, DisplayPageId.EntryCorridor },
            { DisplayPageId.Attitude, DisplayPageId.EntryBank },
            { DisplayPageId.Telemetry, DisplayPageId.EntryTelemetry },
        };

        public static DisplayPageId Select(DisplaySlot slot, CockpitPhase phase, IDisplayPageSet registered)
        {
            DisplayPageId wanted = Pages[(int)slot, (int)phase];
            return registered.Has(wanted) ? wanted : Pages[(int)slot, (int)CockpitPhase.Flight];
        }

        /// <summary>The display a page is drawn on.</summary>
        public static DisplaySlot SlotOf(DisplayPageId page)
        {
            for (int slot = 0; slot < Pages.GetLength(0); slot++)
            {
                for (int phase = 0; phase < Pages.GetLength(1); phase++)
                {
                    if (Pages[slot, phase] == page)
                    {
                        return (DisplaySlot)slot;
                    }
                }
            }

            return DisplaySlot.Centre;
        }

        /// <summary>
        /// Entry: launched, in the air, falling and unpowered (a capsule coming home or a stage falling back). Everything else — the pad,
        /// powered ascent, coast and orbit, a landed vehicle — is flight.
        /// </summary>
        public static CockpitPhase PhaseOf(bool launched, bool inAir, double verticalSpeed, double thrust)
        {
            bool entry = launched && inAir && verticalSpeed < 0 && !(thrust > 0);
            return entry ? CockpitPhase.Entry : CockpitPhase.Flight;
        }
    }
}

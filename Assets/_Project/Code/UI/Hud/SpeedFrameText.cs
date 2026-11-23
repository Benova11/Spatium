using Spatium.Core.Flight;
using Spatium.Gameplay.Hud;

namespace Spatium.UI.Hud
{
    /// <summary>The speed frame's word (UX spec §2.2: <c>SRF</c> / <c>ORB</c>) — one home for the HUD, the map strip, the cockpit and the alert.</summary>
    public static class SpeedFrameText
    {
        public static string Word(SpeedFrame frame) => frame == SpeedFrame.Surface ? "SRF" : "ORB";
    }

    /// <summary>
    /// The PROG chip's words (<see cref="ProgramText.Chip"/>) kept per view: rebuilt only when the running program, its phase or the selection
    /// changes, so a frame allocates nothing.
    /// </summary>
    public sealed class ProgramChipText
    {
        long _key = long.MinValue;
        string _text = string.Empty;

        public string For(in ProgramStatus status, FlightProgramId selection)
        {
            long key = status.IsRunning ? 1_000_000L + (long)status.Program * 1000 + (long)status.Phase : (long)selection;
            if (key != _key)
            {
                _key = key;
                _text = ProgramText.Chip(in status, selection);
            }

            return _text;
        }
    }
}

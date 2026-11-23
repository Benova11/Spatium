using System.Collections.Generic;
using Spatium.Services.Storage;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The hints shown once per save (UX living-vehicle §13, return-and-entry §14) as a flight-save section: the given hints by name (a list of
    /// strings — plain data the state codec writes, stable if the kinds are reordered); a name this build does not know is ignored on load. A
    /// save without the section (older) resets the flags: every hint may show again.
    /// </summary>
    public sealed class HintSaveSection : IFlightSaveSection
    {
        readonly HintScheduler _scheduler;

        public HintSaveSection(HintScheduler scheduler)
        {
            _scheduler = scheduler;
        }

        public string Key => "hints";

        public object Capture()
        {
            var given = new List<string>();
            foreach (HintKind kind in _scheduler.Given())
            {
                given.Add(kind.ToString());
            }

            return given;
        }

        public void Restore(object value)
        {
            _scheduler.ClearGiven();
            if (!(value is IEnumerable<string> given))
            {
                return;
            }

            foreach (string name in given)
            {
                if (System.Enum.TryParse(name, out HintKind kind) && kind != HintKind.None)
                {
                    _scheduler.MarkGiven(kind);
                }
            }
        }

        public void ResetToDefault() => _scheduler.ClearGiven();
    }
}

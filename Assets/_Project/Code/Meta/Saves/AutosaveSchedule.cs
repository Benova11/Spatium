using Spatium.Core.Vehicles;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// When the periodic autosave falls due (living-vehicle UX §11.2: every 10 min of wall time in a coast; S6 T6b), pure and stateful: real
    /// time counts while the flight runs (not paused), from the flight's last save of any kind; the save is made at the first frame after
    /// that in which the active vehicle coasts on rails or rests on a surface — never during a burn, an ascent or an entry (off rails).
    /// </summary>
    public sealed class AutosaveSchedule
    {
        /// <summary>Wall time between periodic autosaves, s (UX §11.2: 10 min).</summary>
        public const double Interval = 600.0;

        double _since;

        /// <summary>Real seconds of running flight since the last save.</summary>
        public double Since => _since;

        /// <summary>
        /// One frame of <paramref name="realSeconds"/>: true when the periodic autosave is due now. <paramref name="saved"/> says the flight was
        /// saved since the last frame (any kind: the count restarts).
        /// </summary>
        public bool Tick(double realSeconds, bool paused, Situation situation, bool saved)
        {
            if (saved)
            {
                _since = 0;
            }

            if (!paused)
            {
                _since += realSeconds;
            }

            return _since >= Interval && !paused && Quiet(situation);
        }

        /// <summary>The autosave was asked for: the count restarts.</summary>
        public void Saved() => _since = 0;

        /// <summary>On rails or at rest: nothing under way that a save in the middle of would surprise.</summary>
        static bool Quiet(Situation situation) => situation == Situation.Coasting || situation == Situation.Landed || situation == Situation.Splashed;
    }
}

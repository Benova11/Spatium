using System.Collections.Generic;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The hint line's lifetime rules (UX return-and-entry §14; UX gate B2; S6 T6: simulation-aware), pure: each hint of <see cref="HintRules"/>
    /// shows once per flight when its trigger fires — and only at or below the hint warp limit (4×), so a hint is never flashed during warp —
    /// and clears when its phase ends (<see cref="HintRule.Holds"/>), when the vehicle is lost, or when its lifetime is spent. The lifetime runs
    /// on whichever is faster, real seconds or simulation seconds over the warp limit: 20 s of reading at up to 4×, and a warp or a rails jump
    /// across the hint's moment (a sim-time jump) ends it at once. <c>F1</c> dismisses the hint up or recalls the last one while its phase holds.
    /// The given flags are plain kinds (<see cref="Given"/>, <see cref="MarkGiven"/>), for a save to carry.
    /// </summary>
    public sealed class HintScheduler
    {
        readonly bool[] _given = new bool[System.Enum.GetValues(typeof(HintKind)).Length];
        double _left;

        /// <summary>The hint shown now; <see cref="HintKind.None"/> when none.</summary>
        public HintKind Current { get; private set; }

        /// <summary>The last hint shown (what <c>F1</c> recalls).</summary>
        public HintKind Last { get; private set; }

        /// <summary>The quote of <see cref="Current"/> (or of the last hint), taken from its rule when shown.</summary>
        public HintQuote Quote { get; private set; } = HintQuote.None;

        /// <summary>
        /// One frame: <paramref name="conditions"/> now, <paramref name="realSeconds"/> of real time and <paramref name="simSeconds"/> of simulation
        /// time since the last frame, <paramref name="recall"/> the <c>F1</c> press, a hint's <paramref name="lifetime"/> in real seconds and the
        /// <paramref name="warpLimit"/> above which no hint starts and simulation time outruns the lifetime. True when <see cref="Current"/> changed.
        /// </summary>
        public bool Update(in HintConditions conditions, double realSeconds, double simSeconds, bool recall, double lifetime, double warpLimit)
        {
            HintKind before = Current;
            if (conditions.VehicleLost || conditions.Muted)
            {
                Current = HintKind.None;
                return Current != before;
            }

            if (conditions.WarpRate <= warpLimit)
            {
                for (int i = 0; i < HintRules.All.Count; i++)
                {
                    HintRule rule = HintRules.All[i];
                    if (!_given[(int)rule.Kind] && rule.Trigger(conditions))
                    {
                        _given[(int)rule.Kind] = true;
                        Show(rule, in conditions, lifetime);
                        break;
                    }
                }
            }

            if (Current != HintKind.None && Current == before)
            {
                _left -= System.Math.Max(realSeconds, warpLimit > 0 ? simSeconds / warpLimit : simSeconds);
                if (_left <= 0 || !HintRules.Of(Current).Holds(conditions))
                {
                    Current = HintKind.None;
                }
            }

            if (recall)
            {
                if (Current != HintKind.None)
                {
                    Current = HintKind.None;
                }
                else if (Last != HintKind.None && HintRules.Of(Last).Holds(conditions))
                {
                    Show(HintRules.Of(Last), in conditions, lifetime);
                }
            }

            return Current != before;
        }

        /// <summary>The hints given so far this flight (for a save).</summary>
        public IEnumerable<HintKind> Given()
        {
            for (int i = 0; i < _given.Length; i++)
            {
                if (_given[i])
                {
                    yield return (HintKind)i;
                }
            }
        }

        /// <summary>Marks <paramref name="kind"/> given (a loaded save's flags).</summary>
        public void MarkGiven(HintKind kind) => _given[(int)kind] = true;

        /// <summary>No hint given yet and none up (a load puts the save's flags back after this).</summary>
        public void ClearGiven()
        {
            System.Array.Clear(_given, 0, _given.Length);
            Current = HintKind.None;
        }

        void Show(HintRule rule, in HintConditions conditions, double lifetime)
        {
            Current = rule.Kind;
            Last = rule.Kind;
            Quote = rule.Quote(conditions);
            _left = lifetime;
        }
    }
}

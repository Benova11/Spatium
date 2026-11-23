namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// The hint line's lifetime rules (UX return-and-entry §14; UX gate B2), pure: each hint of <see cref="HintRules"/> shows once per save
    /// when its trigger fires, and clears after its lifetime (real seconds), when its phase ends (<see cref="HintRule.Holds"/>) or when
    /// the vehicle is lost; <c>F1</c> dismisses the hint up or recalls the last one while its phase holds.
    /// </summary>
    public sealed class HintScheduler
    {
        readonly bool[] _given = new bool[System.Enum.GetValues(typeof(HintKind)).Length];
        float _left;

        /// <summary>The hint shown now; <see cref="HintKind.None"/> when none.</summary>
        public HintKind Current { get; private set; }

        /// <summary>The last hint shown (what <c>F1</c> recalls).</summary>
        public HintKind Last { get; private set; }

        /// <summary>
        /// One frame: <paramref name="conditions"/> now, <paramref name="seconds"/> of real time since the last frame, <paramref name="recall"/>
        /// the <c>F1</c> press, a hint's <paramref name="lifetime"/> in real seconds. Returns true when <see cref="Current"/> changed.
        /// </summary>
        public bool Update(in HintConditions conditions, float seconds, bool recall, float lifetime)
        {
            HintKind before = Current;
            if (conditions.VehicleLost)
            {
                Current = HintKind.None;
                return Current != before;
            }

            for (int i = 0; i < HintRules.All.Count; i++)
            {
                HintRule rule = HintRules.All[i];
                if (!_given[(int)rule.Kind] && rule.Trigger(conditions))
                {
                    _given[(int)rule.Kind] = true;
                    Show(rule.Kind, lifetime);
                    break;
                }
            }

            if (Current != HintKind.None && Current == before)
            {
                _left -= seconds;
                if (_left <= 0f || !HintRules.Of(Current).Holds(conditions))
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
                    Show(Last, lifetime);
                }
            }

            return Current != before;
        }

        void Show(HintKind kind, float lifetime)
        {
            Current = kind;
            Last = kind;
            _left = lifetime;
        }
    }
}

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// One key's auto-repeat (planning UX §3.2: a step per press, then 10 a second after 400 ms held): counts the steps a frame
    /// owes. Per-key state owned by the presenter that reads the key.
    /// </summary>
    public sealed class KeyRepeat
    {
        float _held;
        float _owed;

        /// <summary>The steps this frame: 1 on the press, then repeats while held past <paramref name="delay"/> at <paramref name="perSecond"/>.</summary>
        public int Update(bool pressed, bool held, float frameSeconds, float delay, float perSecond)
        {
            if (pressed)
            {
                _held = 0f;
                _owed = 0f;
                return 1;
            }

            if (!held)
            {
                _held = 0f;
                _owed = 0f;
                return 0;
            }

            _held += frameSeconds;
            if (_held < delay)
            {
                return 0;
            }

            _owed += frameSeconds * perSecond;
            int steps = (int)_owed;
            _owed -= steps;
            return steps;
        }
    }
}

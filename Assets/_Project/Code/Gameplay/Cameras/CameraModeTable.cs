using System;
using System.Collections.Generic;

namespace Spatium.Gameplay.Cameras
{
    /// <summary>
    /// The <c>V</c> cycle, one table (return UX §11.1: CHASE → … → COCKPIT → DOWN, absent items skipped), written out in the sandbox
    /// scope. The first entry is the fallback and is always offered.
    /// </summary>
    public sealed class CameraModeTable
    {
        readonly ICameraModeStrategy[] _modes;

        public CameraModeTable(params ICameraModeStrategy[] modes)
        {
            if (modes == null || modes.Length == 0)
            {
                throw new ArgumentException("The camera needs at least one view.", nameof(modes));
            }

            _modes = modes;
        }

        public IReadOnlyList<ICameraModeStrategy> Modes => _modes;

        public ICameraModeStrategy First => _modes[0];

        /// <summary>The next offered view after <paramref name="current"/>, wrapping to the first.</summary>
        public ICameraModeStrategy Next(ICameraModeStrategy current)
        {
            int at = Array.IndexOf(_modes, current);
            for (int step = 1; step <= _modes.Length; step++)
            {
                ICameraModeStrategy candidate = _modes[(at + step) % _modes.Length];
                if (candidate.Available || candidate == _modes[0])
                {
                    return candidate;
                }
            }

            return _modes[0];
        }

        /// <summary>The view for <paramref name="mode"/>, if the table has it.</summary>
        public bool TryGet(CameraMode mode, out ICameraModeStrategy strategy)
        {
            for (int i = 0; i < _modes.Length; i++)
            {
                if (_modes[i].Mode == mode)
                {
                    strategy = _modes[i];
                    return true;
                }
            }

            strategy = null;
            return false;
        }
    }
}

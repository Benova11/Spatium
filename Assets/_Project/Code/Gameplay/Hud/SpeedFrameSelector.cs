namespace Spatium.Gameplay.Hud
{
    /// <summary>The frame that drives the speed read-out and the attitude ball's markers (UX spec §2.2).</summary>
    public enum SpeedFrame
    {
        /// <summary>Velocity relative to the rotating body (SRF).</summary>
        Surface,

        /// <summary>Inertial velocity about the reference body (ORB).</summary>
        Orbital,
    }

    /// <summary>
    /// Picks the speed frame: SRF below the body's surface-frame ceiling, ORB above it, with hysteresis (switch to ORB at
    /// the ceiling, back to SRF below ceiling − hysteresis). A manual toggle holds until the next crossing. Pure.
    /// </summary>
    public sealed class SpeedFrameSelector
    {
        bool _initialised;
        SpeedFrame _automatic;

        public SpeedFrame Frame { get; private set; }

        /// <summary>True for the one frame in which the frame changed (auto crossing or toggle).</summary>
        public bool ChangedThisUpdate { get; private set; }

        /// <summary>Re-evaluates the automatic frame for an altitude above the datum (m).</summary>
        public void Update(double altitude, double ceiling, double hysteresis)
        {
            ChangedThisUpdate = false;
            SpeedFrame previous = Frame;
            if (!_initialised)
            {
                _initialised = true;
                _automatic = altitude < ceiling ? SpeedFrame.Surface : SpeedFrame.Orbital;
                Frame = _automatic;
                return;
            }

            SpeedFrame automatic = _automatic;
            if (automatic == SpeedFrame.Surface && altitude >= ceiling)
            {
                automatic = SpeedFrame.Orbital;
            }
            else if (automatic == SpeedFrame.Orbital && altitude < ceiling - hysteresis)
            {
                automatic = SpeedFrame.Surface;
            }

            if (automatic != _automatic)
            {
                // A crossing: the automatic choice takes over again, ending any manual hold.
                _automatic = automatic;
                Frame = automatic;
            }

            ChangedThisUpdate = Frame != previous;
        }

        /// <summary>The player's toggle (key F or a click on the frame tag); holds until the next crossing.</summary>
        public void Toggle()
        {
            Frame = Frame == SpeedFrame.Surface ? SpeedFrame.Orbital : SpeedFrame.Surface;
            ChangedThisUpdate = true;
        }

        /// <summary>Forgets the state (a new active vehicle starts from its own altitude).</summary>
        public void Reset()
        {
            _initialised = false;
        }
    }
}

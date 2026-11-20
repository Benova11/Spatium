namespace Spatium.Core.Flight
{
    /// <summary>Where a powered-explicit-guidance burn stands (<see cref="PoweredGuidanceMemory.Status"/>).</summary>
    public enum PoweredGuidanceStatus
    {
        /// <summary>Not started (the vehicle is still on its open-loop path, or no burn is planned).</summary>
        Idle = 0,

        /// <summary>The corrector runs every cycle; the vehicle steers on it once it has converged.</summary>
        Active = 1,

        /// <summary>Near cut-off (t_go under the freeze time): the corrector is stopped, steering follows the last solution.</summary>
        Frozen = 2,

        /// <summary>The engines were cut off: the throttle stays closed.</summary>
        CutOff = 3,
    }
}

namespace Spatium.Gameplay.Audio
{
    /// <summary>
    /// The flight soundscape's mixing rules as pure functions of physical state: how loud and how filtered each sound is for a
    /// listener. No engine calls, no state — the presenter feeds them and sets the result on voices.
    /// </summary>
    public interface IFlightMixer
    {
        /// <summary>
        /// Level of an engine loop: the airborne component (falls with camera distance, needs air) plus the structure-borne
        /// component (what the vehicle's own structure carries, which stays in vacuum).
        /// </summary>
        /// <param name="level">Thrust level of the engine class, 0..1.</param>
        /// <param name="air">Air fraction around the vehicle, 0..1.</param>
        /// <param name="listenerDistance">Camera distance to the vehicle, m.</param>
        float EngineGain(float level, float air, float listenerDistance);

        /// <summary>Low-pass cut-off of an engine loop: open in air, closing towards the structure-borne cut-off as the air goes.</summary>
        float EngineCutoff(float air);

        /// <summary>Engine loop pitch for a throttle level, 0..1.</summary>
        float EnginePitch(float level);

        /// <summary>Level of the wind/aero loop. The single place a real dynamic pressure plugs in.</summary>
        /// <param name="air">Air fraction around the vehicle, 0..1.</param>
        /// <param name="surfaceSpeed">Speed relative to the surface, m/s.</param>
        float WindGain(float air, double surfaceSpeed);

        /// <summary>Wind loop pitch for a wind level, 0..1.</summary>
        float WindPitch(float windLevel);

        /// <summary>The level the world bus should settle at: silent when paused or above physics warp, ducked in the map.</summary>
        float WorldBusTarget(bool mapOpen, double warpRate, double maxPhysicsWarpRate);
    }
}

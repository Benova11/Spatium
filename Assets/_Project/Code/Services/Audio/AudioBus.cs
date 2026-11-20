namespace Spatium.Services.Audio
{
    /// <summary>The mix groups a cue belongs to. Each bus has one gain, set by the game (ducking, warp fade); the cue never knows it.</summary>
    public enum AudioBus
    {
        /// <summary>Sound made by the world: engines, wind, separations, impacts.</summary>
        World,

        /// <summary>Sound heard inside the vehicle (life support, cabin ambience).</summary>
        Cabin,

        /// <summary>UI feedback: ticks and alerts. Never ducked by warp or the map.</summary>
        Interface,
    }
}

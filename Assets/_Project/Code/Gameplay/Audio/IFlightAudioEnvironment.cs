using Spatium.Core.Bodies;

namespace Spatium.Gameplay.Audio
{
    /// <summary>What the soundscape needs to know about the listener and the session: one dependency for the audio presenter.</summary>
    public interface IFlightAudioEnvironment
    {
        /// <summary>Distance from the camera (the listener) to the focused vehicle, m.</summary>
        float ListenerDistance { get; }

        /// <summary>True in the map view.</summary>
        bool MapOpen { get; }

        /// <summary>The warp rate in effect; 0 while paused.</summary>
        double WarpRate { get; }

        /// <summary>The highest warp rate that keeps vehicles off rails (physics warp); beyond it the world is silent.</summary>
        double MaxPhysicsWarpRate { get; }

        /// <summary>Air around a vehicle: 1 at the surface, 0 in space.</summary>
        float AirFraction(BodyId body, double radius);
    }
}

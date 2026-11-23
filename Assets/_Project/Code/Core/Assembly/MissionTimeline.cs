using Spatium.Core.Bodies;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// A mission target's timeline for the hall's endurance analysis (UX living-vehicle §8, §17.6; M6 brief §8 procedure): its duration, the time
    /// the wings stay stowed from lift-off (to TLI's cut-off), the separation before the entry interface, the entry's length, the recovery wait, the
    /// orbit with the longest shadow (a body and an altitude: its eclipse at β 0) and the farthest range from the Earth's stations. SI. A target
    /// without one (<see cref="None"/>) asks for endurance only.
    /// </summary>
    public sealed class MissionTimeline
    {
        public MissionTimeline(double duration, double stowedFromLiftOff, double separationLead, double entryDuration, double recoveryWait, BodyId shadowBody,
            double shadowAltitude, double farthestRange, double surfaceStay = 0, double surfaceSunElevation = 0)
        {
            SurfaceStay = surfaceStay;
            SurfaceSunElevation = surfaceSunElevation;
            Duration = duration;
            StowedFromLiftOff = stowedFromLiftOff;
            SeparationLead = separationLead;
            EntryDuration = entryDuration;
            RecoveryWait = recoveryWait;
            ShadowBody = shadowBody;
            ShadowAltitude = shadowAltitude;
            FarthestRange = farthestRange;
        }

        public static MissionTimeline None { get; } = new MissionTimeline(0, 0, 0, 0, 0, BodyId.None, 0, 0);

        /// <summary>The mission's length, s (0: none given).</summary>
        public double Duration { get; }

        public double StowedFromLiftOff { get; }
        public double SeparationLead { get; }
        public double EntryDuration { get; }
        public double RecoveryWait { get; }
        public BodyId ShadowBody { get; }
        public double ShadowAltitude { get; }
        public double FarthestRange { get; }

        /// <summary>The stay on an airless surface, s, and the Sun's elevation there, rad (the landed heading sets the wings' incidence).</summary>
        public double SurfaceStay { get; }

        public double SurfaceSunElevation { get; }

        public bool HasDuration => Duration > 0;
    }
}

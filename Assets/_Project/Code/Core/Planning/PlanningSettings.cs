using System;

namespace Spatium.Core.Planning
{
    /// <summary>The planning tunables (one home per number; the engine side maps them from an asset).</summary>
    public sealed class PlanningSettings
    {
        public PlanningSettings(double imminentWindow, double warpArrivalLead, double stagingGap, double entryInterfaceAltitude, double minimumNodeSeparation)
        {
            if (!(imminentWindow >= 0)) throw new ArgumentOutOfRangeException(nameof(imminentWindow));
            if (!(warpArrivalLead >= 0)) throw new ArgumentOutOfRangeException(nameof(warpArrivalLead));
            if (!(stagingGap >= 0)) throw new ArgumentOutOfRangeException(nameof(stagingGap));
            if (!(entryInterfaceAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(entryInterfaceAltitude));
            if (!(minimumNodeSeparation > 0)) throw new ArgumentOutOfRangeException(nameof(minimumNodeSeparation));
            ImminentWindow = imminentWindow;
            WarpArrivalLead = warpArrivalLead;
            StagingGap = stagingGap;
            EntryInterfaceAltitude = entryInterfaceAltitude;
            MinimumNodeSeparation = minimumNodeSeparation;
        }

        /// <summary>
        /// UX §3.5/§3.6: imminent 60 s before ignition; warp arrives 60 s before an event; a staging gap of 2 s inside a burn
        /// (Rec.: separation plus spool, brief §A step 2 — the player stages by hand, EXEC never auto-stages); the entry
        /// interface at 121.9 km (brief §C, F: Apollo's entry interface, M5's corridor); nodes at least 1 s apart.
        /// </summary>
        public static PlanningSettings Default => new PlanningSettings(60.0, 60.0, 2.0, 121_900.0, 1.0);

        /// <summary>The next node is IMMINENT within its ignition lead plus this, s.</summary>
        public double ImminentWindow { get; }

        /// <summary>"Warp to next event" arrives this long before the event (and before ignition), s (UX §3.6's 60 s setting).</summary>
        public double WarpArrivalLead { get; }

        /// <summary>The coast between one stage's burnout and the next stage's thrust inside a burn, s.</summary>
        public double StagingGap { get; }

        /// <summary>The altitude above the reference radius at which the return entry flight-path angle is read, m.</summary>
        public double EntryInterfaceAltitude { get; }

        /// <summary>A move stops this far from a neighbouring node, s.</summary>
        public double MinimumNodeSeparation { get; }
    }
}

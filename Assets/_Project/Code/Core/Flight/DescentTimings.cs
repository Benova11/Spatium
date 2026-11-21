using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's timings (immutable, s): legs deployed <see cref="LegDeployLead"/> before PDI (UX §7.5); the hold flown off rails
    /// from <see cref="ActiveLead"/> before PDI; the abort guard (brief §D: required throttle above full for
    /// <see cref="SaturationAbort"/> in BRAKING); the PDI prediction refreshed every <see cref="PdiRefresh"/>, scanning the coast
    /// in <see cref="PdiScanStep"/> steps over one period (or <see cref="OpenOrbitHorizon"/> on an open orbit); with no site set, the
    /// periapsis is found on a <see cref="TrackScanStep"/> scan.
    /// </summary>
    public sealed class DescentTimings
    {
        public DescentTimings(double legDeployLead, double activeLead, double saturationAbort, double pdiRefresh, double pdiScanStep, double openOrbitHorizon,
            double trackScanStep, double pdiCoarseScanStep)
        {
            if (!(legDeployLead >= 0) || !(activeLead >= 0) || !(saturationAbort > 0) || !(pdiRefresh > 0) || !(pdiScanStep > 0) || !(openOrbitHorizon > 0)
                || !(trackScanStep > 0) || !(pdiCoarseScanStep > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(legDeployLead));
            }

            LegDeployLead = legDeployLead;
            ActiveLead = activeLead;
            SaturationAbort = saturationAbort;
            PdiRefresh = pdiRefresh;
            PdiScanStep = pdiScanStep;
            OpenOrbitHorizon = openOrbitHorizon;
            TrackScanStep = trackScanStep;
            PdiCoarseScanStep = pdiCoarseScanStep;
        }

        /// <summary>
        /// Legs at PDI − 30 s (UX), hold flown from PDI − 120 s, abort after 3 s saturated (brief), PDI re-predicted every 10 s on a 2 s
        /// scan (a 20 s coarse pass over the orbit first), 2 h scanned on an open orbit, the periapsis found to 10 s.
        /// </summary>
        public static DescentTimings Default => new DescentTimings(30.0, 120.0, 3.0, 10.0, 2.0, 7200.0, 10.0, 20.0);

        public double LegDeployLead { get; }
        public double ActiveLead { get; }
        public double SaturationAbort { get; }
        public double PdiRefresh { get; }
        public double PdiScanStep { get; }

        /// <summary>The PDI scan's and the periapsis scan's reach on an open (hyperbolic or parabolic) orbit, which has no period, s.</summary>
        public double OpenOrbitHorizon { get; }

        /// <summary>
        /// The PDI scan's coarse pass over the orbit, s: the fine scan (<see cref="PdiScanStep"/>) then runs only over the coarse bracket
        /// (the first prediction's cost: S4 T11 measured 11.5 ms for the whole orbit at 2 s).
        /// </summary>
        public double PdiCoarseScanStep { get; }

        /// <summary>The periapsis scan's step when the program picks the site on the ground track (no site set), s.</summary>
        public double TrackScanStep { get; }
    }
}

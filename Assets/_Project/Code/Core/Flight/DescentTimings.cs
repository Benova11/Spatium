using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// DESCENT's timings (immutable, s): legs deployed <see cref="LegDeployLead"/> before PDI (UX §7.5); the hold flown off rails
    /// from <see cref="ActiveLead"/> before PDI; the abort guard (brief §D: required throttle above full for
    /// <see cref="SaturationAbort"/> in BRAKING); the PDI prediction refreshed every <see cref="PdiRefresh"/>, scanning the coast
    /// in <see cref="PdiScanStep"/> steps.
    /// </summary>
    public sealed class DescentTimings
    {
        public DescentTimings(double legDeployLead, double activeLead, double saturationAbort, double pdiRefresh, double pdiScanStep)
        {
            if (!(legDeployLead >= 0) || !(activeLead >= 0) || !(saturationAbort > 0) || !(pdiRefresh > 0) || !(pdiScanStep > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(legDeployLead));
            }

            LegDeployLead = legDeployLead;
            ActiveLead = activeLead;
            SaturationAbort = saturationAbort;
            PdiRefresh = pdiRefresh;
            PdiScanStep = pdiScanStep;
        }

        /// <summary>Legs at PDI − 30 s (UX), hold flown from PDI − 120 s, abort after 3 s saturated (brief), PDI re-predicted every 10 s on a 2 s scan.</summary>
        public static DescentTimings Default => new DescentTimings(30.0, 120.0, 3.0, 10.0, 2.0);

        public double LegDeployLead { get; }
        public double ActiveLead { get; }
        public double SaturationAbort { get; }
        public double PdiRefresh { get; }
        public double PdiScanStep { get; }
    }
}

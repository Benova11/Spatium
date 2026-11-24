using System;
using System.Collections.Generic;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// How the vehicle-system rules find their transitions and stop warp (M6 brief §1 step 4, §2 "warp drops at 24 h, 1 h"; one home,
    /// mapped from the simulation settings asset): the lead times before a consequence at which warp stops, the shadow samples per
    /// revolution, the bisection tolerance, the longest sample step, and the most segments one forecast may walk.
    /// </summary>
    public sealed class SystemsForecastSettings
    {
        readonly double[] _leads;

        public SystemsForecastSettings(IReadOnlyList<double> leads, int samplesPerRevolution, double tolerance, double maxSampleStep, int maxSegments, double readoutHorizon)
        {
            if (samplesPerRevolution < 4 || !(tolerance > 0) || !(maxSampleStep > 0) || maxSegments < 1) throw new ArgumentOutOfRangeException(nameof(samplesPerRevolution));
            _leads = new double[leads?.Count ?? 0];
            for (int i = 0; i < _leads.Length; i++)
            {
                _leads[i] = leads[i];
            }

            Array.Sort(_leads);
            SamplesPerRevolution = samplesPerRevolution;
            Tolerance = tolerance;
            MaxSampleStep = maxSampleStep;
            MaxSegments = maxSegments;
            ReadoutHorizon = readoutHorizon > 0 ? readoutHorizon : 86400.0;
        }

        public static SystemsForecastSettings Default { get; } = new SystemsForecastSettings(new[] { 3600.0, 86400.0 }, 72, 1e-4, 600.0, 4096, 2 * 86400.0);

        /// <summary>Lead times before a consequence that stop warp, s, ascending.</summary>
        public IReadOnlyList<double> Leads => _leads;

        /// <summary>The longest lead, s (how far a forecast looks past the jump).</summary>
        public double LongestLead => _leads.Length > 0 ? _leads[_leads.Length - 1] : 0;

        public int SamplesPerRevolution { get; }

        /// <summary>Bisection tolerance, s.</summary>
        public double Tolerance { get; }

        /// <summary>The longest sample step of a transition search, s.</summary>
        public double MaxSampleStep { get; }

        /// <summary>The most segments a forecast (a stop or event search) walks; an advance is never capped (it always reaches its end).</summary>
        public int MaxSegments { get; }

        /// <summary>How far a read-out's "empty in" walk looks ahead, s (beyond it: more than this).</summary>
        public double ReadoutHorizon { get; }
    }
}

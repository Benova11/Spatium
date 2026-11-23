using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// What attitude thrusters burn (M6 brief §5): steady-state I_sp for commanded torque, pulsed I_sp and the minimum pulse for a
    /// settled dead-band hold, the propellants by mass ratio drawn from the host's tanks (the thrusters' own part, else its parent), and
    /// whether the host is a sealed reserve (the capsule, <see cref="SupplyOrder.Reserve"/>). <see cref="Free"/> burns nothing (a test
    /// stand-in; no stock part uses it).
    /// </summary>
    public sealed class RcsPropulsion
    {
        readonly PropellantRatio[] _ratios;

        public RcsPropulsion(double isp, double pulsedIsp, double minimumPulse, IReadOnlyList<PropellantRatio> ratios, SupplyOrder order)
        {
            Isp = isp;
            PulsedIsp = pulsedIsp;
            MinimumPulse = System.Math.Max(0, minimumPulse);
            _ratios = new PropellantRatio[ratios?.Count ?? 0];
            double total = 0;
            for (int i = 0; i < _ratios.Length; i++)
            {
                total += ratios[i].MassFraction;
            }

            for (int i = 0; i < _ratios.Length; i++)
            {
                _ratios[i] = new PropellantRatio(ratios[i].Resource, total > 0 ? ratios[i].MassFraction / total : 0);
            }

            Order = order;
        }

        /// <summary>Burns nothing and never runs dry (free torque; legacy and test parts).</summary>
        public static RcsPropulsion Free { get; } = new RcsPropulsion(0, 0, 0, null, SupplyOrder.Primary);

        /// <summary>True for <see cref="Free"/>-like data (no propellant): the torque costs nothing.</summary>
        public bool IsFree => _ratios.Length == 0 || !(Isp > 0);

        /// <summary>Steady-state specific impulse, s.</summary>
        public double Isp { get; }

        /// <summary>Specific impulse of minimum-impulse pulses, s.</summary>
        public double PulsedIsp { get; }

        /// <summary>The minimum pulse, s.</summary>
        public double MinimumPulse { get; }

        /// <summary>The propellants, mass fractions summing to 1.</summary>
        public IReadOnlyList<PropellantRatio> Ratios => _ratios;

        public SupplyOrder Order { get; }
    }
}

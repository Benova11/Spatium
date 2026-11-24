using System.Collections.Generic;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.VehicleSystems;

namespace Spatium.Gameplay.Hud
{
    /// <summary>The SYSTEMS rows' grades this frame (UX living-vehicle §2.2–§2.4): caution / warning take colour and shape, and pin the row.</summary>
    public readonly struct SystemsLevels
    {
        public SystemsLevels(ReadoutLevel power, ReadoutLevel cabin, ReadoutLevel pools, ReadoutLevel rcs)
        {
            Power = power;
            Cabin = cabin;
            Pools = pools;
            Rcs = rcs;
        }

        public ReadoutLevel Power { get; }
        public ReadoutLevel Cabin { get; }
        public ReadoutLevel Pools { get; }
        public ReadoutLevel Rcs { get; }

        /// <summary>The worst of the rows (the cockpit's master lamp, the collapsed line's colour).</summary>
        public ReadoutLevel Worst => Max(Max(Power, Cabin), Max(Pools, Rcs));

        static ReadoutLevel Max(ReadoutLevel a, ReadoutLevel b) => a > b ? a : b;
    }

    /// <summary>
    /// The one threshold table of the SYSTEMS rows (UX living-vehicle §2.4, §5; M6 brief consequences): every number is Core's — the forecast
    /// leads (24 h caution, 1 h warning), the CO₂ warning levels, the cabin O₂ impaired level, the RCS host fractions. The UI holds none.
    /// </summary>
    public sealed class SystemsLevelRules
    {
        readonly double _shortLead, _longLead;
        readonly IReadOnlyList<double> _carbonDioxide;
        readonly double _oxygenImpaired, _rcsCaution, _rcsWarning;
        readonly LifeSupportSettings _life;
        readonly PowerSettings _power;
        readonly AttitudePropellantSettings _rcs;

        public SystemsLevelRules(SystemsForecastSettings forecast, LifeSupportSettings life, AttitudePropellantSettings rcs, PowerSettings power)
        {
            _power = power;
            IReadOnlyList<double> leads = forecast.Leads;
            _shortLead = double.PositiveInfinity;
            _longLead = 0;
            for (int i = 0; i < leads.Count; i++)
            {
                _shortLead = System.Math.Min(_shortLead, leads[i]);
                _longLead = System.Math.Max(_longLead, leads[i]);
            }

            _life = life;
            _rcs = rcs;
            _carbonDioxide = life.CarbonDioxideWarnings;
            _oxygenImpaired = life.OxygenImpaired;
            _rcsCaution = rcs.Caution;
            _rcsWarning = rcs.Warning;
        }

        /// <summary>Core's life-support consequences (CO₂ and O₂ levels, water times), for the alerts' numbers.</summary>
        public LifeSupportSettings Life => _life;

        /// <summary>Core's attitude-propellant tunables (the AUTO dead-bands, the host fractions).</summary>
        public AttitudePropellantSettings Attitude => _rcs;

        /// <summary>A read a moment after the lead's warp stop still grades at that lead (the read-out's walk lands within a second of it), s.</summary>
        const double LeadTolerance = 1.0;

        /// <summary>The short lead (warning) before a consequence, s.</summary>
        public double ShortLead => _shortLead;

        /// <summary>The long lead (caution) before a consequence, s.</summary>
        public double LongLead => _longLead;

        /// <summary>A time to a consequence (s; NaN or +∞: none) graded by the leads.</summary>
        public ReadoutLevel Lead(double timeLeft) =>
            !(timeLeft >= 0) || double.IsPositiveInfinity(timeLeft) ? ReadoutLevel.None
            : timeLeft <= _shortLead + LeadTolerance ? ReadoutLevel.Warning
            : timeLeft <= _longLead + LeadTolerance ? ReadoutLevel.Caution
            : ReadoutLevel.None;

        /// <summary>PWR: a dead bus is a warning; on ground power nothing; else the time to the bus's death by the leads.</summary>
        public ReadoutLevel Power(in PowerReadout power) => Power(in power, power.EmptyIn);

        /// <summary>The same on a given time to the bus's death (s; the read model's one estimator, <see cref="ISystemsReadModel.PowerEmptyIn"/>).</summary>
        public ReadoutLevel Power(in PowerReadout power, double emptyIn) =>
            power.Ground ? ReadoutLevel.None : !power.BusUp ? ReadoutLevel.Warning : Lead(emptyIn);

        /// <summary>CABIN: the worse of its CO₂ and its O₂.</summary>
        public ReadoutLevel Cabin(in LifeSupportReadout life)
        {
            ReadoutLevel co2 = CarbonDioxide(in life), o2 = Oxygen(in life);
            return co2 > o2 ? co2 : o2;
        }

        /// <summary>CO₂ at the second warning level a warning; at the first, or removal stopped, a caution (the cockpit's CO2 lamp).</summary>
        public ReadoutLevel CarbonDioxide(in LifeSupportReadout life)
        {
            if (life.Crew <= 0)
            {
                return ReadoutLevel.None;
            }

            double co2 = life.CarbonDioxidePressure;
            return _carbonDioxide.Count > 1 && co2 >= _carbonDioxide[1] ? ReadoutLevel.Warning
                : (_carbonDioxide.Count > 0 && co2 >= _carbonDioxide[0]) || !life.Removal ? ReadoutLevel.Caution
                : ReadoutLevel.None;
        }

        /// <summary>Cabin O₂ at the impaired level a warning (the cockpit's O2 lamp with the supply's lead).</summary>
        public ReadoutLevel Oxygen(in LifeSupportReadout life) =>
            life.Crew > 0 && life.OxygenPressure <= _oxygenImpaired ? ReadoutLevel.Warning : ReadoutLevel.None;

        /// <summary>The pools: the first of O₂, water and LiOH to run out, by the leads; one already empty is a warning.</summary>
        public ReadoutLevel Pools(in LifeSupportReadout life)
        {
            if (life.Crew <= 0 || life.Pools == null)
            {
                return ReadoutLevel.None;
            }

            for (int i = 0; i < life.Pools.Count; i++)
            {
                PoolReadout pool = life.Pools[i];
                if (pool.Resource != LifeSupportResources.Food && pool.Total <= 0)
                {
                    return ReadoutLevel.Warning;
                }
            }

            return Lead(life.FirstEmptyIn);
        }

        /// <summary>
        /// The Sun off the wings (UX §2.3 the edge-on lesson): sunlit, a wing deployed, and its |sin ψ| under Core's edge-on level — whatever the load.
        /// </summary>
        public bool OffSun(in PowerReadout power)
        {
            if (power.InShadow || power.Wings == null)
            {
                return false;
            }

            for (int i = 0; i < power.Wings.Count; i++)
            {
                WingReadout wing = power.Wings[i];
                if (wing.Extension >= 1.0 && System.Math.Abs(wing.SinPsi) < _power.EdgeOnSine)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The dead-band's class (UX §4 chip): −1 tighter than the AUTO pointing band (TIGHT, a cost), +1 wider than the coasting one (WIDE), 0 between.</summary>
        public int DeadBandClass(in AttitudePropellantReadout rcs) =>
            rcs.Automatic ? 0 : rcs.DeadBand < _rcs.PointingDeadBand - 1e-9 ? -1 : rcs.DeadBand > _rcs.CoastingDeadBand + 1e-9 ? 1 : 0;

        /// <summary>An RCS host by its fraction left: empty or at the warning fraction a warning, at the caution fraction a caution.</summary>
        public ReadoutLevel Rcs(in RcsHostReadout host)
        {
            if (!(host.Capacity > 0))
            {
                return ReadoutLevel.None;
            }

            double fraction = host.Amount / host.Capacity;
            return fraction <= _rcsWarning ? ReadoutLevel.Warning : fraction <= _rcsCaution ? ReadoutLevel.Caution : ReadoutLevel.None;
        }
    }
}

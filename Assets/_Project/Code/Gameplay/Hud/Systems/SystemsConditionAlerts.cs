using System.Collections.Generic;
using Spatium.Core.Assembly;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.VehicleSystems;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Hud
{
    /// <summary>What the systems alerts read besides the systems model, as one dependency: the flight's timeline (entry duration, recovery wait —
    /// Core's target data), the HUD's tunables, the universe's clock, the threshold table, the landing (its touchdown's moment).</summary>
    public sealed class SystemsAlertContext
    {
        public SystemsAlertContext(MissionTimeline timeline, HudSettings settings, Spatium.Core.Simulation.IUniverseReader universe, SystemsLevelRules levels,
            ILandingHudModel landing)
        {
            Landing = landing;
            Levels = levels;
            Timeline = timeline;
            Settings = settings;
            Universe = universe;
        }

        public MissionTimeline Timeline { get; }
        public HudSettings Settings { get; }
        public Spatium.Core.Simulation.IUniverseReader Universe { get; }

        /// <summary>The one threshold table (Core's leads and levels).</summary>
        public SystemsLevelRules Levels { get; }

        /// <summary>The landing read model: a touchdown's moment (the landed power caution waits for its advisory).</summary>
        public ILandingHudModel Landing { get; }
    }

    /// <summary>
    /// The living vehicle's condition alerts (UX living-vehicle §5.2–§5.4, rules §5.1): held while true, graded by Core's leads and levels
    /// (<see cref="SystemsLevelRules"/>), their numbers refreshed each frame from the systems read model. Actionability (a power caution posts only
    /// when the player can deploy the wings, or they are out; stowed by plan only when the bus drops before the phase ends), relevance (from the entry's
    /// lead on, a consequence after splashdown plus the recovery wait is neither graded nor posted) and the dead-band advisories. Nothing on the pad, nothing once lost.
    /// </summary>
    public sealed class SystemsConditionAlerts : IFramePresenter
    {
        static readonly ResourceId[] Supplies = { LifeSupportResources.Oxygen, LifeSupportResources.Water, LifeSupportResources.LithiumHydroxide };

        readonly ISystemsReadModel _model;
        readonly IAlertSink _alerts;
        readonly IFlightHudModel _hud;
        readonly IEntryHudModel _entry;
        readonly SystemsLevelRules _levels;
        readonly SystemsAlertContext _context;
        int _revision = -1, _touchdownSerial;
        float _sinceTouchdown = float.PositiveInfinity;
        double _deadBand = double.NaN, _deadBandRate;
        bool _deadBandAuto = true, _foodPosted;

        public SystemsConditionAlerts(ISystemsReadModel model, IAlertSink alerts, IFlightHudModel hud, IEntryHudModel entry, SystemsLevelRules levels,
            SystemsAlertContext context)
        {
            _model = model;
            _alerts = alerts;
            _hud = hud;
            _entry = entry;
            _levels = levels;
            _context = context;
        }

        /// <summary>
        /// The battery alert's code while the wings are stowed by plan and the caution still stands (the bus drops before the phase ends plus the
        /// grace, gate S6 B2): this plus the <see cref="StowedPhase"/>; its second value is the time to the phase's end (deploy after it).
        /// </summary>
        public const int StowedCodeBase = 100;

        /// <summary>
        /// The battery alert's code landed with the wings stowed and no lift-off within the look-ahead (UX gate S6 re-run C1): deploy them,
        /// stow before lift-off. Between <see cref="PowerShortfall"/>'s codes and <see cref="StowedCodeBase"/>.
        /// </summary>
        public const int LandedStowedCode = 90;

        public void Present(float frameSeconds)
        {
            SystemsRegime regime = _model.Regime;
            bool on = _model.HasVehicle && (regime == SystemsRegime.Flight || regime == SystemsRegime.Landed || regime == SystemsRegime.Entry);
            double age = System.Math.Max(0, _context.Universe.Time - _model.ReadTime);
            double now = _context.Universe.Time;
            // §5.1 rule 2: around the entry, a consequence after splashdown + the recovery wait is not posted (the read model's horizon, Core's rule).
            double relevantUntil = _model.ConsequenceHorizon;
            ILandingHudModel landing = _context.Landing;
            if (landing.TouchdownSerial != _touchdownSerial)
            {
                _touchdownSerial = landing.TouchdownSerial;
                _sinceTouchdown = 0f;
            }
            else
            {
                _sinceTouchdown += frameSeconds;
            }

            Power(on && _model.HasPower, age, now);
            Life(on && _model.HasLife, age, now, relevantUntil, regime);
            Rcs(on && _model.HasRcs, regime);
            DeadBand(on && _model.HasRcs);
        }

        void Power(bool on, double age, double now)
        {
            PowerReadout power = _model.Power;
            bool live = on && !power.Ground;
            _alerts.Hold(AlertKind.BusDead, AlertLevel.Warning, live && !power.BusUp, string.Empty, power.Floor, double.NaN);
            // The one estimator (gate S6 B3): the walk in flight, the capsule-alone forecast around the entry — the row's and the summary's figure.
            double emptyIn = _model.PowerEmptyIn - age;
            ReadoutLevel level = live && power.BusUp ? _levels.Lead(emptyIn) : ReadoutLevel.None;
            AppendageFamily wings = _model.HasAppendages ? _model.Appendages.Wings : default;
            PowerShortfall cause = power.Shortfall;
            StowedExpectation stowed = _model.Stowed;
            bool expected = stowed.Expected && cause == PowerShortfall.WingsStowed;
            // §5.1 rule 1: the player can act — no thrust and under the wings' load limit — or the wings are out (or there are none to deploy). Stowed
            // by plan, a caution that still stands (the bus drops before the phase ends + the grace) posts and says when to deploy (B2).
            bool actionable = expected || wings.Count == 0 || wings.Deployed > 0 || (!(_hud.Thrust > 0) && _model.Appendages.SensedAcceleration < wings.LoadLimit);
            // The read model's grade carries the entry horizon and the stowed-by-plan rule: no caution there, no post.
            bool graded = _model.Levels.Power != ReadoutLevel.None;
            // Landed (C1): the caution follows the touchdown's advisory — it waits out the advisory's time on the line (one home: the HUD's
            // advisory seconds), so the landing's own line is read first.
            bool settled = !stowed.Landed || _sinceTouchdown >= _context.Settings.AdvisorySeconds;
            // Wings stowed but already commanded out (deploying): the player has acted — no `deploy them` caution over the motion.
            bool deploying = cause == PowerShortfall.WingsStowed && wings.Target == DeployTarget.Deployed;
            bool post = level == ReadoutLevel.Warning || (level == ReadoutLevel.Caution && graded && actionable && settled && !deploying);
            bool landedStowed = stowed.Landed && cause == PowerShortfall.WingsStowed;
            double detail = expected ? stowed.PhaseEnd - now
                : cause == PowerShortfall.WingsEdgeOn ? EdgeAngle(power)
                : cause == PowerShortfall.LoadAboveGeneration ? power.Load
                : cause == PowerShortfall.BatteryAlone ? _entry.TimeToInterface
                : double.NaN;
            int code = expected ? StowedCodeBase + (int)stowed.Phase : landedStowed ? LandedStowedCode : (int)cause;
            _alerts.Hold(AlertKind.BatteryLow, level == ReadoutLevel.Warning ? AlertLevel.Warning : AlertLevel.Caution, post, string.Empty, emptyIn, detail,
                code, power.Generation);
        }

        void Life(bool on, double age, double now, double relevantUntil, SystemsRegime regime)
        {
            LifeSupportReadout life = _model.Life;
            bool crewed = on && life.Crew > 0 && life.Condition != CrewCondition.Lost;
            LifeSupportSettings consequences = _levels.Life;

            // §5.3: the first of O₂, water and LiOH to run out, by the leads (an exhausted one is the event's, then the cabin's).
            double emptyIn = life.FirstEmptyIn - age;
            ReadoutLevel level = crewed ? _levels.Lead(emptyIn) : ReadoutLevel.None;
            int supply = IndexOf(life.FirstEmpty);
            bool post = level == ReadoutLevel.Warning || (level == ReadoutLevel.Caution && EntryConsequenceHorizon.Relevant(now + emptyIn, relevantUntil));
            double follows = supply == 0 ? life.OxygenFall : supply == 2 ? life.CarbonDioxideRise : consequences.WaterImpaired;
            _alerts.Hold(AlertKind.ConsumableLow, level == ReadoutLevel.Warning ? AlertLevel.Warning : AlertLevel.Caution, post && supply >= 0, string.Empty,
                emptyIn, follows, supply);

            // CO₂ at a warning level: the highest reached, and the time to incapacitation at today's rise.
            IReadOnlyList<double> warnings = consequences.CarbonDioxideWarnings;
            int reached = -1;
            for (int i = 0; i < warnings.Count; i++)
            {
                reached = life.CarbonDioxidePressure >= warnings[i] ? i : reached;
            }

            double co2Left = life.CarbonDioxideRate > 0 ? (consequences.CarbonDioxideLost - life.CarbonDioxidePressure) / life.CarbonDioxideRate : double.PositiveInfinity;
            _alerts.Hold(AlertKind.CabinCarbonDioxide, reached >= 1 ? AlertLevel.Warning : AlertLevel.Caution, crewed && reached >= 0, string.Empty,
                reached >= 0 ? warnings[reached] : double.NaN, co2Left - age, reached, consequences.CarbonDioxideLost);

            double o2Left = life.OxygenRate < 0 ? (life.OxygenPressure - consequences.OxygenLost) / -life.OxygenRate : double.PositiveInfinity;
            _alerts.Hold(AlertKind.CabinOxygenLow, AlertLevel.Warning, crewed && life.OxygenPressure <= consequences.OxygenImpaired, string.Empty,
                consequences.OxygenImpaired, o2Left - age);

            // §5.3: food — advisory, once, outside the entry.
            if (crewed && !_foodPosted && regime != SystemsRegime.Entry && Food(life, out double foodIn) && _levels.Lead(foodIn - age) != ReadoutLevel.None)
            {
                _foodPosted = true;
                _alerts.Raise(AlertKind.FoodLow, AlertLevel.Advisory, string.Empty, string.Empty, foodIn - age, double.NaN, 0);
            }
        }

        void Rcs(bool on, SystemsRegime regime)
        {
            int active = _model.ActiveHost;
            AttitudePropellantReadout rcs = _model.Rcs;
            bool shown = on && active >= 0;
            RcsHostReadout host = shown ? rcs.Hosts[active] : default;
            ReadoutLevel level = shown ? _levels.Rcs(in host) : ReadoutLevel.None;
            int code = !(host.Amount > 0) ? 2 : level == ReadoutLevel.Warning ? 1 : 0;
            double toEmpty = rcs.HoldRate > 0 ? host.Amount / rcs.HoldRate : double.PositiveInfinity;
            // UX §5.4: inside the entry the capsule's caution names the bank control (code 3).
            if (regime == SystemsRegime.Entry && code == 0)
            {
                code = 3;
            }

            double threshold = level == ReadoutLevel.Warning ? _levels.Attitude.Warning : _levels.Attitude.Caution;
            _alerts.Hold(AlertKind.RcsLow, level == ReadoutLevel.Warning ? AlertLevel.Warning : AlertLevel.Caution, level != ReadoutLevel.None,
                shown ? _model.HostLabel(active) : string.Empty, threshold, host.Amount, code, toEmpty, rcs.HoldRate);
        }

        /// <summary>UX §5.4: the advisory when the dead-band changes (its rate against the last one's) and the caution when it empties the host before EI.</summary>
        void DeadBand(bool on)
        {
            if (!on)
            {
                _deadBand = double.NaN;
                _alerts.Hold(AlertKind.DeadBandEmpties, AlertLevel.Caution, false, string.Empty, double.NaN, double.NaN);
                return;
            }

            AttitudePropellantReadout rcs = _model.Rcs;
            int active = _model.ActiveHost;
            string host = active >= 0 ? _model.HostLabel(active) : string.Empty;
            if (_model.Revision != _revision)
            {
                _revision = _model.Revision;
                bool changed = !double.IsNaN(_deadBand) && (rcs.Automatic != _deadBandAuto || (!rcs.Automatic && System.Math.Abs(rcs.DeadBand - _deadBand) > 1e-9));
                if (changed)
                {
                    _alerts.Raise(AlertKind.DeadBandChanged, AlertLevel.Advisory, host, string.Empty, rcs.DeadBand, rcs.HoldRate, 0, _deadBand, _deadBandRate);
                }

                if (double.IsNaN(_deadBand) || changed || rcs.HoldRate > 0)
                {
                    _deadBandRate = changed && !(rcs.HoldRate > 0) ? _deadBandRate : rcs.HoldRate;
                }

                _deadBand = rcs.DeadBand;
                _deadBandAuto = rcs.Automatic;
            }

            double toEmpty = active >= 0 && rcs.HoldRate > 0 ? rcs.Hosts[active].Amount / rcs.HoldRate : double.PositiveInfinity;
            double toInterface = _entry.TimeToInterface;
            bool empties = !rcs.Automatic && toInterface > 0 && toEmpty < toInterface;
            _alerts.Hold(AlertKind.DeadBandEmpties, AlertLevel.Caution, empties, host, toEmpty, toInterface, 0, rcs.DeadBand);
        }

        /// <summary>The Sun's angle off the wings (rad): 90° less the best incidence, from the best sin ψ.</summary>
        static double EdgeAngle(in PowerReadout power)
        {
            double best = 0;
            for (int i = 0; power.Wings != null && i < power.Wings.Count; i++)
            {
                best = System.Math.Max(best, System.Math.Abs(power.Wings[i].SinPsi));
            }

            return System.Math.Asin(best > 1 ? 1 : best);
        }

        static int IndexOf(ResourceId resource)
        {
            for (int i = 0; i < Supplies.Length; i++)
            {
                if (Supplies[i] == resource)
                {
                    return i;
                }
            }

            return -1;
        }

        static bool Food(in LifeSupportReadout life, out double emptyIn)
        {
            emptyIn = double.PositiveInfinity;
            for (int i = 0; life.Pools != null && i < life.Pools.Count; i++)
            {
                if (life.Pools[i].Resource == LifeSupportResources.Food)
                {
                    emptyIn = life.Pools[i].EmptyIn;
                    return true;
                }
            }

            return false;
        }
    }
}

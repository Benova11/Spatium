using System.Collections.Generic;
using System.Text;
using Spatium.Core.Comms;
using Spatium.Core.Flight;
using Spatium.Core.LifeSupport;
using Spatium.Core.Power;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The SYSTEMS block's words (UX living-vehicle §2.2, §2.3 exact formats; §9 the cockpit page shares them): the collapsed fields and each row,
    /// numbers through the one formatter. Called on a new read of the systems model (a few times a second), never per frame.
    /// </summary>
    public sealed class SystemsText
    {
        readonly IUnitFormatter _format;
        readonly SystemsLevelRules _rules;
        readonly StringBuilder _text = new StringBuilder(64);
        readonly FormattedValue _a = new FormattedValue(), _b = new FormattedValue(), _c = new FormattedValue(), _d = new FormattedValue();

        public SystemsText(IUnitFormatter format, SystemsLevelRules rules)
        {
            _format = format;
            _rules = rules;
        }

        /// <summary><c>PWR 96%</c>, <c>PWR GND</c>, <c>PWR DEAD</c>.</summary>
        public string PowerField(ISystemsReadModel m)
        {
            if (!m.HasPower) return string.Empty;
            PowerReadout p = m.Power;
            if (p.Ground) return "PWR GND";
            if (!p.BusUp) return "PWR DEAD";
            _format.Percent(p.StateOfCharge, _a);
            return "PWR " + _a.Text + "%";
        }

        /// <summary>The first of O2, H2O and LiOH to run out: <c>LiOH 4d 23h</c>.</summary>
        public string LifeField(ISystemsReadModel m, double age)
        {
            if (!m.HasLife || m.Life.Crew <= 0 || double.IsInfinity(m.Life.FirstEmptyIn)) return string.Empty;
            _format.TimeToShort(m.Life.FirstEmptyIn - age, _a);
            return PoolName(m.Life.FirstEmpty) + " " + _a.Text;
        }

        /// <summary><c>RCS 312 kg</c>: the host supplying torque.</summary>
        public string RcsField(ISystemsReadModel m)
        {
            if (m.ActiveHost < 0) return string.Empty;
            _format.Consumable(m.Rcs.Hosts[m.ActiveHost].Amount, _a);
            return "RCS " + AlertText.WithUnit(_a);
        }

        /// <summary>
        /// <c>LINK HIGH</c> / <c>LINK LOW</c> / <c>LINK PAD</c> / <c>LINK LOS 32m</c> (a body between the vehicle and the stations) /
        /// <c>LINK NONE</c> (no station in view — S6 UX gate SF3: named, so the collapsed line does not read as a fault).
        /// </summary>
        public string LinkField(ISystemsReadModel m, double age)
        {
            if (!m.HasComms) return string.Empty;
            LinkState link = m.Comms.Link;
            switch (link.Tier)
            {
                case LinkTier.High: return "LINK HIGH";
                case LinkTier.Low: return "LINK LOW";
                case LinkTier.Umbilical: return "LINK PAD";
            }

            if (m.OcculterName.Length == 0 || double.IsNaN(m.Comms.AosIn)) return "LINK NONE";
            _format.TimeToShort(m.Comms.AosIn - age, _a);
            return "LINK LOS " + _a.Text;
        }

        /// <summary>
        /// <c>96%  +1.24 kW  full in 42m</c> · <c>−1.30 kW  min 84% this orbit</c> · <c>−1.60 kW  empty in 3h 40m</c> · <c>ground power</c> ·
        /// <c>DEAD  restarts at 20% in sunlight</c>; at the orbit-minimum warp <c>min 84% / orbit</c> (no strobing).
        /// </summary>
        public string PowerRow(ISystemsReadModel m, double age, bool orbitMinimum)
        {
            PowerReadout p = m.Power;
            if (p.Ground) return "ground power";
            if (!p.BusUp)
            {
                _format.Percent(p.Restart, _a);
                return "DEAD  restarts at " + _a.Text + "% in sunlight";
            }

            _format.Percent(p.StateOfCharge, _a);
            _format.PowerSigned(p.Net, _b);
            _text.Clear().Append(_a.Text).Append("%  ").Append(_b.Text).Append(' ').Append(_b.Unit).Append("  ");
            if (orbitMinimum)
            {
                _format.Percent(p.MinimumThisOrbit, _c);
                return _text.Append("min ").Append(_c.Text).Append("% / orbit").ToString();
            }

            if (!double.IsNaN(m.PowerEmptyIn))
            {
                // The read model's one estimator (gate S6 B3): the alert and the mission summary agree with it.
                _format.TimeToShort(m.PowerEmptyIn - age, _c);
                return _text.Append("empty in ").Append(_c.Text).ToString();
            }

            if (p.Net > 0 && !double.IsNaN(p.FullIn))
            {
                _format.TimeToShort(p.FullIn - age, _c);
                return _text.Append("full in ").Append(_c.Text).ToString();
            }

            _format.Percent(p.MinimumThisOrbit, _c);
            return p.Net < 0 ? _text.Append("min ").Append(_c.Text).Append("% this orbit").ToString() : _text.ToString().TrimEnd();
        }

        /// <summary>The phase the wings are stowed for (gate S6 B2): <c>for ascent</c>, <c>for descent</c>, <c>for the burn</c>.</summary>
        public static string StowedFor(StowedPhase phase)
        {
            switch (phase)
            {
                case StowedPhase.Ascent: return "for ascent";
                case StowedPhase.Descent: return "for descent";
                case StowedPhase.Burn: return "for the burn";
                default: return string.Empty;
            }
        }

        /// <summary>The neutral source row while the plan needs the wings stowed (gate S6 B2): <c>wings STOWED for ascent - peaks 0.81 g, limit 0.5 g</c>.</summary>
        string StowedByPlan(in StowedExpectation stowed)
        {
            _format.Gravities(stowed.PeakAcceleration, _a);
            _format.Gravities(stowed.LoadLimit, _b);
            return _text.Clear().Append("wings STOWED ").Append(StowedFor(stowed.Phase)).Append(" - peaks ").Append(_a.Text).Append(' ').Append(_a.Unit)
                .Append(", limit ").Append(_b.Text).Append(' ').Append(_b.Unit).ToString();
        }

        /// <summary>
        /// <c>SUN  wings 2/2 tracking 4.16 kW  shadow in 12m</c> · <c>SHADOW (Moon)  sunrise in 34m</c> · <c>wings STOWED</c> · <c>wings DEPLOYING 18s</c> ·
        /// <c>Sun 8 deg off the wings  0.29 kW</c> · landed <c>Sun 12 deg  wings 0.79 of 4.16 kW</c>.
        /// </summary>
        public string SourceRow(ISystemsReadModel m, double age)
        {
            PowerReadout p = m.Power;
            AppendageFamily wings = m.HasAppendages ? m.Appendages.Wings : default;
            if (wings.Count == 0)
            {
                return p.InShadow ? "SHADOW (" + m.ShadowBodyName + ")  no solar wings" : "no solar wings";
            }

            if (wings.Moving)
            {
                _format.TimeToShort(wings.MotionLeft, _a);
                return (wings.Target == DeployTarget.Deployed ? "wings DEPLOYING " : "wings STOWING ") + _a.Text;
            }

            if (wings.Deployed == 0) return m.Stowed.Expected ? StowedByPlan(m.Stowed) : "wings STOWED";
            if (p.InShadow)
            {
                _format.TimeToShort(p.SunriseIn - age, _a);
                return "SHADOW (" + m.ShadowBodyName + ")" + (double.IsNaN(p.SunriseIn) ? string.Empty : "  sunrise in " + _a.Text);
            }

            if (!double.IsNaN(m.SunElevation))
            {
                _format.Degrees(m.SunElevation, _a);
                _format.Power(p.Generation, _b);
                _format.Power(m.WingsSquare, _c);
                return "Sun " + _a.Text + " deg  wings " + _b.Text + " of " + AlertText.WithUnit(_c);
            }

            if (_rules.OffSun(in p))
            {
                _format.Degrees(System.Math.Asin(System.Math.Min(1, BestSine(p))), _a);
                _format.Power(p.Generation, _b);
                return "Sun " + _a.Text + " deg off the wings  " + AlertText.WithUnit(_b);
            }

            _format.Power(p.Generation, _a);
            _format.TimeToShort(p.ShadowIn - age, _b);
            return "SUN  wings " + wings.Deployed + "/" + wings.Count + " tracking " + AlertText.WithUnit(_a)
                   + (double.IsNaN(p.ShadowIn) ? string.Empty : "  shadow in " + _b.Text);
        }

        /// <summary><c>CO2 0.4 kPa  O2 21.0 kPa  2 crew</c>.</summary>
        public string CabinRow(ISystemsReadModel m)
        {
            LifeSupportReadout l = m.Life;
            _format.PartialPressure(l.CarbonDioxidePressure, _a);
            _format.PartialPressure(l.OxygenPressure, _b);
            return "CO2 " + AlertText.WithUnit(_a) + "  O2 " + AlertText.WithUnit(_b) + "  " + l.Crew + " crew";
        }

        /// <summary>Two pools on a line, kg and time to empty: <c>O2 15.4 kg 9d 04h      H2O 40.6 kg 6d 18h</c>.</summary>
        public string PoolsRow(ISystemsReadModel m, double age, int first)
        {
            IReadOnlyList<PoolReadout> pools = m.Life.Pools;
            _text.Clear();
            for (int k = first; k < first + 2 && pools != null && k < pools.Count; k++)
            {
                int start = _text.Length;
                _format.Consumable(pools[k].Total, _a);
                _format.TimeToShort(pools[k].EmptyIn - age, _b);
                _text.Append(PoolName(pools[k].Resource)).Append(' ').Append(_a.Text).Append(" kg ")
                    .Append(double.IsPositiveInfinity(pools[k].EmptyIn) ? "—" : _b.Text);
                if (k == first)
                {
                    _text.Append(' ', System.Math.Max(2, 23 - (_text.Length - start)));
                }
            }

            return _text.ToString();
        }

        /// <summary><c>S11 RETURN 312 kg  10.6 kg/d  DB 2.0</c>.</summary>
        public string RcsRow(ISystemsReadModel m)
        {
            if (m.ActiveHost < 0) return m.SealedHost >= 0 ? "no host supplying torque" : "no attitude propellant";
            RcsHostReadout host = m.Rcs.Hosts[m.ActiveHost];
            _format.Consumable(host.Amount, _a);
            _format.PropellantRate(m.Rcs.HoldRate, _b);
            _format.DeadBand(m.Rcs.DeadBand, _c);
            return m.HostLabel(m.ActiveHost) + " " + AlertText.WithUnit(_a) + "  " + AlertText.WithUnit(_b) + "  DB " + _c.Text;
        }

        /// <summary>The sealed reserve: <c>capsule 60 kg SEALED until separation</c>; empty without one.</summary>
        public string SealedRow(ISystemsReadModel m)
        {
            if (m.SealedHost < 0) return string.Empty;
            _format.Consumable(m.Rcs.Hosts[m.SealedHost].Amount, _a);
            return "capsule " + AlertText.WithUnit(_a) + " SEALED until separation";
        }

        /// <summary>
        /// <c>LOW omni  Canberra  LOS in 46m</c> · <c>HIGH HGA  Madrid</c> · <c>LOS  behind the Moon  AOS in 32m</c> ·
        /// <c>LINK none (DSN out of view)  AOS in 1h 12m</c> (S6 UX gate SF3: no station above the horizon is the network's coverage, not a
        /// fault — interim until launch-range tracking) · <c>LOS  no power</c> · <c>PAD umbilical</c>.
        /// </summary>
        public string CommsRow(ISystemsReadModel m, double age)
        {
            CommsReadout c = m.Comms;
            LinkState link = c.Link;
            switch (link.Tier)
            {
                case LinkTier.Umbilical:
                    return "PAD umbilical";
                case LinkTier.None:
                    _format.TimeToShort(c.AosIn - age, _a);
                    string aos = double.IsNaN(c.AosIn) ? string.Empty : "  AOS in " + _a.Text;
                    if (!link.Unpowered && m.OcculterName.Length == 0)
                    {
                        return "LINK none (DSN out of view)" + aos;
                    }

                    return "LOS  " + (link.Unpowered ? "no power" : "behind the " + m.OcculterName) + aos;
            }

            _format.TimeToShort(c.LosIn - age, _a);
            return (link.Tier == LinkTier.High ? "HIGH HGA" : "LOW omni") + "  " + (link.Station ?? string.Empty)
                   + (double.IsNaN(c.LosIn) ? string.Empty : "  LOS in " + _a.Text);
        }

        /// <summary><c>light time 1.28 s  HGA STOWED  TRACKED</c>.</summary>
        public string CommsDetailRow(ISystemsReadModel m)
        {
            CommsReadout c = m.Comms;
            _text.Clear();
            if (!double.IsNaN(c.Link.LightTime))
            {
                _format.LightTime(c.Link.LightTime, _a);
                _text.Append("light time ").Append(AlertText.WithUnit(_a)).Append("  ");
            }

            switch (c.HighGain)
            {
                case HighGainState.Stowed: _text.Append("HGA STOWED  "); break;
                case HighGainState.Tracking: _text.Append("HGA TRACKING  "); break;
                case HighGainState.OutsideField: _text.Append("Earth outside HGA field - omni  "); break;
                case HighGainState.Moving:
                    AppendageFamily dish = m.HasAppendages ? m.Appendages.Antenna : default;
                    _format.TimeToShort(dish.MotionLeft, _d);
                    _text.Append(dish.Target == DeployTarget.Deployed ? "HGA DEPLOYING " : "HGA STOWING ").Append(_d.Text).Append("  ");
                    break;
            }

            return _text.Append(c.Source == StateSource.Tracked ? "TRACKED" : "ONBOARD").ToString();
        }

        /// <summary>The hold row's chip: <c>DB AUTO 2.0</c>, <c>DB 0.5</c>, <c>DB 0.1 TIGHT</c>, <c>DB 5.0 WIDE</c>.</summary>
        public string DeadBandChip(in AttitudePropellantReadout rcs, int kind)
        {
            _format.DeadBand(rcs.DeadBand, _a);
            return rcs.Automatic ? "DB AUTO " + _a.Text : kind < 0 ? "DB " + _a.Text + " TIGHT" : kind > 0 ? "DB " + _a.Text + " WIDE" : "DB " + _a.Text;
        }

        /// <summary>O2, H2O, LiOH, food (ASCII; no subscript glyphs in the token fonts).</summary>
        public static string PoolName(ResourceId resource) =>
            resource == LifeSupportResources.Oxygen ? "O2" : resource == LifeSupportResources.Water ? "H2O"
            : resource == LifeSupportResources.LithiumHydroxide ? "LiOH" : resource == LifeSupportResources.Food ? "food" : resource.Value;

        static double BestSine(in PowerReadout p)
        {
            double best = 0;
            for (int i = 0; p.Wings != null && i < p.Wings.Count; i++)
            {
                best = System.Math.Max(best, System.Math.Abs(p.Wings[i].SinPsi));
            }

            return best;
        }
    }
}

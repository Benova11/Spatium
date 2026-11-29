using System;
using Spatium.Company.Random;

namespace Spatium.Company.Flight.StandIn
{
    /// <summary>Multipliers on thrust, Isp and dry mass per stage: one flight's variation. <see cref="Nominal"/> is all ones.</summary>
    public sealed class PaperDispersion
    {
        public static readonly PaperDispersion Nominal = new PaperDispersion(1, 1, 1, 1, 1, 1);

        public PaperDispersion(double thrust1, double isp1, double mass1, double thrust2, double isp2, double mass2)
        {
            Thrust1 = thrust1;
            Isp1 = isp1;
            Mass1 = mass1;
            Thrust2 = thrust2;
            Isp2 = isp2;
            Mass2 = mass2;
        }

        public double Thrust1 { get; }
        public double Isp1 { get; }
        public double Mass1 { get; }
        public double Thrust2 { get; }
        public double Isp2 { get; }
        public double Mass2 { get; }
    }

    /// <summary>The paper model's numbers for one case, in paper units (t, m/s).</summary>
    public sealed class PaperPerformance
    {
        public PaperPerformance(double liftoffMassT, double liftoffThrustToWeight, double upperThrustToWeight, double marginMs, double reserveFraction)
        {
            LiftoffMassT = liftoffMassT;
            LiftoffThrustToWeight = liftoffThrustToWeight;
            UpperThrustToWeight = upperThrustToWeight;
            MarginMs = marginMs;
            ReserveFraction = reserveFraction;
        }

        public double LiftoffMassT { get; }
        public double LiftoffThrustToWeight { get; }
        public double UpperThrustToWeight { get; }
        public double MarginMs { get; }
        public double ReserveFraction { get; }
    }

    /// <summary>The paper game's rocket equation with its loss formula (<c>perf</c>, <c>maxPayload</c>, <c>safePayload</c>, <c>drawDisp</c>).</summary>
    public interface IPaperRocketModel
    {
        PaperPerformance Perform(FlightSheet sheet, double payloadT, string destinationId, PaperDispersion dispersion);
        double MaxPayloadT(FlightSheet sheet, string destinationId);
        double PayloadWithMarginT(FlightSheet sheet, string destinationId, double marginMs);
        PaperDispersion DrawDispersion(IRandomSequence random);
    }

    /// <summary>
    /// Two stages, the rocket equation per stage, and the paper's loss model: below the reference lift-off thrust-to-weight each
    /// 0.1 costs 60 m/s, above it each 0.1 gains 15 m/s up to 0.4; an upper stage below 0.6 loses 50 m/s per 0.1. Ported line for
    /// line (operation order kept, so the numbers match the paper's to the last bit or nearly).
    /// </summary>
    public sealed class PaperRocketModel : IPaperRocketModel
    {
        const double G0 = 9.80665;

        readonly PaperRocketTunables _t;

        public PaperRocketModel(PaperRocketTunables tunables)
        {
            _t = tunables ?? throw new ArgumentNullException(nameof(tunables));
        }

        public PaperPerformance Perform(FlightSheet sheet, double payloadT, string destinationId, PaperDispersion d)
        {
            var s1 = sheet.Stages[0];
            var s2 = sheet.Stages[1];
            var e1 = _t.Engine(s1.EngineId);
            var e2 = _t.Engine(s2.EngineId);
            var st1 = _t.Stages[0];
            var st2 = _t.Stages[1];
            var p1 = s1.TankSteps * st1.PropellantPerStepT;
            var p2 = s2.TankSteps * st2.PropellantPerStepT;
            var dry1 = (p1 * st1.DryFraction + st1.FixedDryT + e1.MassT * s1.EngineCount) * d.Mass1;
            var dry2 = (p2 * st2.DryFraction + st2.FixedDryT + e2.MassT * s2.EngineCount) * d.Mass2;
            var fairing = _t.FairingMassT[sheet.FairingId];
            var m2 = dry2 + p2 + payloadT;
            var m0 = dry1 + p1 + m2 + fairing;
            var tw = e1.ThrustSeaLevelKn * s1.EngineCount * d.Thrust1 / (m0 * G0);
            var tw2 = e2.ThrustVacuumKn * s2.EngineCount * d.Thrust2 / (m2 * G0);
            var isp1 = e1.IspSeaLevelS * d.Isp1;
            var isp2 = e2.IspVacuumS * d.Isp2;
            var dv1 = isp1 > 0 ? isp1 * G0 * Math.Log(m0 / (m0 - p1)) : 0;
            var dv2 = isp2 * G0 * Math.Log(m2 / (m2 - p2));
            var loss1 = tw < _t.LiftoffReference
                ? (_t.LiftoffReference - tw) * _t.LossPerThrustToWeightMs
                : -Math.Min(_t.GainCap, tw - _t.LiftoffReference) * _t.GainPerThrustToWeightMs;
            var loss2 = tw2 < _t.UpperReference ? (_t.UpperReference - tw2) * _t.UpperLossPerThrustToWeightMs : 0;
            var req = _t.DestinationRequirementMs[destinationId] + loss1 + loss2;
            var dv = dv1 + dv2;
            var margin = dv - req;
            var need2 = req - dv1;
            var mEnd = m2 / Math.Exp(need2 / (isp2 * G0));
            var reserve = (mEnd - dry2 - payloadT) / p2;
            return new PaperPerformance(m0, tw, tw2, margin, reserve);
        }

        public double MaxPayloadT(FlightSheet sheet, string destinationId)
        {
            var empty = Perform(sheet, 0, destinationId, PaperDispersion.Nominal);
            if (empty.MarginMs < 0)
                return 0;
            double lo = 0, hi = _t.PayloadSearchCeilingT;
            for (var i = 0; i < _t.MaxPayloadIterations; i++)
            {
                var m = (lo + hi) / 2;
                if (Perform(sheet, m, destinationId, PaperDispersion.Nominal).MarginMs > 0)
                    lo = m;
                else
                    hi = m;
            }
            var booster = sheet.Stages[0];
            var twLimit = _t.Engine(booster.EngineId).ThrustSeaLevelKn * booster.EngineCount / (_t.LiftoffFloor * G0) - empty.LiftoffMassT;
            return Math.Max(0, Math.Min(lo, twLimit));
        }

        public double PayloadWithMarginT(FlightSheet sheet, string destinationId, double marginMs)
        {
            var cap = MaxPayloadT(sheet, destinationId);
            if (cap <= 0)
                return 0;
            if (Perform(sheet, cap, destinationId, PaperDispersion.Nominal).MarginMs >= marginMs)
                return cap;
            double lo = 0, hi = cap;
            for (var i = 0; i < _t.MarginPayloadIterations; i++)
            {
                var m = (lo + hi) / 2;
                if (Perform(sheet, m, destinationId, PaperDispersion.Nominal).MarginMs >= marginMs)
                    lo = m;
                else
                    hi = m;
            }
            return lo;
        }

        public PaperDispersion DrawDispersion(IRandomSequence r)
        {
            // Draw order as the paper's object literal: thrust, Isp, mass of stage 1, then of stage 2.
            var t1 = 1 + Tri(r) * _t.ThrustDispersion;
            var i1 = 1 + Tri(r) * _t.IspDispersion;
            var m1 = 1 + Tri(r) * _t.MassDispersion;
            var t2 = 1 + Tri(r) * _t.ThrustDispersion;
            var i2 = 1 + Tri(r) * _t.IspDispersion;
            var m2 = 1 + Tri(r) * _t.MassDispersion;
            return new PaperDispersion(t1, i1, m1, t2, i2, m2);
        }

        /// <summary>−1…1, peaked at 0.</summary>
        static double Tri(IRandomSequence r)
        {
            var a = r.Next();
            var b = r.Next();
            return a + b - 1;
        }
    }
}

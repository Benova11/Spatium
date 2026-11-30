using System;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>
    /// The stops the player should see coming (UX spec §2.6), raised as a month opens: a first flight ready for its go, a rocket
    /// with nothing to fly, the rival's bid on a job you could fly, a deadline on a job on no flight or on one planned after it, cash about to go negative.
    /// </summary>
    public interface ILookahead
    {
        void Scan(CompanyState state);
    }

    public sealed class Lookahead : ILookahead
    {
        /// <summary>Days before the rival's bid, and before a deadline, that the warning of it is dated (UX spec §2.6 stops 5 and 6): their one home.</summary>
        public const int BidWarningDays = 7, DeadlineWarningDays = 14;

        readonly ScenarioDefinition _scenario;
        readonly IFlightPlanner _planner;
        readonly IManifestQuery _manifest;
        readonly IFitRules _fit;
        readonly ICompanyEvents _events;
        readonly ICompanyFinance _finance;
        readonly ICompanyCalendar _calendar;

        public Lookahead(ScenarioDefinition scenario, IFlightPlanner planner, IManifestQuery manifest, IFitRules fit, ICompanyEvents events, ICompanyFinance finance,
            ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _planner = planner ?? throw new ArgumentNullException(nameof(planner));
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _fit = fit ?? throw new ArgumentNullException(nameof(fit));
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _finance = finance ?? throw new ArgumentNullException(nameof(finance));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public void Scan(CompanyState s)
        {
            var m = s.Month;
            var end = _calendar.MonthEndDay(m);
            foreach (var e in s.Manifest)
            {
                var plan = _planner.Plan(s, _manifest.OrderOf(e));
                if (plan.First && plan.CanFly)
                    _events.Raise(s, CompanyEventType.FirstFlightAwaitingGo,
                        "A first flight is ready on the pad: " + s.Design(e.DesignId).Name + " to " + _scenario.Destination(e.DestinationId).Name.ToLowerInvariant() +
                        ". It waits for your go.", e.Id);
            }
            // Once, as it rolls out (the month just ended built it) — not every month it then stands idle.
            if (s.Factory.RocketsReady > 0 && s.Manifest.Count == 0 && m > 0 && s.Factory.LastBuiltMonth == m - 1)
                _events.Raise(s, CompanyEventType.RocketReadyWithNothingManifested, "A rocket came out of the factory and nothing is on the Manifest for it.", string.Empty);
            foreach (var d in s.Designs)
                if (d.ReadyMonth == m && d.BuiltMonth >= 0 && d.BuiltMonth < m)
                    _events.Raise(s, CompanyEventType.DesignReady, d.Name + " Block " + d.Block + " is ready. Its first flight to each orbit waits for your go.", d.Id);
            foreach (var j in s.Jobs)
            {
                var def = _scenario.Job(j.JobId);
                // A job the player declined is the rival's to bid on in peace: no stop for it.
                if (j.Status == JobStatus.Open && !j.Declined && !def.IsPrize && j.RivalBidMonth == m && CouldFly(s, def))
                    _events.RaiseOn(s, Math.Max(_calendar.MonthStartDay(m), end - BidWarningDays), CompanyEventType.RivalBidSoon,
                        _scenario.Names.RivalShortName + " bids on " + def.Name + " at the end of " + _calendar.MonthName(m) + ".", def.Id);
                if (j.Status != JobStatus.Signed)
                    continue;
                if (_manifest.FliesLate(s, j, out var flightMonth))
                {
                    // A slot after the deadline (gate-4 C-B1). The months are whole, so nothing is gained by waiting for the deadline's
                    // last fortnight: it is said as a month opens, twice at most — the month after it was signed (signing says it itself)
                    // and the month it is due, the last in which the Manifest can still be moved.
                    if (m == j.SignedMonth + 1 || m == j.DeadlineMonth)
                        _events.Raise(s, CompanyEventType.DeadlineSoon,
                            def.Name + " is due by the end of " + _calendar.MonthName(j.DeadlineMonth) + ", but its flight is planned " +
                            (flightMonth > _calendar.LastMonth ? "next year" : "in " + _calendar.MonthName(flightMonth)) +
                            ". Move it up the Manifest or build faster, or it is missed.", def.Id);
                }
                else if (j.DeadlineMonth == m && !s.Manifest.Exists(x => x.JobIds.Contains(def.Id)))
                    _events.RaiseOn(s, Math.Max(_calendar.MonthStartDay(m), end - DeadlineWarningDays), CompanyEventType.DeadlineSoon,
                        def.Name + " is due by the end of " + _calendar.MonthName(m) + " and is not on a flight.", def.Id);
            }
            if (s.CashM - _finance.FixedCostsM(s) < 0)
            {
                // Once, when the squeeze starts — not every month it lasts.
                if (s.CashWarningMonth != m - 1)
                    _events.Raise(s, CompanyEventType.CashLow, "Cash goes below zero within 30 days at this rate.", string.Empty);
                s.CashWarningMonth = m;
            }
        }

        bool CouldFly(CompanyState s, JobDefinition def)
        {
            foreach (var d in s.Designs)
            {
                var f = _fit.Fit(s, d, def.DestinationId, def.PayloadKg, def.FairingId).State;
                if (f == FitState.Fits || f == FitState.Marginal)
                    return true;
            }
            return false;
        }
    }
}

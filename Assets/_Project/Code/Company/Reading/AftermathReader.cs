using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Company.State;

namespace Spatium.Company.Reading
{
    /// <summary>
    /// What a lost flight leaves the company with, as it stands now (UX spec §5.4: the result card says the real consequence): the
    /// engine line grounded and until when, or the design standing down, or nothing; and what each customer on board decided.
    /// </summary>
    public sealed class FlightAftermathView
    {
        /// <summary>The engine whose failure grounded its line; empty when no engine is grounded by this flight.</summary>
        public string GroundedEngineId { get; internal set; }

        /// <summary>Its name; empty when no engine is grounded.</summary>
        public string GroundedEngineName { get; internal set; }

        /// <summary>The design that flew, by name.</summary>
        public string DesignName { get; internal set; }

        /// <summary>The last day of the grounding; -1 when nothing is grounded.</summary>
        public int GroundedThroughDay { get; internal set; }

        /// <summary>The designs that cannot fly while it lasts, by name.</summary>
        public IReadOnlyList<string> GroundedDesigns { get; internal set; }

        /// <summary>The last day the design stands down (a failure with no engine to blame); -1 when it does not.</summary>
        public int StandsDownThroughDay { get; internal set; }

        /// <summary>Customers that fly again with the company (the job is still signed, at the reflight price).</summary>
        public IReadOnlyList<string> JobsFlyingAgain { get; internal set; }

        /// <summary>Customers that left.</summary>
        public IReadOnlyList<string> JobsGone { get; internal set; }
    }

    public interface IFlightAftermathReader
    {
        /// <summary>The aftermath of the company's flight <paramref name="flightNumber"/>; nothing grounded and no jobs for a flight that succeeded or is not in the books.</summary>
        FlightAftermathView After(int flightNumber);
    }

    public sealed class FlightAftermathReader : IFlightAftermathReader
    {
        readonly ScenarioDefinition _scenario;
        readonly ICompanyStateSource _source;
        readonly ICompanyCalendar _calendar;

        public FlightAftermathReader(ScenarioDefinition scenario, ICompanyStateSource source, ICompanyCalendar calendar)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public FlightAftermathView After(int flightNumber)
        {
            var s = _source.Current;
            var again = new List<string>();
            var gone = new List<string>();
            var designs = new List<string>();
            var view = new FlightAftermathView
            {
                GroundedEngineId = string.Empty, GroundedEngineName = string.Empty, DesignName = string.Empty, GroundedThroughDay = -1, StandsDownThroughDay = -1, GroundedDesigns = designs, JobsFlyingAgain = again, JobsGone = gone,
            };
            var f = s.FlightOrNull(flightNumber);
            if (f == null || f.Succeeded)
                return view;
            view.DesignName = f.DesignName;
            if (f.FailureEngineId.Length > 0 && s.EngineLine(f.FailureEngineId).GroundedThroughMonth >= s.Month)
            {
                view.GroundedEngineId = f.FailureEngineId;
                view.GroundedEngineName = _scenario.Engine(f.FailureEngineId).Name;
                view.GroundedThroughDay = _calendar.MonthEndDay(Math.Min(_calendar.LastMonth, s.EngineLine(f.FailureEngineId).GroundedThroughMonth));
                foreach (var d in s.Designs)
                    if (d.Sheet.Uses(f.FailureEngineId))
                        designs.Add(d.Name);
            }
            else if (s.HasDesign(f.DesignId) && s.Design(f.DesignId).StandDownMonth == s.Month)
            {
                view.StandsDownThroughDay = _calendar.MonthEndDay(s.Month);
            }
            foreach (var id in f.JobIds)
            {
                var j = s.Job(id);
                if (j.Status == JobStatus.Signed)
                    again.Add(_scenario.Job(id).Name);
                else if (j.Status == JobStatus.Lost)
                    gone.Add(_scenario.Job(id).Name);
            }
            return view;
        }
    }
}

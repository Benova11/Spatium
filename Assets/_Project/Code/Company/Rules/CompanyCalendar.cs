using System;
using Spatium.Company.Definitions;
using Spatium.Company.State;

namespace Spatium.Company.Rules
{
    /// <summary>
    /// The calendar. <b>Internally the year is twelve months with half-month pad slots</b>, as the paper game plays it: its whole
    /// balance (factory progress, deadlines, bids, grounding, interest) is monthly, and moving to days would change that balance.
    /// Screens see <b>days</b> (UX spec decision (h)): every month and slot maps to a day of the calendar year, so the 60-day strip,
    /// "2 Jul" dates and "in 12 d" durations come from here.
    /// </summary>
    public interface ICompanyCalendar
    {
        int Year { get; }
        int DaysInYear { get; }

        /// <summary>Months in the year (months are numbered from 0; a state whose month has reached this is past the year's end).</summary>
        int MonthsInYear { get; }

        /// <summary>The year's last month (December): nothing is dated, due or flown after it.</summary>
        int LastMonth { get; }

        /// <summary>Day of the year (0 = 1 January) the month starts.</summary>
        int MonthStartDay(int month);

        /// <summary>Day of the year of the month's last day (deadlines, bids and month ends fall on it).</summary>
        int MonthEndDay(int month);

        /// <summary>
        /// The day a month's end is reported on: the first day of the next month (the year's last day for December). What a month's
        /// close finds (a qualification done, a deadline missed) and what the next month opens with are one stop, not two a day apart.
        /// </summary>
        int MonthTurnDay(int month);

        /// <summary>Today: the month's first day plus the pad slots already used this month.</summary>
        int Today(CompanyState state);

        /// <summary>The day a flight using the next free slot lifts off.</summary>
        int NextSlotDay(CompanyState state);

        /// <summary>Month (0–11) and day of month (1–31) of a day of the year.</summary>
        void ToDate(int dayOfYear, out int month, out int dayOfMonth);

        string MonthName(int month);
        string ShortMonthName(int month);
    }

    public sealed class CompanyCalendar : ICompanyCalendar
    {
        /// <summary>The one home of the year's length (rules §9): every rule and reader asks the calendar.</summary>
        const int Months = 12;

        static readonly string[] Names = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

        readonly int[] _start = new int[Months + 1];
        readonly PadTunables _pad;

        public CompanyCalendar(ScenarioDefinition scenario)
        {
            if (scenario == null)
                throw new ArgumentNullException(nameof(scenario));
            Year = scenario.Names.CalendarYear;
            _pad = scenario.Tunables.Pad;
            var leap = DateTime.IsLeapYear(Year);
            int[] lengths = { 31, leap ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
            for (var m = 0; m < Months; m++)
                _start[m + 1] = _start[m] + lengths[m];
        }

        public int Year { get; }
        public int DaysInYear => _start[Months];
        public int MonthsInYear => Months;
        public int LastMonth => Months - 1;

        public int MonthStartDay(int month) => _start[Clamp(month)];
        public int MonthEndDay(int month) => _start[Clamp(month) + 1] - 1;
        public int MonthTurnDay(int month) => Math.Min(DaysInYear - 1, _start[Clamp(month) + 1]);

        public int Today(CompanyState state)
        {
            if (state.Month >= Months)
                return DaysInYear - 1;
            return Math.Min(MonthEndDay(state.Month), MonthStartDay(state.Month) + state.Pad.SlotsUsed * _pad.DaysPerSlot);
        }

        public int NextSlotDay(CompanyState state) => Today(state);

        public void ToDate(int dayOfYear, out int month, out int dayOfMonth)
        {
            var d = Math.Max(0, Math.Min(DaysInYear - 1, dayOfYear));
            month = LastMonth;
            for (var m = 0; m < Months; m++)
                if (d < _start[m + 1])
                {
                    month = m;
                    break;
                }
            dayOfMonth = d - _start[month] + 1;
        }

        public string MonthName(int month) => Names[Clamp(month)];
        public string ShortMonthName(int month) => Names[Clamp(month)].Substring(0, 3);

        static int Clamp(int month) => Math.Max(0, Math.Min(Months - 1, month));
    }
}

using Spatium.Company.Reading;
using Spatium.Company.State;
using Spatium.UI.Formatting;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The Record's words (year-one UX §6, §9; S8 T4), the one table: the header's tally, a flight's row, a mark on the timeline, the
    /// summary's facts, the price per kilogram, the family's blocks and the rival's year. Numbers are the read models', formatted by
    /// <see cref="ICompanyFormatter"/>.
    /// </summary>
    public static class RecordText
    {
        public const string Title = "THE RECORD", Timeline = "THE YEAR", Flights = "FLIGHTS", Prices = "PRICE PER KILOGRAM TO LOW ORBIT", Family = "THE ROCKET'S FAMILY";
        public const string Back = "Back to the Board  B", NewYear = "Start a new year one", Continue = "Continue into year two", Menu = "Menu  Esc";
        public const string NoFlights = "No flight yet this year.";
        public const string YearTwo = "Year two is not in this prototype — noted.";

        /// <summary>Where the session's playtest log is written; that it is off when there is none.</summary>
        public static string Log(string location) => string.IsNullOrEmpty(location) ? "Playtest log: off" : "Playtest log: " + location;
        public const string Cash = "Cash", JobsWon = "Jobs delivered", JobsLost = "Jobs to the rival", FlightsFlown = "Flights", Firsts = "Firsts", Price = "Price per kg",
            Satellites = "Own satellites in orbit", RivalFlights = "The rival's flights";

        public static string Rival(string rivalShortName) => rivalShortName.ToUpperInvariant() + "'S YEAR";

        public static string Company(ICompanyFormatter f, CompanyView company) => company.Name + " · " + f.Count(company.Year);

        /// <summary><c>9 flights · 1 lost · 2 firsts</c>.</summary>
        public static string Tally(ICompanyFormatter f, int flights, int lost, int firsts) =>
            f.Count(flights) + (flights == 1 ? " flight · " : " flights · ") + f.Count(lost) + " lost · " + f.Count(firsts) + (firsts == 1 ? " first" : " firsts");

        /// <summary>The one table from how the year stands to the summary panel's title.</summary>
        public static string SummaryTitle(ICompanyFormatter f, CompanyView company)
        {
            switch (company.Outcome)
            {
                case CompanyOutcome.YearEnded: return "THE YEAR " + f.Count(company.Year) + " IS OVER";
                case CompanyOutcome.Bankrupt: return "THE COMPANY RAN OUT OF MONEY";
                default: return "THE YEAR SO FAR · " + f.Date(company.Today).ToUpperInvariant();
            }
        }

        public static string FromTo(string from, string to) => from + " → " + to;

        public static string FlightsFact(ICompanyFormatter f, int flights, int lost) => f.Count(flights) + " · " + f.Count(lost) + " lost";

        public static string NamesFact(ICompanyFormatter f, System.Collections.Generic.IReadOnlyList<string> names) =>
            f.Count(names.Count) + (names.Count > 0 ? " · " + string.Join(", ", names) : string.Empty);

        public static string RivalFlightsFact(ICompanyFormatter f, int flights, int lost) => f.Count(flights) + " · " + f.Count(lost) + " lost";

        public static string SatellitesFact(ICompanyFormatter f, YearSummary summary) =>
            f.Count(summary.OwnSatellitesInOrbit) + " · " + BoardText.NetAMonth(f, summary.OwnSatelliteIncomeMPerMonth);

        // ---- Flights and the timeline --------------------------------------------------------------------------------------------

        /// <summary><c>3 · 2 Jul · Wren B1 · polar orbit · 1.15 t · delivered · paid $18.0 M · cost $42.7 M</c>, or how it was lost.</summary>
        public static string Flight(ICompanyFormatter f, FlightRecord flight, string destinationName) =>
            f.Count(flight.Number) + " · " + f.Date(flight.DayOfYear) + " · " + flight.DesignName + " B" + f.Count(flight.Block) + " · " + destinationName.ToLowerInvariant() +
            " · " + f.Tonnes(flight.PayloadKg) + (flight.First ? " · first flight" : string.Empty) +
            (flight.Succeeded ? " · delivered · paid " + f.Money(flight.PaidM) : " · lost · " + flight.FailureCause) + " · cost " + f.Money(flight.CostM);

        /// <summary>The one table from a timeline mark to its words.</summary>
        public static string Mark(ICompanyFormatter f, RecordMarkView mark, string destinationName, string rivalShortName)
        {
            string subject = mark.Subject.Length > 0 ? " · " + mark.Subject : string.Empty;
            switch (mark.Kind)
            {
                case RecordMarkKind.First:
                    return (mark.Owner == Party.Rival ? rivalShortName + ": first " : "First ") + destinationName.ToLowerInvariant() + subject;
                case RecordMarkKind.FlightLost:
                    return mark.Owner == Party.Rival ? rivalShortName + " lost " + mark.Subject : f.Count(mark.FlightNumber) + " lost" + subject;
                default:
                    return mark.Owner == Party.Rival ? mark.Subject : f.Count(mark.FlightNumber) + subject;
            }
        }

        /// <summary>A flight of the rival's, in its year's list.</summary>
        public static string RivalFlight(ICompanyFormatter f, RecordMarkView mark, string destinationName) =>
            f.Date(mark.Day) + " · " + mark.Subject + " · " + destinationName.ToLowerInvariant() + (mark.Kind == RecordMarkKind.FlightLost ? " · lost" : " · flown");

        // ---- Prices and the family -----------------------------------------------------------------------------------------------

        public static string YourPrice(ICompanyFormatter f, YearSummary summary) =>
            "You · " + f.PerKg(summary.StartCostPerKgLowOrbit) + " at the start" +
            (summary.BestCostPerKgLowOrbit.HasValue ? " → " + f.PerKg(summary.BestCostPerKgLowOrbit.Value) + " now" : string.Empty);

        public static string YourPriceStep(ICompanyFormatter f, PricePoint point) => f.Date(point.Day) + " · " + f.PerKg(point.CostPerKg);

        public static string RivalPrice(ICompanyFormatter f, string rivalShortName, PricePoint first, PricePoint last) =>
            rivalShortName + " · " + f.PerKg(first.CostPerKg) + (last.Day > first.Day ? " → " + f.PerKg(last.CostPerKg) + " from " + f.Date(last.Day) : " all year");

        public static string Block(ICompanyFormatter f, string designName, int block, int flights, int failures, string built) =>
            designName + " Block " + f.Count(block) + " · " + built + " · in its lifetime " + f.Count(flights) + (flights == 1 ? " flight · " : " flights · ") + f.Count(failures) +
            " lost";

        public const string BuiltBeforeTheYear = "built before the year";

        public static string BuiltIn(string monthName) => "ordered in " + monthName;
    }
}

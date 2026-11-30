using System;
using System.Globalization;
using Spatium.Company.Rules;

namespace Spatium.UI.Formatting
{
    /// <summary>
    /// The company screens' numbers as words (year-one UX §9: every number has a unit) — money, mass, speed, lengths, shares and calendar
    /// days, their one home beside <see cref="IUnitFormatter"/> (the flight formatter has no money and no calendar). The Board and the
    /// design desk both read from it; no screen formats a company number itself.
    /// </summary>
    public interface ICompanyFormatter
    {
        /// <summary><c>$21.8 M</c>; <c>−$0.9 M</c>.</summary>
        string Money(double millions);

        /// <summary><c>+$18.0 M</c>; <c>−$0.9 M</c>.</summary>
        string SignedMoney(double millions);

        /// <summary>A price per kilogram from thousands of dollars per kilogram (the model's unit): <c>$4 200/kg</c>.</summary>
        string PerKg(double thousandsPerKg);

        /// <summary><c>1.15 t</c>; <c>11.5 t</c> from ten tonnes.</summary>
        string Tonnes(double kilograms);

        /// <summary><c>+1.8 t</c>; <c>−0.4 t</c>.</summary>
        string SignedTonnes(double kilograms);

        /// <summary>A speed's size, whole metres per second: <c>260 m/s</c> (the words beside it say to spare or short).</summary>
        string Speed(double metresPerSecond);

        /// <summary>A length: <c>38 m</c>; <c>19.5 m</c>.</summary>
        string Metres(double metres);

        /// <summary>A share: <c>2.1 %</c>.</summary>
        string Percent(double fraction);

        /// <summary>A ratio with no unit (thrust-to-weight): <c>1.27</c>.</summary>
        string Ratio(double value);

        /// <summary><c>12 d</c>.</summary>
        string Days(int days);

        /// <summary><c>1 month</c>; <c>3 months</c>.</summary>
        string Months(int months);

        /// <summary><c>1 week</c>; <c>8 weeks</c>.</summary>
        string Weeks(int weeks);

        /// <summary>A whole number: <c>12</c>.</summary>
        string Count(int value);

        /// <summary>A mission clock: <c>T+ 00:07:41</c>, <c>T− 00:00:10</c> (seconds from lift-off; negative before it).</summary>
        string MissionClock(double seconds);

        /// <summary>A height above sea level: <c>184 km</c>; metres below 10 km (<c>312 m</c>).</summary>
        string Altitude(double metres);

        /// <summary>A flight speed, grouped: <c>7 412 m/s</c>; and the bare number of one (<c>7 560</c>).</summary>
        string FlightSpeed(double metresPerSecond);

        string SpeedNumber(double metresPerSecond);

        /// <summary>An orbit: <c>548 × 553 km, 53.0°</c> (low point × high point over the surface, tilt to the equator).</summary>
        string Orbit(double periapsisAltitude, double apoapsisAltitude, double inclination);

        /// <summary>A playback rate: <c>×8</c>.</summary>
        string Rate(double rate);

        /// <summary>A latitude from degrees north: <c>28.5° N</c>; <c>12.0° S</c>.</summary>
        string Latitude(double degreesNorth);

        /// <summary><c>2 Jul</c>.</summary>
        string Date(int dayOfYear);

        /// <summary><c>2 Jul 2031</c>.</summary>
        string DateWithYear(int dayOfYear);

        /// <summary><c>2031-07-02</c> (the top bar, in mono).</summary>
        string IsoDate(int dayOfYear);
    }

    public sealed class CompanyFormatter : ICompanyFormatter
    {
        /// <summary>The spec's minus (U+2212) and its thin group gap (a plain space: the mono face has no thin one).</summary>
        const string Minus = "−", Group = " ";

        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        readonly ICompanyCalendar _calendar;

        public CompanyFormatter(ICompanyCalendar calendar)
        {
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
        }

        public string Money(double millions) => (millions < 0 ? Minus + "$" : "$") + Math.Abs(millions).ToString("0.0", Invariant) + " M";

        public string SignedMoney(double millions) => (millions < 0 ? Minus + "$" : "+$") + Math.Abs(millions).ToString("0.0", Invariant) + " M";

        public string PerKg(double thousandsPerKg) => "$" + Grouped(Math.Round(thousandsPerKg * 1000.0)) + "/kg";

        public string Tonnes(double kilograms) => (kilograms / 1000.0).ToString(Math.Abs(kilograms) >= 9995 ? "0.0" : "0.00", Invariant) + " t";

        public string SignedTonnes(double kilograms) => (kilograms < 0 ? Minus : "+") + Tonnes(Math.Abs(kilograms));

        public string Speed(double metresPerSecond) => Math.Round(Math.Abs(metresPerSecond)).ToString("0", Invariant) + " m/s";

        public string Metres(double metres) => metres.ToString("0.#", Invariant) + " m";

        public string Percent(double fraction) => (fraction * 100.0).ToString("0.0", Invariant) + " %";

        public string Ratio(double value) => value.ToString("0.00", Invariant);

        public string Days(int days) => days.ToString(Invariant) + " d";

        public string Months(int months) => months.ToString(Invariant) + (months == 1 ? " month" : " months");

        public string Weeks(int weeks) => weeks.ToString(Invariant) + (weeks == 1 ? " week" : " weeks");

        public string Count(int value) => value.ToString(Invariant);

        public string MissionClock(double seconds)
        {
            // Whole seconds, rounded away from the lift-off so the count reads 10 … 1 and the clock starts at 00:00:00.
            long whole = seconds < 0 ? (long)Math.Ceiling(-seconds) : (long)Math.Floor(seconds);
            return (seconds < 0 ? "T" + Minus + " " : "T+ ") + (whole / 3600).ToString("00", Invariant) + ":" + (whole / 60 % 60).ToString("00", Invariant) + ":" +
                   (whole % 60).ToString("00", Invariant);
        }

        public string Altitude(double metres) => Math.Abs(metres) >= 10000 ? Grouped(Math.Round(metres / 1000.0)) + " km" : Grouped(Math.Round(Math.Max(0, metres))) + " m";

        public string FlightSpeed(double metresPerSecond) => SpeedNumber(metresPerSecond) + " m/s";

        public string SpeedNumber(double metresPerSecond) => Grouped(Math.Round(Math.Abs(metresPerSecond)));

        public string Orbit(double periapsisAltitude, double apoapsisAltitude, double inclination) =>
            Grouped(Math.Round(periapsisAltitude / 1000.0)) + " × " + Grouped(Math.Round(apoapsisAltitude / 1000.0)) + " km, " +
            (inclination * 180.0 / Math.PI).ToString("0.0", Invariant) + "°";

        public string Rate(double rate) => "×" + rate.ToString(rate < 10 && Math.Abs(rate - Math.Round(rate)) > 0.05 ? "0.#" : "0", Invariant);

        public string Latitude(double degreesNorth) => Math.Abs(degreesNorth).ToString("0.0", Invariant) + "° " + (degreesNorth < 0 ? "S" : "N");

        public string Date(int dayOfYear)
        {
            _calendar.ToDate(dayOfYear, out int month, out int day);
            return day.ToString(Invariant) + " " + _calendar.ShortMonthName(month);
        }

        public string DateWithYear(int dayOfYear) => Date(dayOfYear) + " " + _calendar.Year.ToString(Invariant);

        public string IsoDate(int dayOfYear)
        {
            _calendar.ToDate(dayOfYear, out int month, out int day);
            return _calendar.Year.ToString("0000", Invariant) + "-" + (month + 1).ToString("00", Invariant) + "-" + day.ToString("00", Invariant);
        }

        /// <summary>A whole number in groups of three: <c>4 200</c>.</summary>
        static string Grouped(double value)
        {
            string digits = Math.Abs(value).ToString("0", Invariant);
            var text = new System.Text.StringBuilder(digits.Length + 4);
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0)
                {
                    text.Append(Group);
                }

                text.Append(digits[i]);
            }

            return (value < 0 ? Minus : string.Empty) + text;
        }
    }
}

using System;
using Spatium.Core.Math;
using Spatium.Gameplay.Bodies;

namespace Spatium.UI.Formatting
{
    /// <summary>
    /// UX spec §7: thousands grouped with U+00A0 (no-break space; S6 UX gate SF10 - the HUD font has no U+202F, which the text engine drew as a
    /// plain, breakable space: `ALT 6 / 987 m` wrapped mid-number), decimal point, true minus U+2212,
    /// <c>+</c> only on signed rates, units switching up at the threshold and back down below 95 % of it. Strings are
    /// built in a reused buffer, and only when the quantised value (or unit) changed.
    /// </summary>
    public sealed class UnitFormatter : IUnitFormatter
    {
        public const char GroupSeparator = '\u00A0';
        public const char Minus = '−';
        const double DownSwitch = 0.95;

        // Distance steps (§7): m 0 dp | km 1 dp | km 0 dp | Mm 1 dp; each step's lower bound in metres.
        static readonly double[] DistanceFrom = { 0, 1e4, 1e7, 1e8 };
        static readonly double[] DistanceDivisor = { 1, 1e3, 1e3, 1e6 };
        static readonly int[] DistanceDecimals = { 0, 1, 0, 1 };
        static readonly string[] DistanceUnit = { "m", "km", "km", "Mm" };
        static readonly int[] WholeDecimals = { 0, 0, 0, 0 };

        // Entry distances (gate S6): m 0 dp | km 1 dp from 1 km.
        static readonly double[] EntryDistanceFrom = { 0, 1e3 };
        static readonly double[] EntryDistanceDivisor = { 1, 1e3 };
        static readonly int[] EntryDistanceDecimals = { 0, 1 };
        static readonly string[] EntryDistanceUnit = { "m", "km" };

        // Speed steps: m/s 1 dp | km/s 2 dp.
        static readonly double[] SpeedFrom = { 0, 1e4 };
        static readonly double[] SpeedDivisor = { 1, 1e3 };
        static readonly int[] SpeedDecimals = { 1, 2 };
        static readonly string[] SpeedUnit = { "m/s", "km/s" };

        // Mass steps (assembly §14): kg 0 dp | t 2 dp | t 1 dp.
        static readonly double[] MassFrom = { 0, 1e3, 1e5 };
        static readonly double[] MassDivisor = { 1, 1e3, 1e3 };
        static readonly int[] MassDecimals = { 0, 2, 1 };
        static readonly string[] MassUnit = { "kg", "t", "t" };

        // Length steps: m 2 dp | m 1 dp.
        static readonly double[] LengthFrom = { 0, 10 };
        static readonly double[] LengthDivisor = { 1, 1 };
        static readonly int[] LengthDecimals = { 2, 1 };
        static readonly string[] LengthUnit = { "m", "m" };

        // Thrust steps: kN 0 dp | MN 2 dp.
        static readonly double[] ThrustFrom = { 0, 1e7 };
        static readonly double[] ThrustDivisor = { 1e3, 1e6 };
        static readonly int[] ThrustDecimals = { 0, 2 };
        static readonly string[] ThrustUnit = { "kN", "MN" };

        /// <summary>The calendar origin the UTC clock counts from (TT seconds less TT − UTC land on it).</summary>
        static readonly DateTime J2000 = new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        readonly char[] _buffer = new char[64];
        int _length;

        public bool Distance(double metres, FormattedValue into) =>
            Stepped(metres, into, DistanceFrom, DistanceDivisor, DistanceDecimals, DistanceUnit, false);

        public bool SignedDistance(double metres, FormattedValue into) =>
            Stepped(metres, into, DistanceFrom, DistanceDivisor, DistanceDecimals, DistanceUnit, true);

        public bool EntryDistance(double metres, FormattedValue into)
        {
            into.UnitIndex = -1;
            return Stepped(metres, into, EntryDistanceFrom, EntryDistanceDivisor, EntryDistanceDecimals, EntryDistanceUnit, false);
        }

        public bool RoundDistance(double metres, FormattedValue into) =>
            Stepped(metres, into, DistanceFrom, DistanceDivisor, WholeDecimals, DistanceUnit, false);

        public bool Kilometres(double metres, FormattedValue into) => Fixed(metres / 1e3, 0, false, 0, "km", into);

        public bool Speed(double metresPerSecond, FormattedValue into) =>
            Stepped(metresPerSecond, into, SpeedFrom, SpeedDivisor, SpeedDecimals, SpeedUnit, false);

        public bool SignedSpeed(double metresPerSecond, FormattedValue into) =>
            Stepped(metresPerSecond, into, SpeedFrom, SpeedDivisor, SpeedDecimals, SpeedUnit, true);

        public bool DeltaV(double metresPerSecond, FormattedValue into) => Fixed(metresPerSecond, 0, false, 0, "m/s", into);

        public bool DeltaVComponent(double metresPerSecond, FormattedValue into) => Fixed(metresPerSecond, 1, true, 0, "m/s", into);

        public bool Heading(double radians, FormattedValue into)
        {
            if (!IsFinite(radians))
            {
                return into.SetUnknown();
            }

            long tenths = Round(MathD.WrapTwoPi(radians) * MathD.RadiansToDegrees * 10.0) % 3600;
            return Number(tenths, 1, 3, false, string.Empty, into);
        }

        public bool Pitch(double radians, FormattedValue into) => Fixed(radians * MathD.RadiansToDegrees, 1, true, 2, string.Empty, into);

        public bool Roll(double radians, FormattedValue into) => Fixed(radians * MathD.RadiansToDegrees, 1, true, 3, string.Empty, into);

        public bool Inclination(double radians, FormattedValue into) => Fixed(radians * MathD.RadiansToDegrees, 2, false, 0, "deg", into);

        public bool Percent(double fraction, FormattedValue into) => Fixed(fraction * 100.0, 0, false, 0, "%", into);

        public bool Ratio(double value, FormattedValue into) => Fixed(value, 2, false, 0, string.Empty, into);

        public bool Gravities(double metresPerSecondSquared, FormattedValue into) =>
            Fixed(metresPerSecondSquared / PhysicalConstants.StandardGravity, 2, false, 0, "g", into);

        public bool Thrust(double newtons, FormattedValue into) => Stepped(newtons, into, ThrustFrom, ThrustDivisor, ThrustDecimals, ThrustUnit, false);

        public bool Mass(double kilograms, FormattedValue into) => Stepped(kilograms, into, MassFrom, MassDivisor, MassDecimals, MassUnit, false);

        public bool Length(double metres, FormattedValue into) => Stepped(metres, into, LengthFrom, LengthDivisor, LengthDecimals, LengthUnit, false);

        public bool Diameter(double metres, FormattedValue into)
        {
            if (!IsFinite(metres))
            {
                return into.SetUnknown();
            }

            long hundredths = Round(metres * 100.0);
            int decimals = hundredths % 10 != 0 ? 2 : hundredths % 100 != 0 ? 1 : 0;
            return Number(hundredths / Pow10(2 - decimals), decimals, 0, false, "m", into, decimals);
        }

        public bool Isp(double seconds, FormattedValue into) => Fixed(seconds, 0, false, 0, "s", into);

        public bool MassFlow(double kilogramsPerSecond, FormattedValue into) => Fixed(kilogramsPerSecond, 1, false, 0, "kg/s", into);

        public bool Count(double count, FormattedValue into) => Fixed(count, 0, false, 0, string.Empty, into);

        // The living vehicle (S6 T6; UX living-vehicle §2.6).
        public bool Power(double watts, FormattedValue into) => Fixed(watts / 1e3, 2, false, 0, "kW", into);

        public bool PowerSigned(double watts, FormattedValue into) => Fixed(watts / 1e3, 2, true, 0, "kW", into);

        public bool PartialPressure(double pascals, FormattedValue into) => Fixed(pascals / 1e3, 1, false, 0, "kPa", into);

        public bool Consumable(double kilograms, FormattedValue into)
        {
            if (!IsFinite(kilograms))
            {
                return into.SetUnknown();
            }

            // The decimals are in the key (step): 10.0 kg and 100 kg never share one.
            int decimals = System.Math.Abs(kilograms) < 99.95 ? 1 : 0;
            return Number(Round(kilograms * Pow10(decimals)), decimals, 0, false, "kg", into, decimals);
        }

        public bool PropellantRate(double kilogramsPerSecond, FormattedValue into)
        {
            double perDay = kilogramsPerSecond * 86400.0;
            return IsFinite(perDay) && perDay >= 24.0 ? Fixed(perDay / 24.0, 1, false, 0, "kg/h", into) : Fixed(perDay, 1, false, 0, "kg/d", into);
        }

        public bool DeadBand(double radians, FormattedValue into) => Fixed(radians * MathD.RadiansToDegrees, 1, false, 0, "deg", into);

        public bool LightTime(double seconds, FormattedValue into) => Fixed(seconds, 2, false, 0, "s", into);

        public bool TimeToShort(double seconds, FormattedValue into)
        {
            if (!IsFinite(seconds) || seconds < 0)
            {
                return into.SetUnknown();
            }

            long total = (long)System.Math.Floor(seconds);
            long days = total / 86400, hours = total / 3600 % 24, minutes = total / 60 % 60, secs = total % 60;
            long key = days > 0 ? total / 3600 * 4 + 1 : hours > 0 || minutes > 0 ? total / 60 * 4 + 2 : total * 4 + 3;
            if (into.Matches(key))
            {
                return false;
            }

            _length = 0;
            if (days > 0)
            {
                AppendDigits(days, 1); Append('d'); Append(' ');
                AppendDigits(hours, 2); Append('h');
            }
            else if (hours > 0)
            {
                AppendDigits(hours, 1); Append('h'); Append(' ');
                AppendDigits(minutes, 2); Append('m');
            }
            else if (minutes > 0)
            {
                AppendDigits(minutes, 1); Append('m');
            }
            else
            {
                AppendDigits(secs, 1); Append('s');
            }

            return into.Set(key, Commit(), string.Empty);
        }

        public bool Mach(double mach, FormattedValue into) => Fixed(mach, 2, false, 0, string.Empty, into);

        public bool DynamicPressure(double pascals, FormattedValue into) => Fixed(pascals / 1e3, 1, false, 0, "kPa", into);

        public bool Degrees(double radians, FormattedValue into) => Fixed(radians * MathD.RadiansToDegrees, 1, false, 0, "deg", into);

        public bool FlightPathAngle(double radians, FormattedValue into) => Fixed(radians * MathD.RadiansToDegrees, 2, false, 0, "deg", into);

        public bool HeatFlux(double wattsPerSquareMetre, FormattedValue into) => Fixed(wattsPerSquareMetre / 1e6, 2, false, 0, "MW/m²", into);

        public bool HeatLoad(double joulesPerSquareMetre, FormattedValue into) => Fixed(joulesPerSquareMetre / 1e7, 1, false, 0, "kJ/cm²", into);

        public bool Temperature(double kelvin, FormattedValue into) => Fixed(kelvin, 0, false, 0, "K", into);

        public bool WarpRate(double rate, FormattedValue into)
        {
            if (!IsFinite(rate))
            {
                return into.SetUnknown();
            }

            long whole = Round(rate);
            if (into.Matches(whole))
            {
                return false;
            }

            _length = 0;
            Append('×');
            AppendGrouped(whole);
            return into.Set(whole, Commit(), string.Empty);
        }

        public string WarpRung(double rate)
        {
            if (rate >= 1e6 && rate % 1e6 == 0) return (rate / 1e6).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "M";
            if (rate >= 1e3 && rate % 1e3 == 0) return (rate / 1e3).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "k";
            return rate.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        public bool TimeTo(double seconds, FormattedValue into)
        {
            if (!IsFinite(seconds) || seconds < 0)
            {
                return into.SetUnknown();
            }

            long total = (long)System.Math.Floor(seconds);
            long days = total / 86400, hours = total / 3600 % 24, minutes = total / 60 % 60, secs = total % 60;
            // Days drop the seconds, so the key is the whole minute there.
            long key = days > 0 ? total / 60 * 2 + 1 : total * 2;
            if (into.Matches(key))
            {
                return false;
            }

            _length = 0;
            if (days > 0)
            {
                AppendDigits(days, 1); Append('d'); Append(' ');
                AppendDigits(hours, 2); Append('h'); Append(' ');
                AppendDigits(minutes, 2); Append('m');
            }
            else if (hours > 0)
            {
                AppendDigits(hours, 1); Append('h'); Append(' ');
                AppendDigits(minutes, 2); Append('m'); Append(' ');
                AppendDigits(secs, 2); Append('s');
            }
            else
            {
                AppendDigits(minutes, 1); Append('m'); Append(' ');
                AppendDigits(secs, 2); Append('s');
            }

            return into.Set(key, Commit(), string.Empty);
        }

        public bool MissionClock(double seconds, FormattedValue into)
        {
            if (!IsFinite(seconds))
            {
                if (into.Matches(long.MaxValue))
                {
                    return false;
                }

                return into.Set(long.MaxValue, "T+ " + FormattedValue.Unknown, string.Empty);
            }

            bool before = seconds < 0;
            long total = (long)System.Math.Floor(System.Math.Abs(seconds));
            long key = before ? -total - 1 : total;
            if (into.Matches(key))
            {
                return false;
            }

            long days = total / 86400, hours = total / 3600 % 24, minutes = total / 60 % 60, secs = total % 60;
            _length = 0;
            Append('T'); Append(before ? Minus : '+'); Append(' ');
            if (days > 0)
            {
                AppendDigits(days, 1); Append('d'); Append(' ');
            }

            AppendDigits(hours, 2); Append(':');
            AppendDigits(minutes, 2); Append(':');
            AppendDigits(secs, 2);
            return into.Set(key, Commit(), string.Empty);
        }

        public bool MissionClockMinutes(double seconds, FormattedValue into)
        {
            if (!IsFinite(seconds))
            {
                return into.Matches(long.MaxValue) ? false : into.Set(long.MaxValue, "T+ " + FormattedValue.Unknown, string.Empty);
            }

            bool before = seconds < 0;
            long total = (long)System.Math.Floor(System.Math.Abs(seconds)) / 60;
            long key = before ? -total - 1 : total;
            if (into.Matches(key))
            {
                return false;
            }

            long days = total / 1440, hours = total / 60 % 24, minutes = total % 60;
            _length = 0;
            Append('T'); Append(before ? Minus : '+'); Append(' ');
            if (days > 0)
            {
                AppendDigits(days, 1); Append('d'); Append(' ');
            }

            AppendDigits(hours, 2); Append(':');
            AppendDigits(minutes, 2);
            return into.Set(key, Commit(), string.Empty);
        }

        public bool SavedAt(DateTime savedUtc, DateTime nowLocal, FormattedValue into)
        {
            if (savedUtc == DateTime.MinValue)
            {
                return into.SetUnknown();
            }

            DateTime local = DateTime.SpecifyKind(savedUtc, DateTimeKind.Utc).ToLocalTime();
            long key = local.Ticks / TimeSpan.TicksPerMinute * 4 + (local.Date == nowLocal.Date ? 1 : local.Date == nowLocal.Date.AddDays(-1) ? 2 : 3);
            if (into.Matches(key))
            {
                return false;
            }

            string time = local.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            string day = local.Date == nowLocal.Date ? "today" : local.Date == nowLocal.Date.AddDays(-1) ? "yesterday"
                : local.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            return into.Set(key, day + " " + time, string.Empty);
        }

        public bool Utc(double secondsSinceJ2000, FormattedValue into)
        {
            if (!IsFinite(secondsSinceJ2000))
            {
                return into.SetUnknown();
            }

            // Simulation time is TT; the clock is UTC (leap seconds after 2017 are not modelled, see TimeScales).
            long whole = (long)System.Math.Floor(secondsSinceJ2000 - TimeScales.TerrestrialMinusUtcSeconds + 1e-6);
            if (into.Matches(whole))
            {
                return false;
            }

            DateTime t = J2000.AddSeconds(whole);
            _length = 0;
            AppendDigits(t.Year, 4); Append('-');
            AppendDigits(t.Month, 2); Append('-');
            AppendDigits(t.Day, 2); Append(' ');
            AppendDigits(t.Hour, 2); Append(':');
            AppendDigits(t.Minute, 2); Append(':');
            AppendDigits(t.Second, 2);
            return into.Set(whole, Commit(), "UTC");
        }

        public bool UtcTimeOfDay(double secondsSinceJ2000, FormattedValue into)
        {
            if (!IsFinite(secondsSinceJ2000))
            {
                return into.SetUnknown();
            }

            long whole = (long)System.Math.Floor(secondsSinceJ2000 - TimeScales.TerrestrialMinusUtcSeconds + 1e-6);
            if (into.Matches(whole))
            {
                return false;
            }

            DateTime t = J2000.AddSeconds(whole);
            _length = 0;
            AppendDigits(t.Hour, 2); Append(':');
            AppendDigits(t.Minute, 2); Append(':');
            AppendDigits(t.Second, 2);
            return into.Set(whole, Commit(), "UTC");
        }

        /// <summary>A value with a unit ladder and hysteresis.</summary>
        bool Stepped(double value, FormattedValue into, double[] from, double[] divisor, int[] decimals, string[] units, bool signed)
        {
            if (!IsFinite(value))
            {
                return into.SetUnknown();
            }

            double magnitude = System.Math.Abs(value);
            int target = 0;
            while (target + 1 < from.Length && magnitude >= from[target + 1])
            {
                target++;
            }

            int step = into.UnitIndex;
            // A read-out reused for a quantity with a shorter ladder starts afresh (no hysteresis across quantities).
            if (step < 0 || step >= from.Length || target > step)
            {
                step = target;
            }
            else
            {
                while (step > target && magnitude < from[step] * DownSwitch)
                {
                    step--;
                }
            }

            into.UnitIndex = step;
            long scaled = Round(value / divisor[step] * Pow10(decimals[step]));
            return Number(scaled, decimals[step], 0, signed, units[step], into, step);
        }

        bool Fixed(double value, int decimals, bool signed, int integerDigits, string unit, FormattedValue into)
        {
            if (!IsFinite(value))
            {
                return into.SetUnknown();
            }

            return Number(Round(value * Pow10(decimals)), decimals, integerDigits, signed, unit, into);
        }

        /// <summary>Writes <paramref name="scaled"/> / 10^decimals; groups the integer part unless it is zero-padded.</summary>
        bool Number(long scaled, int decimals, int integerDigits, bool signed, string unit, FormattedValue into, int step = 0)
        {
            long key = scaled * 8 + step;
            if (into.Matches(key) && string.Equals(into.Unit, unit, StringComparison.Ordinal))
            {
                return false;
            }

            _length = 0;
            if (scaled < 0)
            {
                Append(Minus);
            }
            else if (signed)
            {
                Append('+');
            }

            long magnitude = System.Math.Abs(scaled);
            long divisor = Pow10(decimals);
            long whole = magnitude / divisor;
            if (integerDigits > 0)
            {
                AppendDigits(whole, integerDigits);
            }
            else
            {
                AppendGrouped(whole);
            }

            if (decimals > 0)
            {
                Append('.');
                AppendDigits(magnitude % divisor, decimals);
            }

            return into.Set(key, Commit(), unit);
        }

        void Append(char c) => _buffer[_length++] = c;

        void AppendDigits(long value, int minDigits)
        {
            int start = _length;
            do
            {
                _buffer[_length++] = (char)('0' + value % 10);
                value /= 10;
            }
            while (value > 0 || _length - start < minDigits);

            Array.Reverse(_buffer, start, _length - start);
        }

        void AppendGrouped(long value)
        {
            int start = _length;
            int digits = 0;
            do
            {
                if (digits > 0 && digits % 3 == 0)
                {
                    _buffer[_length++] = GroupSeparator;
                }

                _buffer[_length++] = (char)('0' + value % 10);
                value /= 10;
                digits++;
            }
            while (value > 0);

            Array.Reverse(_buffer, start, _length - start);
        }

        string Commit() => new string(_buffer, 0, _length);

        static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        static long Round(double value) => (long)System.Math.Round(value, MidpointRounding.AwayFromZero);

        static long Pow10(int decimals)
        {
            long result = 1;
            for (int i = 0; i < decimals; i++)
            {
                result *= 10;
            }

            return result;
        }

        // Hall systems (S6 T6): UX living-vehicle §2.6, §8.1.

        public bool RatedPower(double watts, FormattedValue into) => Power(watts, into);

        public bool Energy(double joules, FormattedValue into) => Fixed(joules / 3.6e6, 1, false, 0, "kWh", into);

        public bool EnduranceDays(double days, FormattedValue into) => Fixed(days, 1, false, 0, "d", into);

        public bool EnduranceTime(double seconds, FormattedValue into)
        {
            if (!IsFinite(seconds) || seconds < 0)
            {
                return into.SetUnknown();
            }

            long total = (long)System.Math.Floor(seconds / 60.0);
            long days = total / 1440, hours = total / 60 % 24, minutes = total % 60;
            if (into.Matches(total))
            {
                return false;
            }

            _length = 0;
            if (days > 0)
            {
                AppendDigits(days, 1); Append('d'); Append(' ');
                AppendDigits(hours, 2); Append('h');
            }
            else if (hours > 0)
            {
                AppendDigits(hours, 1); Append('h'); Append(' ');
                AppendDigits(minutes, 2); Append('m');
            }
            else
            {
                AppendDigits(minutes, 1); Append('m');
            }

            return into.Set(total, Commit(), string.Empty);
        }
    }
}

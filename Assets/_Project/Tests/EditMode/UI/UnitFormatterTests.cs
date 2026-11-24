using NUnit.Framework;
using Spatium.UI.Formatting;
using Spatium.UI.Map;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>The formatter against UX spec §7's own examples and rules.</summary>
    public sealed class UnitFormatterTests
    {
        static readonly string G = UnitFormatter.GroupSeparator.ToString(); // no-break space: a value never breaks inside its digits
        const string Minus = "−";
        const double Deg = System.Math.PI / 180.0;

        static readonly UnitFormatter Format = new UnitFormatter();

        static string Text(System.Func<FormattedValue, bool> format)
        {
            var value = new FormattedValue();
            format(value);
            return value.Text + (value.Unit.Length > 0 ? " " + value.Unit : string.Empty);
        }

        [Test]
        public void Distances_follow_the_spec_examples()
        {
            Assert.That(Text(v => Format.Distance(8412, v)), Is.EqualTo("8" + G + "412 m"));
            Assert.That(Text(v => Format.Distance(412300, v)), Is.EqualTo("412.3 km"));
            Assert.That(Text(v => Format.Distance(384.4e6, v)), Is.EqualTo("384.4 Mm"));
            Assert.That(Text(v => Format.Distance(12345e3, v)), Is.EqualTo("12" + G + "345 km"), "0 dp from 10 000 km");
            Assert.That(Text(v => Format.Distance(-1240e3, v)), Is.EqualTo(Minus + "1" + G + "240.0 km"), "true minus");
        }

        [Test]
        public void Units_switch_up_at_the_threshold_and_down_below_95_percent()
        {
            var value = new FormattedValue();
            Format.Distance(9999, value);
            Assert.That(value.Unit, Is.EqualTo("m"));
            Format.Distance(10000, value);
            Assert.That(value.Text + " " + value.Unit, Is.EqualTo("10.0 km"), "up at the threshold");
            Format.Distance(9600, value);
            Assert.That(value.Text + " " + value.Unit, Is.EqualTo("9.6 km"), "no flicker just below it");
            Format.Distance(9400, value);
            Assert.That(value.Text + " " + value.Unit, Is.EqualTo("9" + G + "400 m"), "down below 95 %");

            var speed = new FormattedValue();
            Format.Speed(10000, speed);
            Assert.That(speed.Text + " " + speed.Unit, Is.EqualTo("10.00 km/s"));
            Format.Speed(9600, speed);
            Assert.That(speed.Unit, Is.EqualTo("km/s"));
            Format.Speed(9400, speed);
            Assert.That(speed.Text + " " + speed.Unit, Is.EqualTo("9" + G + "400.0 m/s"));
        }

        [Test]
        public void Assembly_quantities_follow_the_assembly_spec()
        {
            // Vehicle-assembly UX §14: mass kg 0 dp below 1 000 kg, t 2 dp below 100 t, t 1 dp above; length 2 dp below 10 m;
            // thrust kN 0 dp, MN 2 dp from 10 000 kN; Isp s 0 dp; a standard diameter as written.
            Assert.That(Text(v => Format.Mass(470, v)), Is.EqualTo("470 kg"));
            Assert.That(Text(v => Format.Mass(18100, v)), Is.EqualTo("18.10 t"));
            Assert.That(Text(v => Format.Mass(312400, v)), Is.EqualTo("312.4 t"));
            Assert.That(Text(v => Format.Length(4.226, v)), Is.EqualTo("4.23 m"));
            Assert.That(Text(v => Format.Length(54.6, v)), Is.EqualTo("54.6 m"));
            Assert.That(Text(v => Format.Thrust(7.6e6, v)), Is.EqualTo("7" + G + "600 kN"));
            Assert.That(Text(v => Format.Thrust(1.2e7, v)), Is.EqualTo("12.00 MN"));
            Assert.That(Text(v => Format.Isp(311.4, v)), Is.EqualTo("311 s"));
            Assert.That(Text(v => Format.Diameter(1.25, v)), Is.EqualTo("1.25 m"));
            Assert.That(Text(v => Format.Diameter(3.7, v)), Is.EqualTo("3.7 m"));
            Assert.That(Text(v => Format.Diameter(9.0, v)), Is.EqualTo("9 m"));
        }

        [Test]
        public void Speeds_and_delta_v_follow_the_spec()
        {
            Assert.That(Text(v => Format.Speed(7712.44, v)), Is.EqualTo("7" + G + "712.4 m/s"));
            Assert.That(Text(v => Format.DeltaV(3412.4, v)), Is.EqualTo("3" + G + "412 m/s"));
            Assert.That(Text(v => Format.SignedSpeed(12.6, v)), Is.EqualTo("+12.6 m/s"), "explicit + on signed rates");
            Assert.That(Text(v => Format.SignedSpeed(-12.6, v)), Is.EqualTo(Minus + "12.6 m/s"));
            Assert.That(Text(v => Format.Speed(12.6, v)), Is.EqualTo("12.6 m/s"), "no + on unsigned values");
        }

        [Test]
        public void Times_follow_the_spec_examples()
        {
            Assert.That(Text(v => Format.TimeTo(12 * 60 + 40, v)), Is.EqualTo("12m 40s"));
            Assert.That(Text(v => Format.TimeTo(3600 + 8 * 60 + 44, v)), Is.EqualTo("1h 08m 44s"));
            Assert.That(Text(v => Format.TimeTo(2 * 86400 + 4 * 3600 + 13 * 60 + 9, v)), Is.EqualTo("2d 04h 13m"));
            Assert.That(Text(v => Format.MissionClock(12 * 60 + 41, v)), Is.EqualTo("T+ 00:12:41"));
            Assert.That(Text(v => Format.MissionClock(2 * 86400 + 4 * 3600 + 13 * 60 + 9, v)), Is.EqualTo("T+ 2d 04:13:09"));
            Assert.That(Text(v => Format.MissionClock(double.NaN, v)), Is.EqualTo("T+ —"), "before launch");
        }

        [Test]
        public void Utc_is_simulation_TT_less_the_leap_seconds_and_TT_offset()
        {
            // 2031-03-18 14:40:00 UTC is 984 883 200 calendar seconds after 2000-01-01 12:00 UTC; TT runs 69.184 s ahead
            // (32.184 s + 37 leap seconds since 2017).
            Assert.That(Text(v => Format.Utc(984883200.0 + 69.184, v)), Is.EqualTo("2031-03-18 14:40:00 UTC"));
            Assert.That(Text(v => Format.Utc(984883200.0 + 69.184 - 0.5, v)), Is.EqualTo("2031-03-18 14:39:59 UTC"));
            Assert.That(Text(v => Format.Utc(86400.0 * 366 + 3600 * 12 + 61 + 69.184, v)), Is.EqualTo("2001-01-02 00:01:01 UTC"), "2000 is a leap year");
        }

        [Test]
        public void Angles_are_degrees_with_fixed_digits()
        {
            Assert.That(Text(v => Format.Heading(91.2 * Deg, v)), Is.EqualTo("091.2"));
            Assert.That(Text(v => Format.Heading(359.97 * Deg, v)), Is.EqualTo("000.0"), "rounds round the circle");
            Assert.That(Text(v => Format.Pitch(4.3 * Deg, v)), Is.EqualTo("+04.3"));
            Assert.That(Text(v => Format.Roll(-0.4 * Deg, v)), Is.EqualTo(Minus + "000.4"));
            Assert.That(Text(v => Format.Inclination(28.62 * Deg, v)), Is.EqualTo("28.62 deg"));
        }

        [Test]
        public void Air_data_and_load_follow_the_M2_column()
        {
            // Spec §2.7 / §7: Mach 2 dp, q in kPa 1 dp, angle of attack in deg 1 dp, load as a whole percentage.
            Assert.That(Text(v => Format.Mach(0.874, v)), Is.EqualTo("0.87"));
            Assert.That(Text(v => Format.Mach(2.306, v)), Is.EqualTo("2.31"));
            Assert.That(Text(v => Format.DynamicPressure(32412, v)), Is.EqualTo("32.4 kPa"));
            Assert.That(Text(v => Format.DynamicPressure(1234567, v)), Is.EqualTo("1" + G + "234.6 kPa"), "grouped like every number");
            Assert.That(Text(v => Format.Degrees(6.4 * Deg, v)), Is.EqualTo("6.4 deg"));
            Assert.That(Text(v => Format.Percent(0.78, v)), Is.EqualTo("78 %"));
            Assert.That(Text(v => Format.Mach(double.NaN, v)), Is.EqualTo("—"), "below the minimum Mach the model gives NaN: a dash");
            Assert.That(Text(v => Format.Degrees(double.NaN, v)), Is.EqualTo("—"));
            Assert.That(Text(v => Format.Percent(double.NaN, v)), Is.EqualTo("—"), "no structural model: a dash, never 0 %");
        }

        [Test]
        public void Unknown_values_show_a_dash_never_zero_or_NaN()
        {
            Assert.That(Format.Distance(double.NaN, new FormattedValue()), Is.True);
            var value = new FormattedValue();
            Format.Distance(double.NaN, value);
            Assert.That(value.Text, Is.EqualTo("—"));
            Format.Speed(double.PositiveInfinity, value);
            Assert.That(value.Text, Is.EqualTo("—"));
        }

        [Test]
        public void An_unchanged_value_reports_no_change()
        {
            var value = new FormattedValue();
            Assert.That(Format.Distance(412301, value), Is.True);
            Assert.That(Format.Distance(412312, value), Is.False, "same at 1 dp: no new string");
            Assert.That(Format.Distance(412360, value), Is.True);
        }

        [Test]
        public void The_scale_bar_rounds_down_to_1_2_5()
        {
            Assert.That(ScaleBar.Nice(1.9e6), Is.EqualTo(1e6));
            Assert.That(ScaleBar.Nice(3.7e6), Is.EqualTo(2e6));
            Assert.That(ScaleBar.Nice(9.99e3), Is.EqualTo(5e3));
            Assert.That(ScaleBar.Nice(1000), Is.EqualTo(1000));
        }
    }
}

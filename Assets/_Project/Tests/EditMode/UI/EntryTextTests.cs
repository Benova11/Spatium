using NUnit.Framework;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;

namespace Spatium.Tests.EditMode.UI
{
    /// <summary>
    /// The entry column's words against the UX gate review (2026-11-23): one bank formatter, right = + (B7); entry distances in one family
    /// (S6); chute rows on one line of at most 44 characters, quiet in vacuum (S5); the PREP list's keys in their own column (S1); the
    /// PROGRAM block's entry line in the dial's words and its PREP header (B7, S1).
    /// </summary>
    public sealed class EntryTextTests
    {
        const double Deg = MathD.DegreesToRadians;

        [Test]
        public void Bank_is_signed_right_positive_from_lift_up_and_the_program_line_prints_it_with_the_dials_formatter()
        {
            // Core's BankGeometry: + rolls the lift toward v̂ × û, the right seen from behind the capsule.
            Assert.That(EntryText.Bank(62 * Deg), Is.EqualTo("62 R"));
            Assert.That(EntryText.Bank(-45 * Deg), Is.EqualTo("45 L"));
            Assert.That(EntryText.Bank(0), Is.EqualTo("0"));
            Assert.That(EntryText.Bank(180 * Deg), Is.EqualTo("180"));

            var text = new ProgramText(new UnitFormatter());
            var status = ProgramStatus.Running(FlightProgramId.Entry, ProgramState.Active, ProgramPhase.EntryGuided, ProgramStatusKind.EntryFlight, 6443, -49 * Deg,
                30800, 1);
            text.Status(in status);
            Assert.That(text.StatusText, Is.EqualTo("cmd 49 L · reversal 1"), "the flown bank in the dial's `cmd` words; PRED and XR only in the entry column");
        }

        [Test]
        public void The_bank_label_keeps_the_mode_on_its_own_line()
        {
            var cue = new EntryGuidanceCue(false, 1, false, double.NaN, double.NaN, mode: EntryGuidanceMode.Backup);
            Assert.That(EntryText.BankLabel(-64 * Deg, -49 * Deg, in cue, double.PositiveInfinity), Is.EqualTo("BACKUP const bank\nBANK 64 L · cmd 49 L · reversal 1"));
        }

        [Test]
        public void Entry_distances_read_metres_below_one_kilometre_and_kilometres_to_one_decimal_above_on_every_panel()
        {
            var text = new EntryText(new UnitFormatter());
            Assert.That(text.Miss(6443), Is.EqualTo("+6.4\u00A0km long"));
            Assert.That(text.Miss(-812), Is.EqualTo("−812\u00A0m short"));
            Assert.That(text.Crossrange(-30800), Is.EqualTo("30.8\u00A0km L"));
            Assert.That(text.Crossrange(4106), Is.EqualTo("4.1\u00A0km R"), "no hysteresis carried from another read-out's unit");
            Assert.That(text.Range(1_412_000), Is.EqualTo("1" + UnitFormatter.GroupSeparator + "412.0\u00A0km"));
        }

        [Test]
        public void Chute_rows_are_one_line_of_at_most_44_characters_and_quiet_only_for_want_of_air()
        {
            var text = new EntryText(new UnitFormatter());
            var limits = new ParachuteDeployLimits(10_000, 0.9, 2_000, 10_000);
            var vacuum = new ParachuteSetReadout("Drogue", 0, ParachuteCanopyState.Packed, 2, 0, 0, limits, 7_000, ParachuteLimit.NoAir, double.NaN);
            string row = text.ChuteRow(in vacuum, double.NaN, double.NaN, true, 120);
            Assert.That(row, Is.EqualTo("DROGUE  auto 7.0\u00A0km · safe < 10 kPa, M 0.9"));
            Assert.That(row.Length, Is.LessThanOrEqualTo(44));
            Assert.That(row, Does.Not.Contain("OUTSIDE"), "no air is not a fault");
            Assert.That(EntryText.ChuteRowQuiet(in vacuum), Is.True);

            var fast = new ParachuteSetReadout("Main", 1, ParachuteCanopyState.Packed, 3, 0, 0, new ParachuteDeployLimits(4_000, 0.9, 2_000, 10_000), 3_000,
                ParachuteLimit.DynamicPressure, double.NaN);
            string main = text.ChuteRow(in fast, 22_000, 2.0, true, 120);
            Assert.That(main, Is.EqualTo("MAIN    auto 3.0\u00A0km · safe < 4 kPa, M 0.9"));
            Assert.That(EntryText.ChuteRowQuiet(in fast), Is.False);
        }

        [Test]
        public void The_prep_list_names_the_stage_and_keeps_every_key_in_its_own_right_aligned_column()
        {
            var prep = new EntryPrepList(true, true, false, false, false, "S11 RETURN");
            string[] lines = EntryText.PrepList(in prep).Split('\n');
            Assert.That(lines[1], Is.EqualTo("[>] " + "jettison S11 RETURN".PadRight(EntryText.PrepStepWidth) + "   SPACE"));
            foreach (string line in lines)
            {
                Assert.That(line.Length, Is.EqualTo(4 + EntryText.PrepStepWidth + EntryText.PrepKeyWidth), line);
                Assert.That(line[3 + EntryText.PrepStepWidth], Is.EqualTo(' '), "a gap before the key column: " + line);
            }

            Assert.That(ProgramText.HeaderWord(ProgramState.Armed, ProgramPhase.EntryPrep), Is.EqualTo("PREP"), "the header shows the phase");
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spatium.Company.Commands;
using Spatium.Company.Reading;
using Spatium.Company.Rules;
using Spatium.Company.Session;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Session;
using Spatium.Services.Time;
using Spatium.Tests.EditMode.Company;

namespace Spatium.Tests.EditMode.Gameplay.Company
{
    /// <summary>
    /// Time shown running (S8 T4; UX §2.6) over the real year: a run shows a month's days at seven a second and never outlasts six
    /// seconds; stopping it stops time at the month it had reached; a year played through it is the same year as one run in one go;
    /// and a press that finds the year over opens the Record.
    /// </summary>
    public sealed class TimeRunTests
    {
        const float Frame = 1f / 60f;

        sealed class Clock : ITimeProvider
        {
            public float DeltaTime => Frame;
            public float UnscaledDeltaTime => Frame;
            public double RealtimeSinceStartup => 0;
            public int FrameCount => 0;
        }

        sealed class Flow : ICompanyFlow
        {
            public readonly List<CompanyScreen> Went = new List<CompanyScreen>();

            public void Go(CompanyScreen screen) => Went.Add(screen);
        }

        sealed class Steps : ICompanyTimeStep
        {
            readonly IYearRun _run;

            public Steps(IYearRun run) => _run = run;

            public RunResult Step() => _run.Step();
        }

        sealed class Rig
        {
            public readonly CompanyRig Company = CompanyRig.Real();
            public readonly YearRun Year;
            public readonly Flow Flow = new Flow();
            public readonly TimeRun Time;
            public readonly BoardSettings Settings = BoardSettings.Default;
            public readonly CompanyScreenBoard Screens = new CompanyScreenBoard();

            public Rig(string seed)
            {
                Year = new YearRun(Company.Session, Company.Source, Company.Walker);
                Company.Start(seed);
                Year.Begin(0);
                Screens.Show(CompanyScreen.Board);
                Time = new TimeRun(new Steps(Year), Year, Company.Overview, Flow, Screens, new Clock(), Settings);
            }

            public int Today => Company.Overview.Company().Today;

            /// <summary>Presses until time runs (the presses before it only turn the halts already waiting); answers what refuses it.</summary>
            public void PressUntilItRuns()
            {
                for (int guard = 0; guard < 50 && !Time.Running; guard++)
                {
                    Time.Press();
                    Answer();
                }

                Assert.That(Time.Running, Is.True, "time runs once the halts are read");
            }

            public void Answer()
            {
                if (Time.Refusal.Count > 0)
                {
                    QuestionView question = Company.Events.Questions().First();
                    Assert.That(Company.Do(new AnswerQuestion(question.Id, question.Options[0])).Accepted);
                }
            }

            /// <summary>Ticks until the run ends; the seconds it was shown for.</summary>
            public double TickToTheStop()
            {
                int frames = 0;
                while (Time.Running)
                {
                    Assert.That(++frames, Is.LessThan(10_000));
                    Time.Tick();
                }

                return frames * Frame;
            }
        }

        [Test]
        public void A_run_shows_a_months_days_at_seven_a_second_and_ends_on_the_companys_day()
        {
            var rig = new Rig("run-shown");
            int month = rig.Company.State.Month;
            rig.PressUntilItRuns();
            int from = rig.Time.FromDay;
            Assert.That(rig.Company.State.Month, Is.EqualTo(month + 1), "the month is the company's already; the screen follows");
            Assert.That(rig.Time.ShownDay, Is.EqualTo(from));

            for (int i = 0; i < 60; i++)
            {
                rig.Time.Tick();
            }

            Assert.That(rig.Time.Running, Is.True);
            Assert.That(rig.Time.ShownDay - from, Is.EqualTo(rig.Settings.RunDaysPerSecond).Within(0.01), "a second of the player's is seven days");

            double seconds = 1.0 + rig.TickToTheStop();
            Assert.That(rig.Time.ShownDay, Is.EqualTo(rig.Today), "it ends on the company's own day");
            Assert.That(seconds, Is.LessThanOrEqualTo(rig.Settings.RunMostSeconds + 12 * Frame));
        }

        [Test]
        public void Stopping_a_run_stops_time_at_the_month_it_had_reached()
        {
            var rig = new Rig("run-stopped");
            int month = rig.Company.State.Month;
            rig.PressUntilItRuns();
            for (int i = 0; i < 10; i++)
            {
                rig.Time.Tick();
            }

            int version = rig.Time.Version;
            rig.Time.Stop();
            Assert.That(rig.Time.Running, Is.False);
            Assert.That(rig.Time.Version, Is.GreaterThan(version), "the screens are told");
            Assert.That(rig.Time.ShownDay, Is.EqualTo(rig.Today));
            ulong stopped = rig.Company.Walker.Hash(rig.Company.State);
            for (int i = 0; i < 600; i++)
            {
                rig.Time.Tick();
            }

            Assert.That(rig.Company.State.Month, Is.EqualTo(month + 1), "one month ended, and no other");
            Assert.That(rig.Company.Walker.Hash(rig.Company.State), Is.EqualTo(stopped), "nothing moves after the stop");

            // Enter while it runs is a stop too.
            rig.PressUntilItRuns();
            int reached = rig.Company.State.Month;
            rig.Time.Press();
            Assert.That(rig.Time.Running, Is.False);
            Assert.That(rig.Company.State.Month, Is.EqualTo(reached));
        }

        [Test]
        public void A_year_shown_running_is_the_same_year_and_no_run_outlasts_six_seconds()
        {
            var shown = new Rig("run-year");
            CompanyRig plain = CompanyRig.Real();
            var year = new YearRun(plain.Session, plain.Source, plain.Walker);
            plain.Start("run-year");
            year.Begin(0);
            for (int guard = 0; !plain.State.IsOver() || year.Current.Waits; guard++)
            {
                Assert.That(guard, Is.LessThan(400));
                if (year.Run().Reasons.Count > 0)
                {
                    QuestionView question = plain.Events.Questions().First();
                    plain.Do(new AnswerQuestion(question.Id, question.Options[0]));
                }
            }

            double longest = 0;
            int runs = 0;
            for (int guard = 0; !shown.Company.State.IsOver() || shown.Year.Current.Waits; guard++)
            {
                Assert.That(guard, Is.LessThan(400));
                shown.Time.Press();
                shown.Answer();
                if (shown.Time.Running)
                {
                    runs++;
                    int before = shown.Year.EventsRaised;
                    Assert.That(shown.Time.EventsBefore, Is.LessThanOrEqualTo(before));
                    longest = System.Math.Max(longest, shown.TickToTheStop());
                }
            }

            Assert.That(runs, Is.GreaterThan(3));
            Assert.That(longest, Is.LessThanOrEqualTo(shown.Settings.RunMostSeconds + 12 * Frame), "the longest run");
            Assert.That(shown.Company.Walker.Hash(shown.Company.State), Is.EqualTo(plain.Walker.Hash(plain.State)), "the same year");
            // The press that read the year's last stop opened the Record by itself (UX §6) — once, and not before that stop was read.
            Assert.That(shown.Flow.Went, Is.EqualTo(new[] { CompanyScreen.Record }));

            // Enter after that opens the Record again, and moves nothing.
            ulong over = shown.Company.Walker.Hash(shown.Company.State);
            shown.Time.Press();
            Assert.That(shown.Flow.Went, Is.EqualTo(new[] { CompanyScreen.Record, CompanyScreen.Record }));
            Assert.That(shown.Time.Running, Is.False);
            Assert.That(shown.Company.Walker.Hash(shown.Company.State), Is.EqualTo(over));
        }

        /// <summary>Gate-4 C-S1: the run reads the screen itself — the frame another screen comes up it stops, and no further month ends.</summary>
        [Test]
        public void A_run_stops_itself_the_frame_another_screen_comes_up()
        {
            var rig = new Rig("run-screen");
            rig.PressUntilItRuns();
            int month = rig.Company.State.Month;
            rig.Screens.Show(CompanyScreen.Jobs);
            rig.Time.Tick();
            Assert.That(rig.Time.Running, Is.False);
            Assert.That(rig.Time.StoppedByPlayer, Is.True);
            for (int i = 0; i < 600; i++)
            {
                rig.Time.Tick();
            }

            Assert.That(rig.Company.State.Month, Is.EqualTo(month), "no month ended under the other screen");
        }
    }
}

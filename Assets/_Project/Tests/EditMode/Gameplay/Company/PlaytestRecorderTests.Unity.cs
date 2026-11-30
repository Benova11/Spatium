using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Spatium.Gameplay.Company.Board;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Playtest;
using Spatium.Services.Diagnostics;
using Spatium.Services.Playtest;
using Spatium.Services.Runtime;
using Spatium.Services.Time;
using Spatium.Tests.EditMode.Company;

namespace Spatium.Tests.EditMode.Gameplay.Company
{
    /// <summary>
    /// The playtest recorder (S8 T7): what a hesitation is judged from — the seconds on a choice, the options the pointer went over,
    /// its moves between them — is counted from the facts the screens report, on a clock set by hand; and the design desk is
    /// "prompted" only by a card's own button or soon after a refusal or a cue.
    /// </summary>
    public sealed class PlaytestRecorderTests
    {
        sealed class Clock : ITimeProvider, IWallClock
        {
            public double Seconds;
            public float DeltaTime => 0;
            public float UnscaledDeltaTime => 0;
            public double RealtimeSinceStartup => Seconds;
            public int FrameCount => 0;
            public DateTime UtcNow => new DateTime(2026, 11, 30, 20, 0, 0, DateTimeKind.Utc).AddSeconds(Seconds);
        }

        sealed class Build : IBuildIdentity
        {
            string IBuildIdentity.Build => "test-build";
            public string Platform => "test";
        }

        sealed class Quiet : ILogService
        {
            public void Info(string source, string message)
            {
            }

            public void Warning(string source, string message)
            {
            }

            public void Error(string source, string message)
            {
            }

            public void Exception(string source, Exception exception)
            {
            }
        }

        sealed class NoRun : ITimeRunReader
        {
            public bool Running => false;
            public double ShownDay => 0;
            public int FromDay => 0;
            public int EventsBefore => 0;
            public IReadOnlyList<string> Refusal => Array.Empty<string>();
            public bool StoppedByPlayer => false;
            public int Version => 0;
        }

        sealed class Captured : IPlaytestLog
        {
            public readonly List<PlaytestEvent> Events = new List<PlaytestEvent>();

            public void Write(PlaytestEvent playtestEvent) => Events.Add(playtestEvent);

            public PlaytestEvent Last(string name) => Events.Last(e => e.Name == name);
        }

        sealed class Rig
        {
            public readonly Clock Clock = new Clock();
            public readonly Captured Log = new Captured();
            public readonly CompanyScreenBoard Screens = new CompanyScreenBoard();
            public readonly PlaytestRecorder Recorder;

            public Rig()
            {
                CompanyRig company = CompanyRig.Real();
                company.Start("playtest");
                Screens.Show(CompanyScreen.Board);
                Recorder = new PlaytestRecorder(Log, new PlaytestCompany(company.Source, company.Calendar, Screens, new NoRun()),
                    new PlaytestSession(Clock, Clock, new Build(), new NullPlaytestLog(), new Quiet()), new PlaytestSettings(10.0));
                Recorder.Tick();
            }

            public void At(double seconds) => Clock.Seconds = seconds;

            public void Show(CompanyScreen screen)
            {
                Screens.Show(screen);
                Recorder.Tick();
            }
        }

        static object Field(PlaytestEvent e, string key) => e.Fields.Single(f => f.Key == key).Value;

        [Test]
        public void A_choice_is_timed_and_its_hovered_options_and_pointer_moves_counted_from_the_facts()
        {
            var rig = new Rig();
            Assert.That(rig.Log.Events[0].Name, Is.EqualTo("session_start"));
            Assert.That(Field(rig.Log.Events[0], "seed"), Is.EqualTo("playtest"));
            Assert.That(rig.Log.Events[0].GameDate, Does.StartWith("2031-01-"));
            Assert.That(rig.Log.Events[0].Screen, Is.EqualTo("board"));

            rig.Show(CompanyScreen.Jobs);
            rig.At(100);
            rig.Recorder.Presented("job:meridian", DecisionKind.Sign, new[] { "take", "decline", "design" });
            rig.Recorder.Presented("job:meridian", DecisionKind.Sign, new[] { "take", "decline", "design" });
            Assert.That(rig.Log.Events.Count(e => e.Name == "decision_presented"), Is.EqualTo(1), "said again while it is still on screen changes nothing");
            Assert.That(Field(rig.Log.Last("decision_presented"), "kind"), Is.EqualTo("sign"));

            // take → take (the pointer stayed: no move) → design → take → decline: four arrivals on three different options.
            rig.Recorder.Hovered("job:meridian", "take");
            rig.Recorder.Hovered("job:meridian", "take");
            rig.Recorder.Hovered("job:meridian", "design");
            rig.Recorder.Hovered("job:meridian", "take");
            rig.Recorder.Hovered("job:meridian", "decline");
            rig.Recorder.Hovered("job:lattice", "take");
            rig.At(112.5);
            rig.Recorder.Made("job:meridian", "decline");

            PlaytestEvent made = rig.Log.Last("decision_made");
            Assert.That(Field(made, "choice"), Is.EqualTo("decline"));
            Assert.That(Field(made, "seconds"), Is.EqualTo(12.5));
            Assert.That(Field(made, "options_hovered"), Is.EqualTo(3L));
            Assert.That(Field(made, "pointer_moves"), Is.EqualTo(4L));
            Assert.That(made.Screen, Is.EqualTo("jobs"));

            // Looked at and left without choosing: still time spent on it, logged as no choice. Never looked at: nothing.
            rig.Recorder.Presented("job:halo", DecisionKind.Sign, new[] { "take", "decline", "design" });
            rig.Recorder.Presented("job:tern", DecisionKind.Sign, new[] { "take", "decline", "design" });
            rig.Recorder.Hovered("job:halo", "take");
            rig.At(120);
            int before = rig.Log.Events.Count;
            rig.Recorder.Withdrawn("job:halo");
            rig.Recorder.Withdrawn("job:tern");
            Assert.That(rig.Log.Events.Count, Is.EqualTo(before + 1));
            PlaytestEvent left = rig.Log.Last("decision_made");
            Assert.That((Field(left, "decision_id"), Field(left, "choice"), Field(left, "seconds"), Field(left, "options_hovered")),
                Is.EqualTo(((object)"job:halo", (object)"none", (object)7.5, (object)1L)));
        }

        [Test]
        public void The_desk_is_prompted_by_a_cards_button_or_within_the_window_after_a_refusal_and_not_otherwise()
        {
            var rig = new Rig();

            // The D key, long after anything was said: unprompted. Forty seconds at the desk, two Prove runs, built.
            rig.At(200);
            rig.Recorder.OpeningVia(DeskVia.Key);
            rig.Show(CompanyScreen.Design);
            rig.Recorder.ProposalChosen("capable");
            rig.Recorder.SheetTuned();
            rig.Recorder.ProveRun();
            rig.Recorder.ProveRun();
            rig.Recorder.Built();
            rig.At(240);
            rig.Show(CompanyScreen.Board);
            PlaytestEvent desk = rig.Log.Last("desk_open");
            Assert.That((Field(desk, "prompted"), Field(desk, "via"), Field(desk, "seconds"), Field(desk, "prove_runs"), Field(desk, "built")),
                Is.EqualTo(((object)false, (object)"key", (object)40.0, (object)2L, (object)true)));
            PlaytestEvent proposal = rig.Log.Last("proposal");
            Assert.That((Field(proposal, "tag"), Field(proposal, "tuned_after")), Is.EqualTo(((object)"capable", (object)true)));

            // The same key 9 s after a refusal: prompted. 11 s after: not.
            rig.At(300);
            rig.Recorder.Refused("No rocket is ready in the factory.");
            rig.At(309);
            rig.Recorder.OpeningVia(DeskVia.Key);
            rig.Show(CompanyScreen.Design);
            rig.Show(CompanyScreen.Board);
            Assert.That(Field(rig.Log.Last("desk_open"), "prompted"), Is.EqualTo(true));
            rig.At(400);
            rig.Recorder.CueShown("factory");
            rig.At(411);
            rig.Recorder.OpeningVia(DeskVia.Tab);
            rig.Show(CompanyScreen.Design);
            rig.Show(CompanyScreen.Board);
            Assert.That((Field(rig.Log.Last("desk_open"), "prompted"), Field(rig.Log.Last("desk_open"), "via")), Is.EqualTo(((object)false, (object)"tab")));

            // A job card's own button: prompted, whenever.
            rig.At(900);
            rig.Recorder.OpeningVia(DeskVia.JobCard);
            rig.Show(CompanyScreen.Design);
            rig.Show(CompanyScreen.Board);
            Assert.That((Field(rig.Log.Last("desk_open"), "prompted"), Field(rig.Log.Last("desk_open"), "via")), Is.EqualTo(((object)true, (object)"job_card")));

            // The session's end closes the count: first flights offered and watched, and the seconds it lasted.
            rig.Recorder.Offered(1, 1, FlightOfferVia.Start);
            rig.Recorder.Watched(1, 170, true, false);
            rig.Recorder.Offered(4, 2, FlightOfferVia.Stop);
            rig.Recorder.Watched(4, 0, false, true);
            PlaytestEvent watch = rig.Log.Last("watch");
            Assert.That((Field(watch, "first_index"), Field(watch, "choice"), Field(watch, "left_early")), Is.EqualTo(((object)2L, (object)"later", (object)true)));
            rig.At(1000);
            rig.Recorder.Dispose();
            PlaytestEvent end = rig.Log.Events[rig.Log.Events.Count - 1];
            Assert.That(end.Name, Is.EqualTo("session_end"));
            Assert.That((Field(end, "first_flights_offered"), Field(end, "first_flights_watched"), Field(end, "seconds_total"), Field(end, "record_shown")),
                Is.EqualTo(((object)2L, (object)1L, (object)1000.0, (object)false)));
        }
    }
}

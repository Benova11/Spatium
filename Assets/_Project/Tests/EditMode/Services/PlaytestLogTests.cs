using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Spatium.Services.Diagnostics;
using Spatium.Services.Playtest;
using Spatium.Services.Time;

namespace Spatium.Tests.EditMode.Services
{
    /// <summary>
    /// The playtest log on disk (S8 T7): a session of events reads back as valid JSON lines, each with the four things every line
    /// carries and its own fields as they were given; and a disk that fails never throws into the game.
    /// </summary>
    public sealed class PlaytestLogTests
    {
        sealed class Clock : IWallClock
        {
            public DateTime UtcNow => new DateTime(2026, 11, 30, 21, 4, 5, 678, DateTimeKind.Utc);
        }

        sealed class Log : ILogService
        {
            public readonly List<string> Warnings = new List<string>();

            public void Info(string source, string message)
            {
            }

            public void Warning(string source, string message) => Warnings.Add(message);

            public void Error(string source, string message)
            {
            }

            public void Exception(string source, Exception exception)
            {
            }
        }

        string _folder;

        [SetUp]
        public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), "spatium-playtest-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
            else if (File.Exists(_folder))
            {
                File.Delete(_folder);
            }
        }

        /// <summary>A line as JSON, its strings left as they were written (no date is read out of the wall-clock text).</summary>
        static JObject Parse(string line) =>
            JsonConvert.DeserializeObject<JObject>(line, new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });

        static PlaytestEvent Event(string name) => new PlaytestEvent(name, new DateTime(2026, 11, 30, 21, 5, 0, DateTimeKind.Utc), "2031-07-02", "jobs");

        [Test]
        public void A_session_of_events_reads_back_as_json_lines_with_what_every_line_carries_and_its_own_fields()
        {
            var events = new[]
            {
                Event("session_start").With("company", "Saltmarsh \"Launch\"\nCo.").With("seed", "y1-ab12").With("build", "0.8.0+editor"),
                Event("decision_presented").With("decision_id", "job:meridian").With("kind", "sign").With("options", new[] { "take", "decline", "design" }),
                Event("decision_made").With("decision_id", "job:meridian").With("choice", "take").With("seconds", 12.3456).With("options_hovered", 2L).With("pointer_moves", 5L),
                Event("flight_offer").With("flight_id", 3L).With("first", true).With("first_index", 2L).With("owner", "you").With("via", "stop").With("forced", false),
                Event("note").With("text", "why is the back\\slash here — and a tab\there?"),
                Event("session_end").With("game_date", "2031-12-31").With("record_shown", true).With("seconds_total", 1834.0).With("first_flights_offered", 3L)
                    .With("first_flights_watched", 2L),
            };

            string location;
            using (var log = new JsonlPlaytestLog(new PlaytestOptions(true, _folder), new Clock(), new Log()))
            {
                location = log.Location;
                int written = 0;
                foreach (PlaytestEvent e in events)
                {
                    log.Write(e);
                    written++;
                    // Flushed at every line: the file on disk already holds it, whole, while the log is still open.
                    using (var read = new FileStream(location, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var reader = new StreamReader(read))
                    {
                        string soFar = reader.ReadToEnd();
                        Assert.That(soFar, Does.EndWith("}\n"));
                        Assert.That(soFar.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Length, Is.EqualTo(written));
                    }
                }
            }

            Assert.That(Path.GetDirectoryName(location), Is.EqualTo(_folder));
            Assert.That(Path.GetFileName(location), Is.EqualTo("playtest-20261130-210405-678.jsonl"), "one file a session, named by when it began");
            string[] lines = File.ReadAllText(location).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.That(lines.Length, Is.EqualTo(events.Length), "one event a line");
            for (int i = 0; i < lines.Length; i++)
            {
                JObject line = Parse(lines[i]);
                Assert.That((string)line["t_wall"], Is.EqualTo("2026-11-30T21:05:00.000Z"));
                Assert.That((string)line["game_date"], Is.EqualTo("2031-07-02"), "the line's own date, said once (JSON.NET refuses a key said twice)");
                Assert.That((string)line["screen"], Is.EqualTo("jobs"));
                Assert.That((string)line["event"], Is.EqualTo(events[i].Name));
                foreach (KeyValuePair<string, object> field in events[i].Fields)
                {
                    Assert.That(line.ContainsKey(field.Key), Is.True, events[i].Name + "." + field.Key);
                }
            }

            JObject start = Parse(lines[0]), made = Parse(lines[2]), offer = Parse(lines[3]), note = Parse(lines[4]);
            Assert.That((string)start["company"], Is.EqualTo("Saltmarsh \"Launch\"\nCo."), "quotes and line breaks survive");
            Assert.That(((JArray)Parse(lines[1])["options"]).ToObject<string[]>(), Is.EqualTo(new[] { "take", "decline", "design" }));
            Assert.That((double)made["seconds"], Is.EqualTo(12.346).Within(1e-9), "seconds to the millisecond");
            Assert.That(((int)made["options_hovered"], (int)made["pointer_moves"]), Is.EqualTo((2, 5)));
            Assert.That(((bool)offer["first"], (bool)offer["forced"], (int)offer["first_index"]), Is.EqualTo((true, false, 2)));
            Assert.That((string)note["text"], Is.EqualTo("why is the back\\slash here — and a tab\there?"));
        }

        [Test]
        public void A_disk_that_fails_does_not_throw_and_is_said_once()
        {
            // The log's folder cannot be made: a file stands where it should be.
            File.WriteAllText(_folder, "not a folder");
            var faults = new Log();
            using (var log = new JsonlPlaytestLog(new PlaytestOptions(true, _folder), new Clock(), faults))
            {
                Assert.DoesNotThrow(() => log.Write(Event("session_start")));
                Assert.DoesNotThrow(() => log.Write(Event("note").With("text", "still playing")));
            }

            Assert.That(faults.Warnings.Count, Is.EqualTo(1), "said once, then quiet");
            Assert.That(File.ReadAllText(_folder), Is.EqualTo("not a folder"), "and nothing else was touched");
        }
    }
}

using System;
using System.Collections.Generic;

namespace Spatium.Services.Playtest
{
    /// <summary>
    /// One line of the playtest log (year-one UX §11; S8 T7): the four things every line carries — the wall-clock time, the game's date,
    /// the screen that was up, the event's name — and the event's own fields, in the order they were added. Values are plain: text, a
    /// yes/no, a whole number, a number, a list of text. Built by whoever knows the facts; worded as JSON by the log alone.
    /// </summary>
    public sealed class PlaytestEvent
    {
        readonly List<KeyValuePair<string, object>> _fields = new List<KeyValuePair<string, object>>();

        public PlaytestEvent(string name, DateTime wallUtc, string gameDate, string screen)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("An event has a name.", nameof(name));
            Name = name;
            WallUtc = wallUtc;
            GameDate = gameDate ?? string.Empty;
            Screen = screen ?? string.Empty;
        }

        public string Name { get; }
        public DateTime WallUtc { get; }
        public string GameDate { get; }
        public string Screen { get; }

        /// <summary>The event's own fields: each value a <c>string</c>, <c>bool</c>, <c>long</c>, <c>double</c> or a list of strings.</summary>
        public IReadOnlyList<KeyValuePair<string, object>> Fields => _fields;

        public PlaytestEvent With(string key, string value) => Add(key, value ?? string.Empty);

        public PlaytestEvent With(string key, bool value) => Add(key, value);

        public PlaytestEvent With(string key, long value) => Add(key, value);

        public PlaytestEvent With(string key, double value) => Add(key, value);

        public PlaytestEvent With(string key, IReadOnlyList<string> values) => Add(key, values ?? Array.Empty<string>());

        PlaytestEvent Add(string key, object value)
        {
            _fields.Add(new KeyValuePair<string, object>(key, value));
            return this;
        }
    }

    /// <summary>
    /// Where a playtest session's events go (S8 T7). Writing never throws into the game: a log that cannot write goes quiet. Off, it is
    /// <see cref="NullPlaytestLog"/> — its callers never ask which they hold.
    /// </summary>
    public interface IPlaytestLog
    {
        void Write(PlaytestEvent playtestEvent);
    }

    /// <summary>Where this session's log is, for the screen that says so (the Record).</summary>
    public interface IPlaytestLogLocation
    {
        /// <summary>The session's file, absolute; empty when nothing is being logged.</summary>
        string Location { get; }
    }

    /// <summary>The log when playtest logging is off: takes every event and keeps none.</summary>
    public sealed class NullPlaytestLog : IPlaytestLog, IPlaytestLogLocation
    {
        public string Location => string.Empty;

        public void Write(PlaytestEvent playtestEvent)
        {
        }
    }

    /// <summary>Whether and where playtest sessions are logged, decided once at boot (rules §10).</summary>
    public interface IPlaytestOptions
    {
        bool Enabled { get; }

        /// <summary>The folder the session files go in (absolute): <c>playtest/</c> under the game's own data folder.</summary>
        string Directory { get; }
    }

    /// <inheritdoc cref="IPlaytestOptions"/>
    /// <remarks>Plain values: the composition root reads the environment once (<see cref="PlaytestLogPolicy"/>) and builds this.</remarks>
    public sealed class PlaytestOptions : IPlaytestOptions
    {
        public PlaytestOptions(bool enabled, string directory)
        {
            Enabled = enabled;
            Directory = directory ?? string.Empty;
        }

        public bool Enabled { get; }
        public string Directory { get; }
    }

    /// <summary>
    /// When a session is logged: always in the prototype, unless the test runner owns the player or <c>SPATIUM_PLAYTEST_LOG=0</c>. A pure
    /// function over the raw facts.
    /// </summary>
    public static class PlaytestLogPolicy
    {
        /// <summary>The environment variable that turns the log off when set to <c>0</c> (or <c>false</c>).</summary>
        public const string EnvironmentVariable = "SPATIUM_PLAYTEST_LOG";

        public static bool IsEnabled(bool automatedTestSession, string environmentValue)
        {
            string value = environmentValue?.Trim();
            return !automatedTestSession && value != "0" && !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
        }
    }
}

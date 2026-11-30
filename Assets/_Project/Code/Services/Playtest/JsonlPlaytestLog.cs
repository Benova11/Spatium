using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Spatium.Services.Diagnostics;
using Spatium.Services.Time;

namespace Spatium.Services.Playtest
{
    /// <summary>
    /// Words a <see cref="PlaytestEvent"/> as one line of JSON: <c>t_wall</c>, <c>game_date</c>, <c>screen</c>, <c>event</c>, then the
    /// event's own fields in their order. A pure function; the one place the log's format lives.
    /// </summary>
    public static class PlaytestJson
    {
        public const string WallKey = "t_wall", DateKey = "game_date", ScreenKey = "screen", EventKey = "event";

        public static string Line(PlaytestEvent e)
        {
            var text = new StringBuilder(160);
            text.Append('{');
            Key(text, WallKey).Append('"').Append(e.WallUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)).Append('"');
            Text(Key(text.Append(','), DateKey), e.GameDate);
            Text(Key(text.Append(','), ScreenKey), e.Screen);
            Text(Key(text.Append(','), EventKey), e.Name);
            foreach (KeyValuePair<string, object> field in e.Fields)
            {
                // A line says each thing once: the four it always carries are its own, never an event's field over them.
                if (field.Key != WallKey && field.Key != DateKey && field.Key != ScreenKey && field.Key != EventKey)
                {
                    Value(Key(text.Append(','), field.Key), field.Value);
                }
            }

            return text.Append('}').ToString();
        }

        static StringBuilder Key(StringBuilder text, string key) => Text(text, key).Append(':');

        static void Value(StringBuilder text, object value)
        {
            switch (value)
            {
                case string s:
                    Text(text, s);
                    break;
                case bool b:
                    text.Append(b ? "true" : "false");
                    break;
                case long l:
                    text.Append(l.ToString(CultureInfo.InvariantCulture));
                    break;
                case double d:
                    // JSON has no word for a number that is not one.
                    text.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : Math.Round(d, 3).ToString("0.###", CultureInfo.InvariantCulture));
                    break;
                case IReadOnlyList<string> list:
                    text.Append('[');
                    for (int i = 0; i < list.Count; i++)
                    {
                        Text(i > 0 ? text.Append(',') : text, list[i]);
                    }

                    text.Append(']');
                    break;
                default:
                    text.Append("null");
                    break;
            }
        }

        static StringBuilder Text(StringBuilder text, string value)
        {
            text.Append('"');
            foreach (char c in value ?? string.Empty)
            {
                switch (c)
                {
                    case '"':
                        text.Append("\\\"");
                        break;
                    case '\\':
                        text.Append("\\\\");
                        break;
                    case '\n':
                        text.Append("\\n");
                        break;
                    case '\r':
                        text.Append("\\r");
                        break;
                    case '\t':
                        text.Append("\\t");
                        break;
                    default:
                        if (c < ' ')
                        {
                            text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            text.Append(c);
                        }

                        break;
                }
            }

            return text.Append('"');
        }
    }

    /// <summary>
    /// The playtest log on disk (S8 T7): one <c>.jsonl</c> file a session, named by the time it began, one event a line, flushed at
    /// every line so a crash loses nothing written. The file is opened at the first event. Any failure of the disk — the folder cannot
    /// be made, the file cannot be opened or written — is said once in the game's own log and the session goes unlogged from there:
    /// nothing is ever thrown into the game. Main thread.
    /// </summary>
    public sealed class JsonlPlaytestLog : IPlaytestLog, IPlaytestLogLocation, IDisposable
    {
        public const string Extension = ".jsonl";

        static readonly Encoding Utf8 = new UTF8Encoding(false);

        readonly string _directory;
        readonly ILogService _log;
        FileStream _stream;
        bool _failed;

        public JsonlPlaytestLog(IPlaytestOptions options, IWallClock clock, ILogService log)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _directory = options.Directory;
            Location = Path.Combine(_directory, "playtest-" + clock.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + Extension);
        }

        public string Location { get; }

        public void Write(PlaytestEvent playtestEvent)
        {
            if (_failed || playtestEvent == null)
            {
                return;
            }

            try
            {
                if (_stream == null)
                {
                    Directory.CreateDirectory(_directory);
                    _stream = new FileStream(Location, FileMode.Append, FileAccess.Write, FileShare.Read);
                }

                byte[] bytes = Utf8.GetBytes(PlaytestJson.Line(playtestEvent) + "\n");
                _stream.Write(bytes, 0, bytes.Length);
                _stream.Flush();
            }
            catch (Exception exception)
            {
                // Whatever the disk did, the game goes on: said once, then quiet.
                _failed = true;
                Close();
                _log.Warning(nameof(JsonlPlaytestLog), "The playtest log cannot be written; this session goes unlogged from here. " + exception.GetType().Name);
            }
        }

        public void Dispose() => Close();

        void Close()
        {
            try
            {
                _stream?.Dispose();
            }
            catch (Exception)
            {
                // Closing a file that already failed: nothing more to do.
            }

            _stream = null;
        }
    }
}

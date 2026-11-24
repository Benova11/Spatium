using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using Spatium.Services.Diagnostics;

namespace Spatium.Diagnostics.Smoke
{
    /// <summary>
    /// The smoke report as it stood at a step boundary (S6 fix-batch gate-4 S3): built on the main thread and immutable, so the watchdog's
    /// timer thread can write it with its own reason while the main thread goes on appending steps and frame times.
    /// </summary>
    public sealed class SmokeReportSnapshot
    {
        readonly string _scenario;
        readonly string _body;

        /// <param name="scenario">The scenario's name.</param>
        /// <param name="body">The report's members after <c>failure</c>, each led by a comma (JSON).</param>
        public SmokeReportSnapshot(string scenario, string body)
        {
            _scenario = scenario;
            _body = body;
        }

        /// <summary>The report's JSON for <paramref name="failure"/> (null: a pass).</summary>
        public string Compose(string failure) =>
            new StringBuilder("{\"scenario\":").Append(Quote(_scenario))
                .Append(",\"passed\":").Append(failure == null ? "true" : "false")
                .Append(",\"failure\":").Append(failure == null ? "null" : Quote(failure))
                .Append(_body).Append('}').ToString();

        /// <summary><paramref name="text"/> as a JSON string (the report's one escaping rule).</summary>
        public static string Quote(string text)
        {
            var escaped = new StringBuilder("\"");
            foreach (char c in text ?? string.Empty)
            {
                if (c == '"' || c == '\\')
                {
                    escaped.Append('\\').Append(c);
                }
                else if (c < ' ')
                {
                    escaped.Append("\\u").Append(((int)c).ToString("x4"));
                }
                else
                {
                    escaped.Append(c);
                }
            }

            return escaped.Append('"').ToString();
        }
    }

    /// <summary>
    /// Keeps the smoke flight from hanging silently: a heartbeat every 10 s (frames, step, scene, sim time) from its own thread, so it logs
    /// even when no frame ticks; when frames stop for a minute or the run outlives its limit, it writes <c>smoke.json</c> — the last report
    /// the main thread published, with the reason — and ends the process with exit code 3.
    /// </summary>
    public interface ISmokeWatchdog : IDisposable
    {
        /// <summary>Starts the heartbeat with the report as it stands (<paramref name="report"/>; main thread).</summary>
        void Start(SmokeReportSnapshot report);

        /// <summary>The report as it stands at a step boundary (main thread): what a stall or the run limit writes.</summary>
        void Publish(SmokeReportSnapshot report);

        /// <summary>A frame ticked (main thread): <paramref name="simTime"/> is the flight's time, NaN outside a flight.</summary>
        void Frame(double simTime);

        /// <summary>The step the flight is in or waiting on now.</summary>
        void Enter(string step);
    }

    /// <inheritdoc cref="ISmokeWatchdog"/>
    public sealed class SmokeWatchdog : ISmokeWatchdog
    {
        const int HeartbeatMilliseconds = 10000;
        const double StallSeconds = 60;
        const double RunLimitSeconds = 1800;
        const int StalledExitCode = 3;

        readonly ISmokeOutput _output;
        readonly ISmokeScenes _scenes;
        readonly ILogService _log;
        readonly Stopwatch _clock = new Stopwatch();
        Timer _timer;
        SmokeReportSnapshot _report;
        long _frames;
        long _framesAtLastBeat = -1;
        double _lastAdvance;
        long _simTimeBits = BitConverter.DoubleToInt64Bits(double.NaN);
        volatile string _step = "boot";
        int _fired;

        public SmokeWatchdog(ISmokeOutput output, ISmokeScenes scenes, ILogService log)
        {
            _output = output;
            _scenes = scenes;
            _log = log;
        }

        public void Start(SmokeReportSnapshot report)
        {
            Publish(report);
            _clock.Start();
            _timer = new Timer(_ => Beat(), null, HeartbeatMilliseconds, HeartbeatMilliseconds);
        }

        public void Publish(SmokeReportSnapshot report) => Volatile.Write(ref _report, report);

        public void Frame(double simTime)
        {
            Interlocked.Increment(ref _frames);
            Interlocked.Exchange(ref _simTimeBits, BitConverter.DoubleToInt64Bits(simTime));
        }

        public void Enter(string step) => _step = step;

        public void Dispose()
        {
            _timer?.Dispose();
            _timer = null;
        }

        void Beat()
        {
            double now = _clock.Elapsed.TotalSeconds;
            long frames = Interlocked.Read(ref _frames);
            if (frames != _framesAtLastBeat)
            {
                _framesAtLastBeat = frames;
                _lastAdvance = now;
            }

            string scene = _scenes.TryGetSandbox(out _) ? "flight" : _scenes.TryGetEntry(out _) ? "entry" : "none";
            double sim = BitConverter.Int64BitsToDouble(Interlocked.Read(ref _simTimeBits));
            _log.Info(nameof(SmokeWatchdog), string.Format(CultureInfo.InvariantCulture,
                "SMOKE: heartbeat wall {0:F0} s, frames {1}, step '{2}', scene {3}, sim {4:F1} s", now, frames, _step, scene, sim));
            if (now - _lastAdvance > StallSeconds)
            {
                Abort($"no frame for {(now - _lastAdvance).ToString("F0", CultureInfo.InvariantCulture)} s (after {frames} frames) in '{_step}'");
            }
            else if (now > RunLimitSeconds)
            {
                Abort($"the run passed its {RunLimitSeconds.ToString("F0", CultureInfo.InvariantCulture)} s limit in '{_step}'");
            }
        }

        void Abort(string reason)
        {
            if (Interlocked.Exchange(ref _fired, 1) == 1)
            {
                return;
            }

            _log.Error(nameof(SmokeWatchdog), "SMOKE: FAIL " + reason);
            try
            {
                // The main thread's last published snapshot (immutable: nothing it appends now can tear it; it may be a step behind).
                _output.WriteReport(Volatile.Read(ref _report).Compose(reason));
            }
            finally
            {
                // Environment.Exit waits for the player's shutdown on the main thread — the very thread that is stuck (S6 T7: a windowed
                // Metal player that cannot present). End the process at once instead.
                try
                {
                    ExitNow(StalledExitCode);
                }
                catch (Exception)
                {
                    Process.GetCurrentProcess().Kill();
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("__Internal", EntryPoint = "_exit")]
        static extern void ExitNow(int code);
    }
}

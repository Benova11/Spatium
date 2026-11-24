using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using Spatium.Services.Diagnostics;

namespace Spatium.Diagnostics.Smoke
{
    /// <summary>
    /// Keeps the smoke flight from hanging silently: a heartbeat every 10 s (frames, step, scene, sim time) from its own thread, so it logs
    /// even when no frame ticks; when frames stop for a minute or the run outlives its limit, it writes <c>smoke.json</c> with the step it was
    /// in and ends the process with exit code 3.
    /// </summary>
    public interface ISmokeWatchdog : IDisposable
    {
        /// <summary>Starts the heartbeat; <paramref name="report"/> builds the report for a failure reason.</summary>
        void Start(Func<string, string> report);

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
        Func<string, string> _report;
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

        public void Start(Func<string, string> report)
        {
            _report = report;
            _clock.Start();
            _timer = new Timer(_ => Beat(), null, HeartbeatMilliseconds, HeartbeatMilliseconds);
        }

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
                _output.WriteReport(_report(reason));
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

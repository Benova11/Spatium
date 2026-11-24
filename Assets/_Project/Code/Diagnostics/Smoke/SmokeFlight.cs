using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Flight;
using Spatium.Core.Vehicles;
using Spatium.Meta.Saves;
using Spatium.Services.Diagnostics;
using Spatium.Services.Runtime;
using Spatium.Services.Time;
using VContainer.Unity;

namespace Spatium.Diagnostics.Smoke
{
    /// <summary>
    /// The player smoke flight (<c>-smoke flight</c>, S6 T7): proves in a built player that the game starts, flies, saves and loads. It drives
    /// the game only through the command interfaces the UI and keys use — the entry screen's mission, <c>;</c> to the window, <c>G</c> (the
    /// ascent program) to orbit, F5, warp on, F9 twice, EXIT, CONTINUE — and quits with exit code 0, or 1 with a one-line reason. It writes
    /// screenshots and <c>smoke.json</c> (steps reached, sim time, state hashes, frame cost over the unwarped stretches) to the output folder.
    /// </summary>
    public sealed class SmokeFlight : IAsyncStartable
    {
        public const string FlightScenario = "flight";

        // Wall-clock bounds, s: a step that takes longer has hung.
        const double SceneTimeout = 240;
        const double WarpTimeout = 600;
        const double LiftOffTimeout = 90;
        const double AscentTimeout = 1500;
        const double SaveTimeout = 60;

        // The unwarped stretches the frame cost is measured over, s of wall clock.
        const double PadStretch = 10;
        const double AscentStretch = 30;
        const double OrbitStretch = 10;

        // Warp while the ascent program flies after the measured stretch (the atmosphere's physics-warp limit) and for the fly-on after F5.
        const double AscentWarp = 4;
        const double FlyOnWarp = 10;
        const double FlyOnSeconds = 3;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        readonly ISmokeOptions _options;
        readonly ISmokeScenes _scenes;
        readonly ITimeProvider _time;
        readonly ISmokeOutput _output;
        readonly IApplicationLifetime _application;
        readonly ILogService _log;
        readonly ISmokeWatchdog _watchdog;

        readonly StringBuilder _steps = new StringBuilder();
        readonly List<FrameTimes> _stretches = new List<FrameTimes>();
        readonly List<string> _problems = new List<string>();
        FrameTimes _recording;
        string _lastStep = "boot";
        double _simTime = double.NaN;
        ulong _hashAtSave;
        ulong _hashFlownOn;
        ulong _hashAfterLoad;
        double _timeAtSave = double.NaN;
        double _timeAfterLoad = double.NaN;
        double _timeAtExit = double.NaN;
        double _timeContinued = double.NaN;
        string _orbit = string.Empty;
        string _display = "null";

        public SmokeFlight(ISmokeOptions options, ISmokeScenes scenes, ITimeProvider time, ISmokeOutput output, IApplicationLifetime application, ILogService log,
            ISmokeWatchdog watchdog)
        {
            _watchdog = watchdog;
            _options = options;
            _scenes = scenes;
            _time = time;
            _output = output;
            _application = application;
            _log = log;
        }

        public async UniTask StartAsync(CancellationToken cancellation)
        {
            if (!_options.Requested)
            {
                return;
            }

            _log.Info(nameof(SmokeFlight), $"SMOKE: '{_options.Scenario}' starting; output {_options.OutputDirectory}");
            string failure = null;
            _display = _output.DisplayJson();
            _watchdog.Start(Report);
            try
            {
                if (_options.Scenario != FlightScenario)
                {
                    throw new SmokeFailure($"unknown smoke '{_options.Scenario}' (known: {FlightScenario})");
                }

                await Fly(cancellation);
                if (_problems.Count > 0)
                {
                    failure = string.Join("; ", _problems);
                }
            }
            catch (SmokeFailure smoke)
            {
                failure = smoke.Message;
            }
            catch (Exception exception) when (!(exception is OperationCanceledException))
            {
                _log.Exception(nameof(SmokeFlight), exception);
                failure = $"{exception.GetType().Name} at '{_lastStep}': {exception.Message}";
            }

            _watchdog.Dispose();
            _output.SetFrameCap(true);
            _display = _output.DisplayJson();
            _output.WriteReport(Report(failure));
            _log.Info(nameof(SmokeFlight), failure == null ? "SMOKE: PASS" : "SMOKE: FAIL " + failure);
            // Let the last screenshot reach the disk.
            await UniTask.DelayFrame(3, cancellationToken: cancellation);
            if (failure == null)
            {
                _application.Quit();
            }
            else
            {
                _output.Fail(1);
            }
        }

        async UniTask Fly(CancellationToken ct)
        {
            // The entry screen.
            EntrySmokeHandle entry = await Entry(ct);
            Reached("entry_screen", double.NaN);
            await For(2, ct);
            _output.Screenshot("01_entry");
            if (entry.Continue.ContinueSlot != null)
            {
                _problems.Add("the entry screen offered CONTINUE in a fresh save root");
            }

            // The default mission on the pad: the entry screen's primary button.
            entry.Commands.FlyMission();
            SandboxSmokeHandle pad = await Sandbox(ct);
            Reached("pad", pad.Readouts.Universe.Time);
            await For(3, ct);
            if (!pad.Readouts.Pad.OnPad || !pad.Readouts.Pad.HasWindow)
            {
                throw new SmokeFailure($"pad: on the pad {pad.Readouts.Pad.OnPad}, launch window {pad.Readouts.Pad.HasWindow}");
            }

            _output.Screenshot("02_pad");
            await Stretch("pad", PadStretch, pad, ct);

            // ; — warp to the launch window.
            double before = pad.Readouts.Pad.TimeToWindow;
            if (!pad.Controls.WarpToEvent.Engage())
            {
                throw new SmokeFailure("the warp to the launch window was refused");
            }

            await Until(() => !pad.Controls.WarpToEvent.IsActive, WarpTimeout, "the warp to the window", ct);
            Reached($"at_window ({F(before)} s to the window before, {F(pad.Readouts.Pad.TimeToWindow)} s after)", pad.Readouts.Universe.Time);
            await For(1, ct);
            _output.Screenshot("03_at_window");

            // G — the ascent program: ignition, lift-off, the first stretch of the climb unwarped.
            pad.Controls.Autopilot.EngageAscent();
            Reached("ignition", pad.Readouts.Universe.Time);
            FrameTimes ascent = Record("ascent");
            double engaged = _time.RealtimeSinceStartup;
            await Until(() => SituationOf(pad) == Situation.Flying, LiftOffTimeout, "lift-off", ct);
            Reached("liftoff", pad.Readouts.Universe.Time);
            await For(Math.Max(0, AscentStretch * 0.5 - (_time.RealtimeSinceStartup - engaged)), ct);
            _output.Screenshot("04_climb");
            await For(Math.Max(0, AscentStretch - (_time.RealtimeSinceStartup - engaged)), ct);
            Stop(ascent);

            // To orbit at the atmosphere's warp.
            pad.Controls.Warp.SetRate(AscentWarp);
            await Until(() => pad.Controls.Autopilot.AscentCompleted || Failed(pad.Controls.Autopilot.Outcome), AscentTimeout, "the ascent to orbit", ct);
            pad.Controls.Warp.SetRate(1);
            if (!pad.Controls.Autopilot.AscentCompleted)
            {
                throw new SmokeFailure($"the ascent program ended {pad.Controls.Autopilot.Outcome}");
            }

            _orbit = Orbit(pad);
            Reached("orbit " + _orbit, pad.Readouts.Universe.Time);
            await For(2, ct);
            _output.Screenshot("05_orbit");
            await Stretch("orbit", OrbitStretch, pad, ct);

            // F5.
            string flight = pad.Saves.Flight.FlightId;
            pad.Controls.SaveKeys.PressQuicksave();
            _hashAtSave = pad.Readouts.StateHash();
            _timeAtSave = pad.Readouts.Universe.Time;
            SaveEntry quick = null;
            await Until(() => TryQuicksave(pad, flight, _timeAtSave, out quick), SaveTimeout, "the quicksave on disk", ct);
            Reached($"quicksave {quick.SlotId} hash {_hashAtSave:X16}", _timeAtSave);

            // Fly on.
            pad.Controls.Warp.SetRate(FlyOnWarp);
            await For(FlyOnSeconds, ct);
            pad.Controls.Warp.SetRate(1);
            await Frame(ct);
            _hashFlownOn = pad.Readouts.StateHash();
            Reached($"flown_on hash {_hashFlownOn:X16}", pad.Readouts.Universe.Time);
            if (!(pad.Readouts.Universe.Time > _timeAtSave))
            {
                throw new SmokeFailure("the flight did not move on after the quicksave");
            }

            // F9 twice: arm, load.
            int loads = pad.Saves.Loader.LoadCount;
            pad.Controls.SaveKeys.PressQuickload();
            await Frame(ct);
            pad.Controls.SaveKeys.PressQuickload();
            await Until(() => pad.Saves.Loader.LoadCount > loads, SaveTimeout, "the quickload", ct);
            _hashAfterLoad = pad.Readouts.StateHash();
            _timeAfterLoad = pad.Readouts.Universe.Time;
            FlightLoadResult loaded = pad.Saves.Loader.LastLoaded;
            Reached($"quickloaded {loaded.Entry?.SlotId} hash {_hashAfterLoad:X16}", _timeAfterLoad);
            if (!loaded.Succeeded || loaded.Entry?.SlotId != quick.SlotId)
            {
                _problems.Add($"the quickload loaded '{loaded.Entry?.SlotId}' ({loaded.Failure}), not the quicksave '{quick.SlotId}'");
            }

            if (_hashAfterLoad != _hashAtSave)
            {
                _problems.Add($"state hash after load {_hashAfterLoad:X16} != at save {_hashAtSave:X16} (t {F(_timeAfterLoad)} vs {F(_timeAtSave)})");
            }

            await For(1, ct);
            _output.Screenshot("06_loaded");

            // EXIT: the leaving autosave, then the entry screen with CONTINUE.
            _timeAtExit = pad.Readouts.Universe.Time;
            pad.Controls.Menu.ExitFlight();
            await Until(() => !_scenes.TryGetSandbox(out _), SceneTimeout, "leaving the flight", ct);
            entry = await Entry(ct);
            await Until(() => entry.Continue.ContinueSlot != null, SaveTimeout, "CONTINUE on the entry screen", ct);
            string slot = entry.Continue.ContinueSlot;
            Reached("entry_continue " + slot, double.NaN);
            await For(1, ct);
            _output.Screenshot("07_entry_continue");

            // CONTINUE.
            if (!await entry.Commands.ResumeAsync(slot))
            {
                throw new SmokeFailure($"CONTINUE ({slot}) did not enter the flight");
            }

            SandboxSmokeHandle resumed = await Sandbox(ct);
            _timeContinued = resumed.Readouts.Universe.Time;
            Reached($"continued ({F(_timeContinued - _timeAtExit)} s from the exit)", _timeContinued);
            if (Math.Abs(_timeContinued - _timeAtExit) > 1.0)
            {
                _problems.Add($"CONTINUE resumed at t {F(_timeContinued)}, the exit was at t {F(_timeAtExit)}");
            }

            await For(2, ct);
            _output.Screenshot("08_continued");
            Reached("quit", resumed.Readouts.Universe.Time);
        }

        static bool Failed(ProgramOutcome outcome) => outcome != ProgramOutcome.None && outcome != ProgramOutcome.Completed;

        static Situation SituationOf(SandboxSmokeHandle sandbox) =>
            sandbox.Readouts.Universe.TryGetActiveVehicle(out IVehicleReader vehicle) ? vehicle.Situation : Situation.Destroyed;

        static string Orbit(SandboxSmokeHandle sandbox)
        {
            if (!sandbox.Readouts.Universe.TryGetActiveVehicle(out IVehicleReader vehicle) || !sandbox.Readouts.Orbits.TryGet(vehicle.Id, out OrbitReadout orbit))
            {
                return "unknown";
            }

            return $"{(orbit.Orbit.ApoapsisAltitude / 1000).ToString("F1", Inv)} x {(orbit.Orbit.PeriapsisAltitude / 1000).ToString("F1", Inv)} km";
        }

        static bool TryQuicksave(SandboxSmokeHandle sandbox, string flight, double time, out SaveEntry quick)
        {
            IReadOnlyList<SaveEntry> entries = sandbox.Saves.Catalogue.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                SaveEntry entry = entries[i];
                if (entry.Kind == SaveSlotKind.Quick && entry.FlightId == flight && entry.Summary.SimulationTime == time)
                {
                    quick = entry;
                    return true;
                }
            }

            quick = null;
            return false;
        }

        async UniTask<EntrySmokeHandle> Entry(CancellationToken ct)
        {
            EntrySmokeHandle entry = null;
            await Until(() => _scenes.TryGetEntry(out entry), SceneTimeout, "the entry screen", ct);
            return entry;
        }

        async UniTask<SandboxSmokeHandle> Sandbox(CancellationToken ct)
        {
            SandboxSmokeHandle sandbox = null;
            await Until(() => _scenes.TryGetSandbox(out sandbox) && sandbox.Readouts.Gate.IsOpen, SceneTimeout, "the flight session", ct);
            return sandbox;
        }

        /// <summary>Holds at ×1 for <paramref name="seconds"/> of wall clock, recording each frame's time as the stretch <paramref name="name"/>.</summary>
        async UniTask Stretch(string name, double seconds, SandboxSmokeHandle sandbox, CancellationToken ct)
        {
            sandbox.Controls.Warp.SetRate(1);
            FrameTimes stretch = Record(name);
            await For(seconds, ct);
            Stop(stretch);
        }

        /// <summary>Starts a measured stretch, with v-sync off so the frame cost is the frame's own, not the display's refresh.</summary>
        FrameTimes Record(string name)
        {
            _output.SetFrameCap(false);
            _display = _output.DisplayJson();
            _watchdog.Enter("measuring " + name);
            _recording = new FrameTimes(name);
            _stretches.Add(_recording);
            return _recording;
        }

        void Stop(FrameTimes stretch)
        {
            if (_recording == stretch)
            {
                _recording = null;
                _output.SetFrameCap(true);
            }
        }

        async UniTask For(double seconds, CancellationToken ct)
        {
            double start = _time.RealtimeSinceStartup;
            while (_time.RealtimeSinceStartup - start < seconds)
            {
                await Frame(ct);
            }
        }

        async UniTask Until(Func<bool> done, double timeout, string what, CancellationToken ct)
        {
            double start = _time.RealtimeSinceStartup;
            _watchdog.Enter("waiting for " + what);
            _log.Info(nameof(SmokeFlight), $"SMOKE: step '{what}' begin (timeout {timeout.ToString("F0", Inv)} s)");
            while (!done())
            {
                if (_time.RealtimeSinceStartup - start > timeout)
                {
                    throw new SmokeFailure($"{what}: not within {timeout.ToString("F0", Inv)} s (after '{_lastStep}')");
                }

                await Frame(ct);
            }

            _log.Info(nameof(SmokeFlight), $"SMOKE: step '{what}' end after {(_time.RealtimeSinceStartup - start).ToString("F1", Inv)} s");
        }

        async UniTask Frame(CancellationToken ct)
        {
            await UniTask.NextFrame(ct);
            _recording?.Add(_time.UnscaledDeltaTime);
            _watchdog.Frame(_scenes.TryGetSandbox(out SandboxSmokeHandle sandbox) ? sandbox.Readouts.Universe.Time : double.NaN);
        }

        void Reached(string step, double simTime)
        {
            _lastStep = step;
            _watchdog.Enter(step);
            if (!double.IsNaN(simTime))
            {
                _simTime = simTime;
            }

            if (_steps.Length > 0)
            {
                _steps.Append(',');
            }

            _steps.Append("{\"step\":").Append(Json(step)).Append(",\"wall_s\":").Append(_time.RealtimeSinceStartup.ToString("F2", Inv))
                .Append(",\"sim_s\":").Append(Number(simTime)).Append('}');
            _log.Info(nameof(SmokeFlight), $"SMOKE: step {step} (wall {_time.RealtimeSinceStartup.ToString("F1", Inv)} s, sim {F(simTime)} s)");
        }

        string Report(string failure)
        {
            var json = new StringBuilder();
            json.Append("{\"scenario\":").Append(Json(_options.Scenario))
                .Append(",\"passed\":").Append(failure == null ? "true" : "false")
                .Append(",\"failure\":").Append(failure == null ? "null" : Json(failure))
                .Append(",\"last_step\":").Append(Json(_lastStep))
                .Append(",\"sim_time_s\":").Append(Number(_simTime))
                .Append(",\"orbit\":").Append(Json(_orbit))
                .Append(",\"hash_at_save\":\"").Append(_hashAtSave.ToString("X16")).Append('"')
                .Append(",\"hash_flown_on\":\"").Append(_hashFlownOn.ToString("X16")).Append('"')
                .Append(",\"hash_after_load\":\"").Append(_hashAfterLoad.ToString("X16")).Append('"')
                .Append(",\"hash_match\":").Append(_hashAtSave != 0 && _hashAtSave == _hashAfterLoad ? "true" : "false")
                .Append(",\"time_at_save_s\":").Append(Number(_timeAtSave))
                .Append(",\"time_after_load_s\":").Append(Number(_timeAfterLoad))
                .Append(",\"time_at_exit_s\":").Append(Number(_timeAtExit))
                .Append(",\"time_continued_s\":").Append(Number(_timeContinued))
                .Append(",\"display\":").Append(_display)
                .Append(",\"vsync_off_in_stretches\":true")
                .Append(",\"steps\":[").Append(_steps).Append("],\"frames\":{");
            for (int i = 0; i < _stretches.Count; i++)
            {
                FrameStats stats = _stretches[i].Stats();
                json.Append(i > 0 ? "," : string.Empty).Append(Json(_stretches[i].Name)).Append(":{\"frames\":").Append(stats.Frames)
                    .Append(",\"mean_ms\":").Append(Number(stats.Mean)).Append(",\"p95_ms\":").Append(Number(stats.P95))
                    .Append(",\"p99_ms\":").Append(Number(stats.P99)).Append(",\"max_ms\":").Append(Number(stats.Max)).Append('}');
            }

            return json.Append("}}").ToString();
        }

        static string F(double value) => value.ToString("F3", Inv);

        static string Number(double value) => double.IsNaN(value) || double.IsInfinity(value) ? "null" : value.ToString("R", Inv);

        static string Json(string text)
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

        sealed class SmokeFailure : Exception
        {
            public SmokeFailure(string message) : base(message)
            {
            }
        }
    }
}

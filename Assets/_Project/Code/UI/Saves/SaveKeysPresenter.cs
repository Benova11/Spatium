using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.Meta.Saves;
using Spatium.Services.Input;
using Spatium.UI.Hud;

namespace Spatium.UI.Saves
{
    /// <summary>The quick keys as commands (the keys' presenter and scripted runs press them the same way).</summary>
    public interface IQuickSaveKeys
    {
        /// <summary><c>F5</c>: a quicksave.</summary>
        void PressQuicksave();

        /// <summary><c>F9</c>: the first press arms (2 s), the second loads the newest save of this flight; under a lost panel one press loads.</summary>
        void PressQuickload();

        /// <summary>True while an <c>F9</c> press waits for its second.</summary>
        bool QuickloadArmed { get; }
    }

    /// <summary>
    /// <c>F5</c> and <c>F9</c> (living-vehicle UX §11.2; S6 T6b) through the gated keys (a modal layer or a typing field takes them):
    /// <c>F5</c> quicksaves — the indicator says it was saved, a refusal says why on the alert line; <c>F9</c> takes two presses (producer's
    /// decision: no single key ends a flight) — the first arms it with the caution <c>F9 again to load quicksave (T+ 3d 01:49) - 14m of
    /// flight since</c> for <see cref="Window"/> of real time, then lapses; under the vehicle-lost or crew-lost panel one press loads. A load
    /// that fails opens the load screen on the save with the failure in §11.4's words.
    /// </summary>
    public sealed class SaveKeysPresenter : IQuickSaveKeys, IFramePresenter, IDisposable
    {
        /// <summary>How long an <c>F9</c> press waits for the second, real seconds (UX §11.2: 2 s, the gate-B1 pattern).</summary>
        public const double Window = 2.0;

        readonly ISessionInput _input;
        readonly SaveServices _saves;
        readonly IAlertSink _alerts;
        readonly SaveKeysSources _sources;
        readonly CancellationTokenSource _life = new CancellationTokenSource();
        SaveEntry _armed;
        string _armedName = string.Empty;
        double _armedLeft;
        bool _busy;

        public SaveKeysPresenter(ISessionInput input, SaveServices saves, IAlertSink alerts, SaveKeysSources sources)
        {
            _input = input;
            _saves = saves;
            _alerts = alerts;
            _sources = sources;
        }

        public bool QuickloadArmed => _armed != null;

        public void Present(float frameSeconds)
        {
            SessionInputFrame keys = _input.Read();
            if (keys.Quicksave)
            {
                PressQuicksave();
            }

            if (keys.Quickload)
            {
                PressQuickload();
            }

            if (_armed != null)
            {
                _armedLeft -= frameSeconds;
                if (_armedLeft <= 0)
                {
                    _armed = null;
                }
            }

            double since = _armed != null ? SaveEntryWords.Since(_armed, _sources.Universe.Time) : double.NaN;
            _alerts.Hold(AlertKind.QuickloadArmed, AlertLevel.Caution, _armed != null, _armedName, _armed?.MissionElapsed ?? double.NaN, since);
        }

        public void PressQuicksave()
        {
            if (!_busy)
            {
                Quicksave().Forget();
            }
        }

        public void PressQuickload()
        {
            if (_busy)
            {
                return;
            }

            bool lost = _sources.Hud.VehicleLost || _sources.CrewLost.Shown;
            if (_armed != null || lost)
            {
                SaveEntry entry = _armed;
                _armed = null;
                if (entry != null || _saves.Catalogue.TryGetNewest(_saves.Flight.FlightId, out entry))
                {
                    Load(entry).Forget();
                }

                return;
            }

            if (!_saves.Catalogue.TryGetNewest(_saves.Flight.FlightId, out SaveEntry newest))
            {
                _alerts.Raise(AlertKind.QuickloadNone, AlertLevel.Advisory, string.Empty, string.Empty, double.NaN, double.NaN, 0);
                return;
            }

            _armed = newest;
            _armedName = _sources.Words.Name(newest);
            _armedLeft = Window;
        }

        public void Dispose()
        {
            _life.Cancel();
            _life.Dispose();
        }

        async UniTaskVoid Quicksave()
        {
            _busy = true;
            FlightSaveResult result;
            try
            {
                result = await _saves.Saver.QuicksaveAsync(_life.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _busy = false;
            }

            if (!result.Succeeded)
            {
                _alerts.Raise(AlertKind.SaveRefused, AlertLevel.Caution, string.Empty, string.Empty, double.NaN, double.NaN, (int)result.Refusal);
            }
        }

        async UniTaskVoid Load(SaveEntry entry)
        {
            _busy = true;
            FlightLoadResult result;
            try
            {
                result = await _saves.Loader.LoadAsync(entry.SlotId, ContentPolicy.RefuseChanged, _life.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _busy = false;
            }

            if (!result.Succeeded)
            {
                _sources.Menu.Open();
                _sources.Screens.ShowLoadFailure(entry, result);
            }
        }
    }

    /// <summary>The quick keys' read models and screens, as one dependency.</summary>
    public sealed class SaveKeysSources
    {
        public SaveKeysSources(IFlightHudModel hud, Spatium.Gameplay.Hud.ICrewLostModel crewLost, SaveEntryWords words, IFlightMenu menu, ISaveScreens screens,
            Spatium.Core.Simulation.IUniverseReader universe)
        {
            Universe = universe;
            Hud = hud;
            CrewLost = crewLost;
            Words = words;
            Menu = menu;
            Screens = screens;
        }

        public IFlightHudModel Hud { get; }
        public Spatium.Gameplay.Hud.ICrewLostModel CrewLost { get; }
        public SaveEntryWords Words { get; }
        public IFlightMenu Menu { get; }
        public ISaveScreens Screens { get; }

        /// <summary>The simulation's time (the flight since the save, whether or not the mission clock runs).</summary>
        public Spatium.Core.Simulation.IUniverseReader Universe { get; }
    }
}

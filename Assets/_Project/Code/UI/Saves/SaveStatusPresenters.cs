using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Session;
using Spatium.Meta.Saves;
using Spatium.UI.Hud;

namespace Spatium.UI.Saves
{
    /// <summary>
    /// The save indicator (living-vehicle UX §11.2; S6 T6b): a caption at the right of the UTC line — <c>SAVING</c> while a save is being
    /// written, then <c>SAVED  quicksave</c> / <c>SAVED  entry prep (Earth)</c> for <see cref="Shown"/> real seconds when a save of this flight
    /// lands on disk — the writer says so (<see cref="ISaveActivity.Written"/>), so a delete or a load never reads as a save. No alert line.
    /// Text built only when it changes.
    /// </summary>
    public sealed class SaveIndicatorPresenter : IFramePresenter
    {
        /// <summary>How long <c>SAVED</c> shows, real seconds (UX §11.2: 4 s).</summary>
        public const double Shown = 4.0;

        const string Saving = "SAVING";

        readonly FlightHudView _view;
        readonly SaveServices _saves;
        readonly ISaveActivity _activity;
        readonly IAutosaveTaker _autosaves;
        readonly SaveEntryWords _words;
        int _written;
        string _text = string.Empty, _saved = string.Empty;
        double _left;

        public SaveIndicatorPresenter(FlightHudView view, SaveServices saves, ISaveActivity activity, IAutosaveTaker autosaves, SaveEntryWords words)
        {
            _view = view;
            _saves = saves;
            _activity = activity;
            _autosaves = autosaves;
            _words = words;
            _written = activity.Written;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (_activity.Written != _written)
            {
                _written = _activity.Written;
                SaveEntry written = _activity.LastWritten;
                if (written != null && written.FlightId == _saves.Flight.FlightId)
                {
                    _saved = "SAVED  " + _words.Name(written);
                    _left = Shown;
                }
            }

            _left -= frameSeconds;
            bool writing = _activity.Writing > 0 || _autosaves.Held.Count > 0;
            Show(writing ? Saving : _left > 0 ? _saved : string.Empty);
        }

        void Show(string text)
        {
            if (!ReferenceEquals(text, _text))
            {
                _text = text;
                _view.SetText(HudText.SaveStatus, text);
            }
        }
    }

    /// <summary>
    /// The periodic autosave (living-vehicle UX §11.2; S6 T6b): every 10 minutes of running wall time since the flight's last save, at the
    /// first moment the vehicle coasts or rests (<see cref="AutosaveSchedule"/>: never in a burn or an entry). "A save" is a write of this
    /// flight the writer completed (<see cref="ISaveActivity"/>) — deleting a save or loading another never restarts the count.
    /// </summary>
    public sealed class AutosavePresenter : IFramePresenter, IDisposable
    {
        readonly SaveServices _saves;
        readonly ISaveActivity _activity;
        readonly IUniverseReader _universe;
        readonly IFlightHudModel _hud;
        readonly AutosaveSchedule _schedule = new AutosaveSchedule();
        readonly CancellationTokenSource _life = new CancellationTokenSource();
        int _written;
        bool _saving;

        public AutosavePresenter(SaveServices saves, ISaveActivity activity, IUniverseReader universe, IFlightHudModel hud)
        {
            _saves = saves;
            _activity = activity;
            _universe = universe;
            _hud = hud;
            _written = activity.Written;
        }

        public void Present(float frameSeconds)
        {
            bool saved = false;
            if (_activity.Written != _written)
            {
                _written = _activity.Written;
                saved = _activity.LastWritten != null && _activity.LastWritten.FlightId == _saves.Flight.FlightId;
            }

            Situation situation = _universe.TryGetActiveVehicle(out IVehicleReader vehicle) ? vehicle.Situation : Situation.Destroyed;
            if (_schedule.Tick(frameSeconds, _hud.Paused, situation, saved) && !_saving && _saves.Saver.CanSave == SaveRefusal.None)
            {
                _schedule.Saved();
                Autosave().Forget();
            }
        }

        public void Dispose()
        {
            _life.Cancel();
            _life.Dispose();
        }

        async UniTaskVoid Autosave()
        {
            _saving = true;
            try
            {
                await _saves.Saver.AutosaveAsync(AutosaveMoment.Periodic, _life.Token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _saving = false;
            }
        }
    }

    /// <summary>
    /// The advisory after every load (living-vehicle UX §11.2; return-and-entry UX §12.1, gate S11; S6 T6b): the player's loads say
    /// <c>Loaded quicksave - T+ 3d 01:49, Orbit 108 x 112 km (Moon)</c> (with <c>Save updated from an earlier version</c> after a migration),
    /// a revert says <c>Restored - entry prep (Earth)</c> — from the loader's own record of what it loaded and how it was asked, never by
    /// guessing from the clock. Posted the frame after the load (the alert feed clears its board on the load's frame).
    /// </summary>
    public sealed class LoadAdvisoryPresenter : IFramePresenter
    {
        readonly IFlightLoader _loader;
        readonly IAlertSink _alerts;
        readonly SaveEntryWords _words;
        readonly IBodyNames _bodies;
        int _loads;
        bool _pending;

        public LoadAdvisoryPresenter(SaveServices saves, IAlertSink alerts, SaveEntryWords words, IBodyNames bodies)
        {
            _loader = saves.Loader;
            _alerts = alerts;
            _words = words;
            _bodies = bodies;
        }

        public void Present(float frameSeconds)
        {
            if (_pending)
            {
                _pending = false;
                Post(_loader.LastLoaded, _loader.LastRoute);
            }

            if (_loader.LoadCount != _loads)
            {
                _loads = _loader.LoadCount;
                _pending = _loader.LastLoaded?.Entry != null;
            }
        }

        void Post(FlightLoadResult loaded, LoadRoute route)
        {
            SaveEntry entry = loaded.Entry;
            if (route == LoadRoute.Revert && AutosaveMoments.TryKindOf(entry.Moment, out CheckpointKind kind))
            {
                _alerts.Raise(AlertKind.CheckpointRestored, AlertLevel.Advisory, _bodies.NameOf(entry.Body), string.Empty,
                    AutosaveMoments.IndexOf(entry.Name), double.NaN, (int)kind);
                return;
            }

            _alerts.Raise(AlertKind.FlightLoaded, AlertLevel.Advisory, _words.Name(entry), _words.Situation(entry), entry.MissionElapsed, double.NaN,
                loaded.Migrated ? 1 : 0);
        }
    }
}

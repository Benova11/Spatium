using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Meta.Saves;
using Spatium.Services.Input;
using Spatium.UI.Hud;

namespace Spatium.UI.Saves
{
    /// <summary>
    /// The save / load screen (living-vehicle UX §11.3–§11.4; S6 T6b): the list newest first — kind, name, vehicle, MET, situation, local save
    /// time, state — filtered to this flight or all, damaged files listed so they can be deleted; LOAD loads the selection (a save that cannot
    /// load says why, in §11.4's words; changed content offers <c>Load anyway</c>); SAVE names a save (picking a named row fills the name;
    /// an existing name asks before overwriting); delete asks first. Keys: arrows, <c>Enter</c>, <c>Del</c>; <c>Esc</c> is the owner's
    /// (<see cref="TryStepBack"/>). Async work is cancelled with the scene. Decides nothing about saves: the services' rules and results.
    /// </summary>
    public sealed class SaveScreenPresenter : ISaveScreens, ISaveScreenCommands, IDisposable
    {
        enum Pending
        {
            None,
            Overwrite,
            Delete,
            LoadAnyway,
            DeleteDamaged,
            Acknowledge,
        }

        readonly SaveScreenView _view;
        readonly SaveServices _saves;
        readonly ISaveScreenHost _host;
        readonly IMenuInput _input;
        readonly SaveEntryWords _words;
        readonly List<SaveEntry> _shown = new List<SaveEntry>();
        readonly List<SaveRowText> _rows = new List<SaveRowText>();
        readonly CancellationTokenSource _life = new CancellationTokenSource();
        SaveScreenMode _mode;
        bool _bound, _all, _busy, _abandonOnClose, _questionArmed;
        int _shownRevision = -1, _selected = -1;
        Pending _pending;
        SaveEntry _subject;
        string _pendingName;
        string _message = string.Empty;

        public SaveScreenPresenter(SaveScreenView view, SaveServices saves, ISaveScreenHost host, IMenuInput input, SaveEntryWords words)
        {
            _view = view;
            _saves = saves;
            _host = host;
            _input = input;
            _words = words;
        }

        public bool IsOpen { get; private set; }

        public string Message => _message;

        public void Select(string slotId)
        {
            SelectSlot(slotId);
            if (_mode == SaveScreenMode.Save && Selected != null && Selected.Kind == SaveSlotKind.Named)
            {
                _view.SetName(Selected.Name);
            }
        }

        public void ShowAll(bool all) => OnFilter(all);

        public void SetName(string name) => _view.SetName(name);

        public void Commit() => OnConfirm();

        public void Delete() => OnDelete();

        public void AnswerPrimary() => OnMessagePrimary();

        public void AnswerSecondary() => OnMessageSecondary();

        /// <summary>One frame: binds once, follows the list, reads the screen's keys while open.</summary>
        public void Present()
        {
            if (!Bind() || !IsOpen)
            {
                return;
            }

            if (_saves.Catalogue.Revision != _shownRevision)
            {
                Relist();
            }

            MenuInputFrame keys = _input.Read();
            if (_busy || _view.HasTextFocus)
            {
                return;
            }

            if (_pending != Pending.None)
            {
                // A question is answered only by an Enter pressed after it was asked: the press that asked it (Enter in the name field,
                // read by the view's key event and again here the same frame) never answers it.
                if (keys.Confirm && _questionArmed)
                {
                    OnMessagePrimary();
                }
                else if (!keys.Confirm)
                {
                    _questionArmed = true;
                }

                return;
            }

            if (keys.Up) SelectRow(Math.Max(0, _selected - 1));
            if (keys.Down) SelectRow(Math.Min(_shown.Count - 1, _selected + 1));
            if (keys.Confirm) OnConfirm();
            if (keys.Delete) OnDelete();
        }

        public void Open(SaveScreenMode mode)
        {
            if (!Bind())
            {
                return;
            }

            _mode = mode;
            _all = _host.FlightId.Length == 0;
            _abandonOnClose = false;
            IsOpen = true;
            _view.SetMode(mode == SaveScreenMode.Save ? "SAVE" : "LOAD", mode == SaveScreenMode.Save);
            _view.SetFilter(_host.FlightId.Length > 0, _all);
            _view.SetName(string.Empty);
            Ask(Pending.None, null, null, null, null);
            _view.SetOpen(true);
            _shownRevision = -1;
            _selected = -1;
            Relist();
            if (mode == SaveScreenMode.Save)
            {
                _view.FocusName();
            }

            _saves.Catalogue.RefreshAsync(_life.Token).Forget();
        }

        public void ShowLoadFailure(SaveEntry entry, FlightLoadResult result)
        {
            Open(SaveScreenMode.Load);
            SelectSlot(entry?.SlotId);
            Fail(entry, result);
        }

        public void ShowResumeFailure(SaveEntry entry, FlightLoadResult result)
        {
            ShowLoadFailure(entry, result);
            // The session's own save is another flight's: list every flight so its row shows.
            OnFilter(true);
            SelectSlot(entry?.SlotId);
            _abandonOnClose = true;
        }

        public bool TryStepBack()
        {
            if (!IsOpen)
            {
                return false;
            }

            if (_pending != Pending.None)
            {
                OnMessageSecondary();
            }
            else
            {
                Close();
            }

            return true;
        }

        public void Dispose()
        {
            _life.Cancel();
            _life.Dispose();
        }

        bool Bind()
        {
            if (_bound)
            {
                return true;
            }

            if (!_view.TryBind())
            {
                return false;
            }

            _bound = true;
            _view.RowClicked += OnRowClicked;
            _view.RowChosen += OnRowChosen;
            _view.FilterClicked += OnFilter;
            _view.SaveClicked += OnSave;
            _view.LoadClicked += OnLoad;
            _view.DeleteClicked += OnDelete;
            _view.CloseClicked += Close;
            _view.MessagePrimaryClicked += OnMessagePrimary;
            _view.MessageSecondaryClicked += OnMessageSecondary;
            _view.SetOpen(false);
            return true;
        }

        void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            Ask(Pending.None, null, null, null, null);
            _view.SetOpen(false);
            if (_abandonOnClose)
            {
                _abandonOnClose = false;
                _host.Abandon();
            }
        }

        // ------------------------------------------------------------------ the list

        void Relist()
        {
            _shownRevision = _saves.Catalogue.Revision;
            string keep = _selected >= 0 && _selected < _shown.Count ? _shown[_selected].SlotId : null;
            _shown.Clear();
            _rows.Clear();
            foreach (SaveEntry entry in _saves.Catalogue.Entries)
            {
                if (_all || entry.FlightId == _host.FlightId || entry.Compatibility == SaveCompatibility.Damaged)
                {
                    _shown.Add(entry);
                    _rows.Add(_words.Row(entry));
                }
            }

            _view.SetRows(_rows);
            _view.SetEmpty(_shown.Count > 0 ? null : _all ? SaveText.NoSaves : SaveText.NoSavesThisFlight);
            _selected = -1;
            if (!SelectSlot(keep))
            {
                SelectRow(_shown.Count > 0 ? 0 : -1);
            }
        }

        bool SelectSlot(string slotId)
        {
            int index = slotId == null ? -1 : _shown.FindIndex(e => e.SlotId == slotId);
            if (index >= 0)
            {
                SelectRow(index);
            }

            return index >= 0;
        }

        void SelectRow(int index)
        {
            _selected = index;
            _view.SetSelected(index);
            SaveEntry entry = Selected;
            _view.SetDetail(entry != null ? _words.Detail(entry) : string.Empty);
            _view.SetVerbs(entry != null && entry.Loadable && _mode == SaveScreenMode.Load, entry != null);
        }

        SaveEntry Selected => _selected >= 0 && _selected < _shown.Count ? _shown[_selected] : null;

        void OnRowClicked(int index)
        {
            SelectRow(index);
            if (_mode == SaveScreenMode.Save && Selected != null && Selected.Kind == SaveSlotKind.Named)
            {
                _view.SetName(Selected.Name);
            }
        }



        void OnRowChosen(int index)
        {
            OnRowClicked(index);
            OnConfirm();
        }

        void OnFilter(bool all)
        {
            _all = all;
            _view.SetFilter(true, all);
            Relist();
        }

        void OnConfirm()
        {
            if (_mode == SaveScreenMode.Save)
            {
                OnSave();
            }
            else
            {
                OnLoad();
            }
        }

        // ------------------------------------------------------------------ load

        void OnLoad()
        {
            SaveEntry entry = Selected;
            if (entry == null || _busy || _pending != Pending.None)
            {
                return;
            }

            if (entry.Compatibility == SaveCompatibility.Damaged)
            {
                Fail(entry, FlightLoadResult.Damaged(string.Empty, 0, 0, -1));
            }
            else if (entry.Compatibility == SaveCompatibility.NewerBuild)
            {
                Fail(entry, FlightLoadResult.Failed(LoadFailure.NewerBuild));
            }
            else
            {
                Load(entry, ContentPolicy.RefuseChanged).Forget();
            }
        }

        async UniTaskVoid Load(SaveEntry entry, ContentPolicy policy)
        {
            _busy = true;
            FlightLoadResult result;
            try
            {
                result = await _host.LoadAsync(entry, policy, _life.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _busy = false;
            }

            if (result.Succeeded)
            {
                _abandonOnClose = false;
                Close();
            }
            else
            {
                Fail(entry, result);
            }
        }

        /// <summary>A load that did not happen, in UX §11.4's words, with what the player can do about it.</summary>
        void Fail(SaveEntry entry, FlightLoadResult result)
        {
            switch (result.Failure)
            {
                case LoadFailure.ContentChanged:
                    Ask(Pending.LoadAnyway, entry, SaveText.ContentChanged(result.ChangedContent, result.ContentDetail), "LOAD ANYWAY", "CANCEL");
                    break;
                case LoadFailure.MissingContent:
                    Ask(Pending.Acknowledge, entry, SaveText.MissingContent(result.ContentDetail), "CLOSE", null);
                    break;
                case LoadFailure.NewerBuild:
                    Ask(Pending.Acknowledge, entry, SaveText.NewerFormat, "CLOSE", null);
                    break;
                case LoadFailure.Corrupt:
                case LoadFailure.Unreadable:
                    Ask(Pending.DeleteDamaged, entry, SaveText.Damaged, "DELETE", "CLOSE",
                        SaveText.DamagedDetail(result.ErrorField, result.Line, result.Position));
                    break;
                case LoadFailure.Busy:
                    Ask(Pending.Acknowledge, entry, SaveText.Busy, "CLOSE", null);
                    break;
                case LoadFailure.OlderFormat:
                    Ask(Pending.Acknowledge, entry, SaveText.OlderFormat, "CLOSE", null);
                    break;
                default:
                    Ask(Pending.Acknowledge, entry, SaveText.Gone, "CLOSE", null);
                    break;
            }
        }

        // ------------------------------------------------------------------ save

        void OnSave()
        {
            if (_mode != SaveScreenMode.Save || _busy || _pending != Pending.None)
            {
                return;
            }

            // The name's rule is the saver's (SaveSlotPolicy): an invalid one comes back as its refusal.
            string name = _view.NameText.Trim();
            if (name.Length > 0 && _saves.Catalogue.TryGetNamed(name, out SaveEntry existing))
            {
                _pendingName = name;
                Ask(Pending.Overwrite, existing, SaveText.OverwritePrompt(name, _words.Met(existing)), "OVERWRITE", "CANCEL");
            }
            else
            {
                Save(name).Forget();
            }
        }

        async UniTaskVoid Save(string name)
        {
            _busy = true;
            FlightSaveResult result;
            try
            {
                result = await _saves.Saver.SaveNamedAsync(name, _life.Token);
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
                Ask(Pending.Acknowledge, null, SaveText.Refusal(result.Refusal), "OK", null);
                return;
            }

            Relist();
            SelectSlot(result.Entry.SlotId);
            _view.SetName(string.Empty);
        }

        // ------------------------------------------------------------------ delete

        void OnDelete()
        {
            SaveEntry entry = Selected;
            if (entry != null && !_busy && _pending == Pending.None)
            {
                Ask(Pending.Delete, entry, SaveText.DeletePrompt(entry), "DELETE", "CANCEL");
            }
        }

        async UniTaskVoid Delete(SaveEntry entry)
        {
            _busy = true;
            try
            {
                await _saves.Catalogue.DeleteAsync(entry.SlotId, _life.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                _busy = false;
            }

            Relist();
        }

        // ------------------------------------------------------------------ the message panel

        void Ask(Pending pending, SaveEntry subject, string text, string primary, string secondary, string detail = null)
        {
            _pending = pending;
            _subject = subject;
            _questionArmed = false;
            if (text != null)
            {
                // The question takes the keyboard: Enter answers it, not the name field.
                _view.ReleaseName();
            }

            _message = text == null ? string.Empty : text + (string.IsNullOrEmpty(detail) ? string.Empty : " | " + detail);
            _view.SetMessage(text, detail, primary, secondary);
        }

        void OnMessagePrimary()
        {
            Pending pending = _pending;
            SaveEntry subject = _subject;
            Ask(Pending.None, null, null, null, null);
            switch (pending)
            {
                case Pending.Overwrite:
                    Save(_pendingName).Forget();
                    break;
                case Pending.Delete:
                case Pending.DeleteDamaged:
                    if (subject != null)
                    {
                        Delete(subject).Forget();
                    }

                    break;
                case Pending.LoadAnyway:
                    Load(subject, ContentPolicy.AcceptChanged).Forget();
                    break;
                default:
                    if (_abandonOnClose)
                    {
                        Close();
                    }

                    break;
            }
        }

        void OnMessageSecondary()
        {
            Ask(Pending.None, null, null, null, null);
            if (_abandonOnClose)
            {
                Close();
            }
        }
    }
}

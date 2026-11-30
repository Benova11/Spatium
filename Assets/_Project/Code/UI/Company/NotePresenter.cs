using System;
using Spatium.Gameplay.Company.Flow;
using Spatium.Gameplay.Company.Playtest;
using Spatium.Services.Input;
using VContainer.Unity;

namespace Spatium.UI.Company
{
    /// <summary>
    /// The playtest note's line (S8 T7), over whichever company screen is up: shown with its hint, it has the keyboard; Enter gives
    /// its words, Esc gives it up. Passive.
    /// </summary>
    public interface INoteView
    {
        /// <summary>Enter in the line: what was typed.</summary>
        event Action<string> NoteEntered;

        /// <summary>Esc in the line.</summary>
        event Action NoteCancelled;

        bool TryBindNote();

        /// <summary>Shows the empty line with its hint and gives it the keyboard.</summary>
        void ShowNote(string hint);

        void HideNote();

        /// <summary>Puts words in the line as if typed (a scripted run).</summary>
        void SetNoteText(string text);
    }

    /// <summary>The note's keys for scripted runs (captures, tests): F8, the words, Enter.</summary>
    public interface INoteCommands
    {
        void Open();

        void Type(string text);

        void Enter(string text);
    }

    /// <summary>
    /// F8 opens a one-line note over any company screen (the playtest sheet, S8 T7); Enter saves it to the playtest log, Esc cancels.
    /// While the line is open the keyboard is its own (<see cref="IKeyboardCaptureControl"/>): no screen acts on what is typed — nor
    /// on the Enter or Esc that closes it, which is why the keyboard is given back a frame later.
    /// </summary>
    public sealed class NotePresenter : ITickable, IDisposable, INoteCommands
    {
        public const string Hint = "NOTE · type a line · Enter saves it to the playtest log · Esc cancels";

        readonly INoteView _view;
        readonly INoteInput _input;
        readonly IKeyboardCaptureControl _keyboard;
        readonly INoteFacts _facts;
        readonly ICompanyScreenReader _screens;
        bool _bound, _open, _release;

        public NotePresenter(INoteView view, INoteInput input, IKeyboardCaptureControl keyboard, INoteFacts facts, ICompanyScreenReader screens)
        {
            _view = view ?? throw new ArgumentNullException(nameof(view));
            _input = input ?? throw new ArgumentNullException(nameof(input));
            _keyboard = keyboard ?? throw new ArgumentNullException(nameof(keyboard));
            _facts = facts ?? throw new ArgumentNullException(nameof(facts));
            _screens = screens ?? throw new ArgumentNullException(nameof(screens));
        }

        public void Tick()
        {
            if (!_bound)
            {
                if (!_view.TryBindNote())
                {
                    return;
                }

                _bound = true;
                _view.HideNote();
                _view.NoteEntered += Enter;
                _view.NoteCancelled += Close;
            }

            if (_release)
            {
                // The frame after the line closed: the key that closed it is no longer "pressed this frame" for anyone.
                _release = false;
                _keyboard.Release();
            }

            if (!_open && _screens.Ready && _input.OpenPressed())
            {
                Open();
            }
        }

        public void Dispose()
        {
            // The keyboard capture outlives this scene: never leave it taken.
            _keyboard.Release();
            if (_bound)
            {
                _view.NoteEntered -= Enter;
                _view.NoteCancelled -= Close;
            }
        }

        public void Open()
        {
            if (!_bound || _open)
            {
                return;
            }

            _open = true;
            _release = false;
            _keyboard.Capture();
            _view.ShowNote(Hint);
        }

        public void Type(string text)
        {
            if (_open)
            {
                _view.SetNoteText(text);
            }
        }

        public void Enter(string text)
        {
            if (!_open)
            {
                return;
            }

            _facts.Note(text);
            Close();
        }

        void Close()
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            _release = true;
            _view.HideNote();
        }
    }
}

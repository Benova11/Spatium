using System;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The top bar (vehicle-assembly UX §2.1): the craft's name (editable) and unsaved mark, file actions, the target selector,
    /// undo/redo, the last edit's status line, the part count, Exit and Launch with its reason. Passive: setters and intents.
    /// </summary>
    public sealed class ToolbarView
    {
        readonly TextField _name;
        readonly Label _dirty, _status, _partCount, _launchReason;
        readonly Button _target, _undo, _redo, _launch;

        public ToolbarView(VisualElement root)
        {
            _name = UiFactory.Require<TextField>(root, "craft-name");
            _dirty = UiFactory.Require<Label>(root, "craft-dirty");
            _status = UiFactory.Require<Label>(root, "status-line");
            _partCount = UiFactory.Require<Label>(root, "part-count");
            _launchReason = UiFactory.Require<Label>(root, "launch-reason");
            _target = UiFactory.Require<Button>(root, "btn-target");
            _undo = UiFactory.Require<Button>(root, "btn-undo");
            _redo = UiFactory.Require<Button>(root, "btn-redo");
            _launch = UiFactory.Require<Button>(root, "btn-launch");

            UiFactory.Require<Button>(root, "btn-new").clicked += () => NewClicked?.Invoke();
            UiFactory.Require<Button>(root, "btn-open").clicked += () => OpenClicked?.Invoke();
            UiFactory.Require<Button>(root, "btn-save").clicked += () => SaveClicked?.Invoke();
            UiFactory.Require<Button>(root, "btn-save-as").clicked += () => SaveAsClicked?.Invoke();
            UiFactory.Require<Button>(root, "btn-exit").clicked += () => ExitClicked?.Invoke();
            _target.clicked += () => TargetClicked?.Invoke(_target);
            _undo.clicked += () => UndoClicked?.Invoke();
            _redo.clicked += () => RedoClicked?.Invoke();
            _launch.clicked += () => LaunchClicked?.Invoke();
            _name.isDelayed = true;
            _name.RegisterValueChangedCallback(e => NameEdited?.Invoke(e.newValue));
        }

        public event Action NewClicked;
        public event Action OpenClicked;
        public event Action SaveClicked;
        public event Action SaveAsClicked;
        public event Action ExitClicked;
        public event Action UndoClicked;
        public event Action RedoClicked;
        public event Action LaunchClicked;

        /// <summary>The target selector was clicked (its element, to anchor the menu).</summary>
        public event Action<VisualElement> TargetClicked;

        /// <summary>The name field was edited and committed (Enter or focus out).</summary>
        public event Action<string> NameEdited;

        /// <summary>True while the name field has the keyboard.</summary>
        public bool NameHasFocus => _name.focusController?.focusedElement == _name;

        public void SetName(string name) => _name.SetValueWithoutNotify(name);

        public void SetDirty(bool dirty) => UiFactory.Show(_dirty, dirty);

        public void SetTarget(string label) => UiFactory.SetText(_target, label);

        public void SetUndo(bool canUndo, bool canRedo)
        {
            _undo.SetEnabled(canUndo);
            _redo.SetEnabled(canRedo);
        }

        /// <summary>The status line: the last edit's result; <paramref name="refused"/> shows it in caution.</summary>
        public void SetStatus(string text, bool refused)
        {
            UiFactory.SetText(_status, text);
            _status.EnableInClassList("c-caution", refused);
        }

        public void SetPartCount(string text) => UiFactory.SetText(_partCount, text);

        /// <summary>Launch enabled or not, with the reason under it (the first blocker) and as its tooltip.</summary>
        public void SetLaunch(bool enabled, string reason)
        {
            _launch.SetEnabled(enabled);
            _launch.EnableInClassList("launch-button--blocked", !enabled);
            _launch.tooltip = enabled ? "Launch (Ctrl+Enter)" : reason;
            UiFactory.SetText(_launchReason, enabled ? string.Empty : reason);
            UiFactory.Show(_launchReason, !enabled && !string.IsNullOrEmpty(reason));
        }
    }
}

using System;
using UnityEngine;
using Spatium.UI.Elements;
using UnityEngine.UIElements;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// The flight menu (<c>Esc</c>; vehicle-assembly UX §12), a passive view (rules §6) over <c>FlightMenu.uxml</c>: open/closed,
    /// whether Revert to assembly is offered, a confirm line, and the player's choices as events.
    /// </summary>
    public sealed class FlightMenuView : MonoBehaviour
    {
        [SerializeField] UIDocument _document;

        VisualElement _root, _confirm, _revertAssembly;
        Label _confirmText;
        Button _confirmYes, _confirmNo;
        Button _revertCheckpoint;

        public event Action ResumeClicked;
        public event Action RevertToLaunchClicked;

        /// <summary>REVERT TO CHECKPOINT (UX return-and-entry §12.1).</summary>
        public event Action RevertToCheckpointClicked;
        public event Action RevertToAssemblyClicked;
        public event Action ExitClicked;

        /// <summary>SAVE…, LOAD… and SETTINGS (living-vehicle UX §11.3, §12).</summary>
        public event Action SaveClicked;
        public event Action LoadClicked;
        public event Action SettingsClicked;
        public event Action ConfirmClicked;
        public event Action CancelClicked;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_root != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement?.Q("menu-root") : null;
            if (root == null)
            {
                return false;
            }

            root.Q<Button>("menu-resume").clicked += () => ResumeClicked?.Invoke();
            root.Q<Button>("menu-revert-launch").clicked += () => RevertToLaunchClicked?.Invoke();
            _revertCheckpoint = root.Q<Button>("menu-revert-checkpoint");
            _revertCheckpoint.clicked += () => RevertToCheckpointClicked?.Invoke();
            root.Q<Button>("menu-revert-assembly").clicked += () => RevertToAssemblyClicked?.Invoke();
            root.Q<Button>("menu-exit").clicked += () => ExitClicked?.Invoke();
            root.Q<Button>("menu-save").clicked += () => SaveClicked?.Invoke();
            root.Q<Button>("menu-load").clicked += () => LoadClicked?.Invoke();
            root.Q<Button>("menu-settings").clicked += () => SettingsClicked?.Invoke();
            _confirmYes = root.Q<Button>("menu-confirm-yes");
            _confirmYes.clicked += () => ConfirmClicked?.Invoke();
            _confirmNo = root.Q<Button>("menu-confirm-no");
            _confirmNo.clicked += () => CancelClicked?.Invoke();
            _revertAssembly = root.Q("menu-revert-assembly");
            _confirm = root.Q("menu-confirm");
            _confirmText = root.Q<Label>("menu-confirm-text");
            _root = root;
            KeyboardSafety.ButtonsNonFocusable(root);
            return true;
        }

        public void SetOpen(bool open) => _root.EnableInClassList("menu-root--closed", !open);

        /// <summary>The menu's own panel hidden while a page (the save or settings screen) is over it; the dimmed field stays.</summary>
        public void SetCovered(bool covered) => _root.EnableInClassList("menu-root--covered", covered);

        /// <summary>True while the menu is shown (the UI gate's modal layer; read without going through the presenter).</summary>
        public bool IsOpen => _root != null && !_root.ClassListContains("menu-root--closed");

        /// <summary>The checkpoint button: its words (<c>REVERT TO CHECKPOINT: EI − 30 MIN (EARTH)</c>), hidden when null.</summary>
        public void SetCheckpoint(string label)
        {
            _revertCheckpoint.EnableInClassList("menu-button--hidden", label == null);
            if (label != null)
            {
                _revertCheckpoint.text = label;
            }
        }

        public void SetRevertToAssemblyOffered(bool offered) => _revertAssembly.EnableInClassList("menu-button--hidden", !offered);

        /// <summary>The confirm line: its question and its two buttons' words; a null question hides it.</summary>
        public void SetConfirm(string question, string confirmWord, string cancelWord)
        {
            _confirm.EnableInClassList("menu-confirm--closed", question == null);
            if (question != null)
            {
                _confirmText.text = question;
                _confirmYes.text = confirmWord;
                _confirmNo.text = cancelWord;
            }
        }
    }
}

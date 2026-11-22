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
        Button _confirmYes;

        public event Action ResumeClicked;
        public event Action RevertToLaunchClicked;
        public event Action RevertToAssemblyClicked;
        public event Action ExitClicked;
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
            root.Q<Button>("menu-revert-assembly").clicked += () => RevertToAssemblyClicked?.Invoke();
            root.Q<Button>("menu-exit").clicked += () => ExitClicked?.Invoke();
            _confirmYes = root.Q<Button>("menu-confirm-yes");
            _confirmYes.clicked += () => ConfirmClicked?.Invoke();
            root.Q<Button>("menu-confirm-no").clicked += () => CancelClicked?.Invoke();
            _revertAssembly = root.Q("menu-revert-assembly");
            _confirm = root.Q("menu-confirm");
            _confirmText = root.Q<Label>("menu-confirm-text");
            _root = root;
            KeyboardSafety.ButtonsNonFocusable(root);
            return true;
        }

        public void SetOpen(bool open) => _root.EnableInClassList("menu-root--closed", !open);

        /// <summary>True while the menu is shown (the UI gate's modal layer; read without going through the presenter).</summary>
        public bool IsOpen => _root != null && !_root.ClassListContains("menu-root--closed");

        public void SetRevertToAssemblyOffered(bool offered) => _revertAssembly.EnableInClassList("menu-button--hidden", !offered);

        /// <summary>The confirm line: its question and the confirming button's word; a null question hides it.</summary>
        public void SetConfirm(string question, string confirmWord)
        {
            _confirm.EnableInClassList("menu-confirm--closed", question == null);
            if (question != null)
            {
                _confirmText.text = question;
                _confirmYes.text = confirmWord;
            }
        }
    }
}

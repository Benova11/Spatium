using System;
using System.Collections.Generic;
using UnityEngine;
using Spatium.UI.Elements;
using UnityEngine.UIElements;

namespace Spatium.UI.Entry
{
    /// <summary>
    /// The entry screen (vehicle-assembly UX §12), in the flight HUD's language: title, Assemble, the stock vehicles to fly,
    /// Quit, the version bottom-right. Passive (rules §6): binds to <c>EntryScreen.uxml</c> once its tree is built, takes its
    /// labels from the presenter, and raises the player's choices as events.
    /// </summary>
    public sealed class EntryScreenView : MonoBehaviour
    {
        [SerializeField] UIDocument _document;

        readonly List<Button> _stock = new List<Button>();
        VisualElement _stockList;
        Label _version;

        /// <summary>Assemble pressed.</summary>
        public event Action AssembleClicked;

        /// <summary>A stock vehicle's fly button pressed: its index in the list given to <see cref="SetStock"/>.</summary>
        public event Action<int> FlyClicked;

        /// <summary>Quit pressed.</summary>
        public event Action QuitClicked;

        /// <summary>True once bound.</summary>
        public bool IsBound => _stockList != null;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_stockList != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            if (root?.Q("entry-root") == null)
            {
                return false;
            }

            root.Q<Button>("entry-assemble").clicked += () => AssembleClicked?.Invoke();
            root.Q<Button>("entry-quit").clicked += () => QuitClicked?.Invoke();
            KeyboardSafety.ButtonsNonFocusable(root);
            _version = root.Q<Label>("entry-version");
            _stockList = root.Q("entry-stock");
            return true;
        }

        public void SetVersion(string text) => _version.text = text;

        /// <summary>One fly button per stock vehicle, in order (built once).</summary>
        public void SetStock(IReadOnlyList<string> labels)
        {
            _stockList.Clear();
            _stock.Clear();
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                var button = new Button(() => FlyClicked?.Invoke(index)) { text = labels[i] };
                button.AddToClassList("entry-button");
                button.AddToClassList("entry-button--stock");
                button.tooltip = "Stand it on the pad";
                KeyboardSafety.NonFocusable(button);
                _stockList.Add(button);
                _stock.Add(button);
            }
        }
    }
}

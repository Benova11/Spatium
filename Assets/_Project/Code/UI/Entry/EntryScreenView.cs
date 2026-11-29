using System;
using System.Collections.Generic;
using UnityEngine;
using Spatium.UI.Elements;
using UnityEngine.UIElements;

namespace Spatium.UI.Entry
{
    /// <summary>
    /// The entry screen (vehicle-assembly UX §12; UX gate, the first 30 seconds), in the flight HUD's language: title, the mission as
    /// the primary action with its one-line description, Assemble, free flight of the stock vehicles, Quit, the version bottom-right,
    /// and a backdrop slot behind it all. Passive (rules §6): binds to <c>EntryScreen.uxml</c> once its tree is built, takes its
    /// labels from the presenter, and raises the player's choices as events.
    /// </summary>
    public sealed class EntryScreenView : MonoBehaviour, Spatium.UI.Settings.IDisplayPanel
    {
        [SerializeField] UIDocument _document;

        readonly List<Button> _stock = new List<Button>();
        VisualElement _stockList, _screen;
        Label _version;
        Button _mission, _continue;

        /// <summary>The mission (fly to the Moon and back) pressed.</summary>
        public event Action MissionClicked;

        /// <summary>Assemble pressed.</summary>
        public event Action AssembleClicked;

        /// <summary>A stock vehicle's fly button pressed: its index in the list given to <see cref="SetStock"/>.</summary>
        public event Action<int> FlyClicked;

        /// <summary>Quit pressed.</summary>
        public event Action QuitClicked;

        /// <summary>CONTINUE pressed (living-vehicle UX §11.3).</summary>
        public event Action ContinueClicked;

        /// <summary>LOAD… pressed.</summary>
        public event Action LoadClicked;

        /// <summary>SETTINGS pressed (UX §12).</summary>
        public event Action SettingsClicked;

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

            _mission = root.Q<Button>("entry-mission");
            _mission.clicked += () => MissionClicked?.Invoke();
            root.Q<Button>("entry-assemble").clicked += () => AssembleClicked?.Invoke();
            root.Q<Button>("entry-quit").clicked += () => QuitClicked?.Invoke();
            _continue = root.Q<Button>("entry-continue");
            _continue.clicked += () => ContinueClicked?.Invoke();
            root.Q<Button>("entry-new-company").clicked += () => NewCompanyClicked?.Invoke();
            _companyContinue = root.Q<Button>("entry-company-continue");
            _companyContinue.clicked += () => CompanyContinueClicked?.Invoke();
            root.Q<Button>("entry-load").clicked += () => LoadClicked?.Invoke();
            root.Q<Button>("entry-settings").clicked += () => SettingsClicked?.Invoke();
            KeyboardSafety.ButtonsNonFocusable(root);
            _version = root.Q<Label>("entry-version");
            _screen = root.Q("entry-root");
            _stockList = root.Q("entry-stock");
            return true;
        }

        public void SetVersion(string text) => _version.text = text;

        /// <summary>High-contrast panels (UX §12).</summary>
        public void SetHighContrast(bool on) => _screen?.EnableInClassList("entry-root--high-contrast", on);

        /// <summary>Reduce motion (UX §12): the entry screen has no motion of its own.</summary>
        public void SetReduceMotion(bool on) => _screen?.EnableInClassList("entry-root--reduce-motion", on);

        /// <summary>The screen's scale (living-vehicle UX §12: HUD scale), the panel asset untouched.</summary>
        public void SetHudScale(float scale)
        {
            _scaled ??= new ScaledBox(_screen, _screen.parent, 0f);
            _scaled.SetScale(scale);
        }

        ScaledBox _scaled;

        /// <summary>CONTINUE (living-vehicle UX §11.3): its words, hidden when null (no save to continue).</summary>
        public void SetContinue(string text)
        {
            _continue.style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
            _continue.text = text ?? string.Empty;
        }

        /// <summary>New company pressed (year-one UX §10).</summary>
        public event Action NewCompanyClicked;

        /// <summary>The company's Continue pressed.</summary>
        public event Action CompanyContinueClicked;

        Button _companyContinue;

        /// <summary>The company's Continue: its words, and greyed when there is no company save to take up.</summary>
        public void SetCompanyContinue(string text, bool available)
        {
            _companyContinue.text = text;
            _companyContinue.SetEnabled(available);
        }

        /// <summary>The mission button's words, and whether it is offered (hidden when its vehicle is missing).</summary>
        public void SetMission(string text, bool available)
        {
            _mission.text = text;
            _mission.style.display = available ? DisplayStyle.Flex : DisplayStyle.None;
        }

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

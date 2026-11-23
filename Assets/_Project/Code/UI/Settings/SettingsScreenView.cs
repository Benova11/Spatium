using System;
using System.Collections.Generic;
using Spatium.Services.Input;
using Spatium.Services.Settings;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Settings
{
    /// <summary>The settings screen's segmented choices, named once (each's buttons are <c>set-&lt;name&gt;-&lt;index&gt;</c>).</summary>
    public enum SettingsChoice
    {
        Overlay = 0,
        Motion = 1,
        Contrast = 2,
        Hints = 3,
        Quality = 4,
    }

    /// <summary>The settings screen's sliders.</summary>
    public enum SettingsSlider
    {
        HudScale = 0,
        Master = 1,
        Effects = 2,
        Ambience = 3,
    }

    /// <summary>
    /// The settings screen (living-vehicle UX §12; S6 T6b), a passive view (rules §6) over <c>SettingsScreen.uxml</c>: which choice is lit, each
    /// slider's position and words, the key reference's rows, open or closed — and the player's clicks and drags as events.
    /// </summary>
    public sealed class SettingsScreenView : MonoBehaviour
    {
        static readonly string[] ChoiceNames = { "overlay", "motion", "contrast", "hints", "quality" };
        static readonly int[] ChoiceCounts = { 3, 2, 2, 2, 3 };
        static readonly string[] SliderNames = { "set-hud-scale", "set-volume-0", "set-volume-1", "set-volume-2" };

        [SerializeField] UIDocument _document;

        readonly Button[][] _choices = new Button[ChoiceNames.Length][];
        readonly SliderInt[] _sliders = new SliderInt[SliderNames.Length];
        readonly Label[] _sliderValues = new Label[SliderNames.Length];
        VisualElement _root;
        ScrollView _keys;
        Label _keysNote;

        public event Action<SettingsChoice, int> ChoiceClicked;
        public event Action<SettingsSlider, int> SliderMoved;
        public event Action<SettingsSection> ResetClicked;
        public event Action HintsAgainClicked;
        public event Action CloseClicked;

        public bool IsOpen => _root != null && !_root.ClassListContains("menu-root--closed");

        public bool TryBind()
        {
            if (_root != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement?.Q("settings-root") : null;
            if (root == null)
            {
                return false;
            }

            for (int c = 0; c < ChoiceNames.Length; c++)
            {
                _choices[c] = new Button[ChoiceCounts[c]];
                for (int i = 0; i < ChoiceCounts[c]; i++)
                {
                    var choice = (SettingsChoice)c;
                    int index = i;
                    _choices[c][i] = root.Q<Button>("set-" + ChoiceNames[c] + "-" + i);
                    _choices[c][i].clicked += () => ChoiceClicked?.Invoke(choice, index);
                }
            }

            for (int s = 0; s < SliderNames.Length; s++)
            {
                var slider = (SettingsSlider)s;
                _sliders[s] = root.Q<SliderInt>(SliderNames[s]);
                _sliderValues[s] = root.Q<Label>(SliderNames[s] + "-value");
                _sliders[s].RegisterValueChangedCallback(e => SliderMoved?.Invoke(slider, e.newValue));
            }

            root.Q<Button>("set-reset-display").clicked += () => ResetClicked?.Invoke(SettingsSection.Display);
            root.Q<Button>("set-reset-graphics").clicked += () => ResetClicked?.Invoke(SettingsSection.Graphics);
            root.Q<Button>("set-reset-audio").clicked += () => ResetClicked?.Invoke(SettingsSection.Audio);
            root.Q<Button>("set-hints-again").clicked += () => HintsAgainClicked?.Invoke();
            root.Q<Button>("set-close").clicked += () => CloseClicked?.Invoke();
            _keys = root.Q<ScrollView>("set-keys");
            _keysNote = root.Q<Label>("set-keys-note");
            KeyboardSafety.ButtonsNonFocusable(root);
            _root = root;
            return true;
        }

        public void SetOpen(bool open) => _root.EnableInClassList("menu-root--closed", !open);

        public void SetChoice(SettingsChoice choice, int lit)
        {
            Button[] buttons = _choices[(int)choice];
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].EnableInClassList("save-segment--on", i == lit);
            }
        }

        public void SetSlider(SettingsSlider slider, int value, string words)
        {
            _sliders[(int)slider].SetValueWithoutNotify(value);
            _sliderValues[(int)slider].text = words;
        }

        /// <summary>The key reference: a row per binding (built once), and the note under it.</summary>
        public void SetKeys(IReadOnlyList<KeyReferenceRow> rows, string note)
        {
            _keys.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                var row = new VisualElement();
                row.AddToClassList("settings-key-row");
                row.Add(Text(rows[i].Group, "settings-key-group"));
                row.Add(Text(rows[i].Action, "settings-key-action"));
                row.Add(Text(rows[i].Keys, "settings-key-keys"));
                _keys.Add(row);
            }

            _keysNote.text = note;
        }

        static Label Text(string text, string role)
        {
            var label = new Label(text);
            label.AddToClassList(role);
            label.pickingMode = PickingMode.Ignore;
            return label;
        }
    }
}

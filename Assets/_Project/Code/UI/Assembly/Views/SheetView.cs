using System;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// A modal confirm sheet (vehicle-assembly UX §9, §11: <c>Save changes to "LV-1 copy"?</c> <c>[Save] [Don't save] [Cancel]</c>):
    /// a message, an optional text field (a custom Δv, a name) and up to three buttons, the last being the safe one.
    /// Passive: it reports which button was pressed and the field's text.
    /// </summary>
    public sealed class SheetView
    {
        readonly VisualElement _layer;
        readonly Label _message;
        readonly TextField _field;
        readonly Button[] _buttons = new Button[3];

        public SheetView(VisualElement root)
        {
            _layer = UiFactory.Require<VisualElement>(root, "sheet-layer");
            _message = UiFactory.Require<Label>(root, "sheet-message");
            _field = UiFactory.Require<TextField>(root, "sheet-field");
            for (int i = 0; i < _buttons.Length; i++)
            {
                int index = i;
                _buttons[i] = UiFactory.Require<Button>(root, "sheet-button-" + i);
                _buttons[i].clicked += () => Chosen?.Invoke(index, _field.value);
            }
        }

        /// <summary>A button was pressed (its index, the field's text).</summary>
        public event Action<int, string> Chosen;

        public bool IsOpen => !_layer.ClassListContains("hidden");

        /// <summary>True while the field has the keyboard.</summary>
        public bool FieldHasFocus => IsOpen && _field.focusController?.focusedElement == _field;

        /// <summary>Shows the sheet; a null <paramref name="field"/> hides the text field, a null label hides its button.</summary>
        public void Open(string message, string field, string first, string second, string third)
        {
            UiFactory.SetText(_message, message);
            UiFactory.Show(_field, field != null);
            if (field != null)
            {
                _field.SetValueWithoutNotify(field);
            }

            Label(0, first);
            Label(1, second);
            Label(2, third);
            UiFactory.Show(_layer, true);
            if (field != null)
            {
                _field.Focus();
            }
        }

        public void Close()
        {
            _field.Blur();
            UiFactory.Show(_layer, false);
        }

        void Label(int index, string text)
        {
            UiFactory.Show(_buttons[index], text != null);
            if (text != null)
            {
                UiFactory.SetText(_buttons[index], text);
            }
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Entry
{
    /// <summary>
    /// The entry screen (UX §12), minimal until the UI task styles it: a title and a column of buttons. Passive (rules §6):
    /// the presenter hands it the labels, and it raises the player's choices as events.
    /// </summary>
    public sealed class EntryScreenView : MonoBehaviour
    {
        static readonly Color Panel = new Color(0.043f, 0.059f, 0.078f, 0.9f);
        static readonly Color Text = new Color(0.902f, 0.918f, 0.933f);
        static readonly Color Line = new Color(0.353f, 0.404f, 0.459f);

        [SerializeField] UIDocument _document;

        VisualElement _column;

        /// <summary>Assemble pressed.</summary>
        public event Action AssembleClicked;

        /// <summary>A stock vehicle's fly button pressed: its index in the list given to <see cref="AddFlyButton"/>'s calls.</summary>
        public event Action<int> FlyClicked;

        /// <summary>Quit pressed.</summary>
        public event Action QuitClicked;

        /// <summary>Builds the empty screen with its title.</summary>
        public void Build(string title)
        {
            VisualElement root = _document.rootVisualElement;
            root.Clear();
            root.style.justifyContent = Justify.Center;
            root.style.alignItems = Align.FlexStart;
            root.style.paddingLeft = new Length(8f, LengthUnit.Percent);

            _column = new VisualElement();
            _column.style.backgroundColor = Panel;
            _column.style.paddingLeft = _column.style.paddingRight = 24f;
            _column.style.paddingTop = _column.style.paddingBottom = 20f;
            _column.style.minWidth = 320f;
            root.Add(_column);

            var heading = new Label(title);
            heading.style.color = Text;
            heading.style.fontSize = 28f;
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.marginBottom = 16f;
            _column.Add(heading);
        }

        public void AddAssembleButton(string label) => AddButton(label, () => AssembleClicked?.Invoke());

        public void AddFlyButton(string label, int index) => AddButton(label, () => FlyClicked?.Invoke(index));

        public void AddQuitButton(string label) => AddButton(label, () => QuitClicked?.Invoke());

        void AddButton(string label, Action clicked)
        {
            var button = new Button(clicked) { text = label };
            button.style.color = Text;
            button.style.backgroundColor = Color.clear;
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = Line;
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1f;
            button.style.fontSize = 16f;
            button.style.height = 40f;
            button.style.marginTop = 8f;
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.paddingLeft = 12f;
            _column.Add(button);
        }
    }
}

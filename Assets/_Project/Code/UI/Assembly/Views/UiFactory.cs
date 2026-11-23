using System;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>Element construction for the assembly screen's views: labels and buttons with their USS classes. Stateless.</summary>
    static class UiFactory
    {
        static readonly char[] Space = { ' ' };

        /// <summary>A label with space-separated <paramref name="classes"/>.</summary>
        public static Label Label(string classes, string text = "")
        {
            var label = new Label(text);
            AddClasses(label, classes);
            return label;
        }

        /// <summary>A button with space-separated <paramref name="classes"/> (always <c>asm-button</c>).</summary>
        public static Button Button(string classes, string text, Action clicked, string tooltip = null)
        {
            var button = new Button(clicked) { text = text, focusable = false };
            button.AddToClassList("asm-button");
            AddClasses(button, classes);
            if (tooltip != null)
            {
                button.tooltip = tooltip;
            }

            return button;
        }

        /// <summary>A plain element with space-separated <paramref name="classes"/>.</summary>
        public static VisualElement Box(string classes)
        {
            var box = new VisualElement();
            AddClasses(box, classes);
            return box;
        }

        /// <summary>The element called <paramref name="name"/> under <paramref name="root"/>; throws when the layout lacks it.</summary>
        public static T Require<T>(VisualElement root, string name) where T : VisualElement =>
            root.Q<T>(name) ?? throw new InvalidOperationException($"AssemblyScreen.uxml has no {typeof(T).Name} '{name}'.");

        public static void AddClasses(VisualElement element, string classes)
        {
            if (string.IsNullOrEmpty(classes))
            {
                return;
            }

            foreach (string c in classes.Split(Space, StringSplitOptions.RemoveEmptyEntries))
            {
                element.AddToClassList(c);
            }
        }

        /// <summary>Shows or hides <paramref name="element"/> by the <c>hidden</c> class (inline display would override USS states).</summary>
        public static void Show(VisualElement element, bool visible) => element.EnableInClassList("hidden", !visible);

        /// <summary>Sets a label's text only when it differs (no relayout for an unchanged string).</summary>
        public static void SetText(TextElement element, string text)
        {
            if (!string.Equals(element.text, text, StringComparison.Ordinal))
            {
                element.text = text;
            }
        }
    }
}

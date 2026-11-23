using UnityEngine.UIElements;

namespace Spatium.UI.Elements
{
    /// <summary>
    /// The hover glossary line (planning UX §10 "glossary lines for every new label"; reviews N18, N19): runtime UI Toolkit shows no
    /// tooltips, so every element of a document that carries a <c>tooltip</c> writes it into one line while the pointer is over it. The
    /// words stay in the UXML (one home per label). Presentation only; callbacks are registered once at bind.
    /// </summary>
    public sealed class GlossaryLine
    {
        const string HiddenClass = "glossary-line--none";

        readonly Label _line;
        VisualElement _over;

        public GlossaryLine(Label line)
        {
            _line = line;
            _line.pickingMode = PickingMode.Ignore;
            _line.AddToClassList(HiddenClass);
        }

        /// <summary>Hooks every element under <paramref name="root"/> with a tooltip.</summary>
        public void Attach(VisualElement root)
        {
            root.Query<VisualElement>().ForEach(element =>
            {
                if (string.IsNullOrEmpty(element.tooltip) || element == _line)
                {
                    return;
                }

                element.RegisterCallback<PointerEnterEvent>(_ => Show(element));
                element.RegisterCallback<PointerLeaveEvent>(_ => Hide(element));
            });
        }

        void Show(VisualElement element)
        {
            _over = element;
            _line.text = element.tooltip;
            _line.RemoveFromClassList(HiddenClass);
        }

        void Hide(VisualElement element)
        {
            if (_over != element)
            {
                return;
            }

            _over = null;
            _line.AddToClassList(HiddenClass);
        }
    }
}

using System;
using Spatium.Gameplay.Cockpit;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Cockpit
{
    /// <summary>
    /// The cockpit's display panels (return UX §11.2), a passive view (rules §6): four UI documents rendering into the RenderTextures the
    /// interior's display quads show — left, centre, right and the event timer. Binds once each document has built its tree, then gives
    /// the pages their roots and takes setters; makes no decisions.
    /// </summary>
    public sealed class CockpitPanelView : MonoBehaviour
    {
        [SerializeField] UIDocument _left;
        [SerializeField] UIDocument _centre;
        [SerializeField] UIDocument _right;
        [SerializeField] UIDocument _timer;

        readonly VisualElement[] _roots = new VisualElement[3];
        Label _timerText;
        VisualElement _timerRoot;
        bool _bound;
        bool _visible = true;

        /// <summary>Binds to the documents once they have built their trees; false until they have.</summary>
        public bool TryBind()
        {
            if (_bound)
            {
                return true;
            }

            UIDocument[] documents = { _left, _centre, _right };
            for (int i = 0; i < documents.Length; i++)
            {
                VisualElement root = documents[i] != null ? documents[i].rootVisualElement : null;
                if (root == null || root.Q("display-root") == null)
                {
                    return false;
                }

                _roots[i] = root.Q("display-root");
            }

            VisualElement timer = _timer != null ? _timer.rootVisualElement : null;
            if (timer == null || timer.Q("display-root") == null)
            {
                return false;
            }

            _timerRoot = timer.Q("display-root");
            _timerText = timer.Q<Label>("timer-text") ?? throw new InvalidOperationException("CockpitTimer.uxml has no label 'timer-text'.");
            _bound = true;
            ApplyVisible();
            return true;
        }

        /// <summary>A page's element on its display (named in that display's document), or null when the document has no such page.</summary>
        public VisualElement Page(DisplaySlot slot, string elementName) => _roots[(int)slot]?.Q(elementName);

        public void SetPageVisible(VisualElement page, bool visible)
        {
            page.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetTimer(string text)
        {
            _timerText.text = text;
        }

        /// <summary>The displays and the event timer dark (UX living-vehicle §9: a dead bus), still drawing so their textures go black.</summary>
        public void SetDark(bool dark)
        {
            for (int i = 0; i < _roots.Length; i++)
            {
                _roots[i].EnableInClassList("mfd--dark", dark);
            }

            _timerRoot.EnableInClassList("mfd--dark", dark);
        }

        /// <summary>The displays draw only while the cockpit is on screen.</summary>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_bound)
            {
                ApplyVisible();
            }
        }

        void ApplyVisible()
        {
            DisplayStyle display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < _roots.Length; i++)
            {
                _roots[i].style.display = display;
            }

            _timerRoot.style.display = display;
        }
    }
}

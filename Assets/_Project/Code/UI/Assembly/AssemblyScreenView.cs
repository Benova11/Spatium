using UnityEngine;
using Spatium.UI.Elements;
using UnityEngine.UIElements;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// The assembly screen (vehicle-assembly UX §2), a passive view (rules §6): holds the <see cref="UIDocument"/>, binds once
    /// its tree is built, and hands out its panels — each a plain view over its part of <c>AssemblyScreen.uxml</c> with setters
    /// and intent events. Answers whether a panel point is on a panel and whether a text field has the keyboard; decides nothing.
    /// </summary>
    public sealed class AssemblyScreenView : MonoBehaviour
    {
        [SerializeField] UIDocument _document;

        VisualElement _root;

        public ToolbarView Toolbar { get; private set; }
        public CatalogueView Catalogue { get; private set; }
        public PartPanelView PartPanel { get; private set; }
        public PartPanelView HoverCard { get; private set; }
        public EngineeringView Engineering { get; private set; }
        public SystemsHallView Systems { get; private set; }
        public StageStackView Stages { get; private set; }
        public ChecklistView Checklist { get; private set; }
        public OverlayView Overlay { get; private set; }
        public ChoiceMenuView Menu { get; private set; }
        public SheetView Sheet { get; private set; }
        public CraftBrowserView Browser { get; private set; }

        /// <summary>True once the document's tree is built and the panels are bound.</summary>
        public bool IsBound => _root != null;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_root != null)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            VisualElement screen = root?.Q("asm-root");
            if (screen == null)
            {
                return false;
            }

            Toolbar = new ToolbarView(screen);
            Catalogue = new CatalogueView(screen);
            PartPanel = new PartPanelView(UiFactory.Require<VisualElement>(screen, "part-panel"), true);
            HoverCard = new PartPanelView(UiFactory.Require<VisualElement>(screen, "hover-card"), false);
            Engineering = new EngineeringView(screen);
            Systems = new SystemsHallView(screen);
            Stages = new StageStackView(screen);
            Checklist = new ChecklistView(screen);
            Overlay = new OverlayView(screen);
            Menu = new ChoiceMenuView(screen);
            Sheet = new SheetView(screen);
            Browser = new CraftBrowserView(screen);
            _root = screen;
            KeyboardSafety.ButtonsNonFocusable(root);
            return true;
        }

        /// <summary>Hides every panel (<c>F2</c>); the overlay stays.</summary>
        public void SetPanelsHidden(bool hidden) => _root.EnableInClassList("asm-root--hidden", hidden);

        /// <summary>The panel's size in panel pixels.</summary>
        public Vector2 PanelSize => _root != null ? new Vector2(_root.resolvedStyle.width, _root.resolvedStyle.height) : Vector2.zero;

        /// <summary>True when the panel point is on a panel or control (the empty work area and the overlay are not).</summary>
        public bool IsOnPanel(Vector2 panelPosition)
        {
            if (_root?.panel == null)
            {
                return false;
            }

            VisualElement picked = _root.panel.Pick(panelPosition);
            return picked != null;
        }

        /// <summary>True while a modal layer is up — a choice menu, a confirm sheet or the craft browser.</summary>
        public bool IsModalOpen => _root != null && (Menu.IsOpen || Sheet.IsOpen || Browser.IsOpen);

        /// <summary>True while a text field (name, search, a sheet's field) has the keyboard.</summary>
        public bool HasTextFocus
        {
            get
            {
                Focusable focused = _root?.panel?.focusController?.focusedElement;
                return focused is VisualElement element && (element is TextField || element.GetFirstAncestorOfType<TextField>() != null);
            }
        }
    }
}

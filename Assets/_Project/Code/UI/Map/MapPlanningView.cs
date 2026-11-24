using System;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Map
{
    /// <summary>Every text the map's planning tools show, named once (the view's element table).</summary>
    public enum MapPlanningText
    {
        HoverTime, HoverAltitude, HoverSpeed,
        ObjectName, ObjectRadius, ObjectDistance, ObjectTarget,
        NodeTitle, NodeTag, NodeAt, NodeDeltaV, NodeBurn, NodeIgnition, NodeLoss, NodeAlert, NodeAdvisory, NodeChain, NodeResultTag,
        NodeResult1, NodeResult2, NodeResult3, NodeResult4,
        StripBurn,
        SiteName, SiteCoords, SiteGround, SiteSun, SiteRange, SitePass, SiteFootprint,
        NodeEngage,
        NodeEntry1, NodeEntry2, NodeEntry3, NodeEntry4, ObjectReturn,
        NodeSystems, HoverSystems,
    }

    /// <summary>The planning tools' styled regions (for state classes).</summary>
    public enum MapPlanningRegion
    {
        HoverCard, ObjectCard, ObjectSiteRow, NodePanel, NodeTag, NodeKeys, NodeAlert, NodeAdvisory, NodeOrbitEarlier, NodeOrbitLater,
        NodeResult1, NodeResult2, NodeResult3, NodeResult4, StripBurn, StripBurnDivider, NodeLoss, SiteCard, SiteFootprint, NodeEngage,
        NodeEntry, ObjectReturnRow,
        NodeSystems, HoverSystems,
    }

    /// <summary>The planning tools' buttons (the view raises them; the presenter decides).</summary>
    public enum MapPlanningButton
    {
        ObjectFocus, ObjectTarget, NodePrevious, NodeNext, NodeClose, OrbitEarlier, OrbitLater, Warp, Reset, Delete, Execute, ObjectSite, ObjectReturn,
    }

    /// <summary>
    /// The map's planning tools (planning UX §2.1 object card, §3.1 hover card, §3.2 gizmo, §3.4 node panel, §8 the strip's burn
    /// line), a passive view on the map overlay's document: cached elements, setters, and the player's intents as events (button
    /// clicks, a component field committed or reverted).
    /// </summary>
    public sealed class MapPlanningView : MonoBehaviour
    {
        static readonly string[] TextNames =
        {
            "hover-time", "hover-alt", "hover-speed",
            "object-name", "object-radius", "object-distance", "object-target",
            "node-title", "node-tag", "node-at", "node-dv", "node-burn", "node-ignition", "node-loss", "node-alert", "node-advisory", "node-chain", "node-result-tag",
            "node-result-1", "node-result-2", "node-result-3", "node-result-4",
            "strip-burn-text",
            "site-name", "site-coords", "site-ground", "site-sun", "site-range", "site-pass", "site-footprint",
            "node-engage",
            "node-entry-1", "node-entry-2", "node-entry-3", "node-entry-4", "object-return",
            "node-systems", "hover-systems",
        };

        static readonly string[] RegionNames =
        {
            "hover-card", "object-card", "object-site-row", "node-panel", "node-tag", "node-keys", "node-alert", "node-advisory", "node-orbit-earlier", "node-orbit-later",
            "node-result-1", "node-result-2", "node-result-3", "node-result-4", "strip-burn", "strip-burn-divider", "node-loss", "site-card", "site-footprint", "node-engage",
            "node-entry", "object-return-row",
            "node-systems", "hover-systems",
        };

        static readonly string[] ButtonNames =
        {
            "object-focus", "object-target", "node-prev", "node-next", "node-close", "node-orbit-earlier", "node-orbit-later", "node-warp", "node-reset", "node-delete", "node-execute", "object-site", "object-return",
        };

        static readonly string[] FieldNames = { "node-pro", "node-nrm", "node-rad" };

        [SerializeField] UIDocument _document;

        readonly Label[] _texts = new Label[TextNames.Length];
        readonly VisualElement[] _regions = new VisualElement[RegionNames.Length];
        readonly TextField[] _fields = new TextField[FieldNames.Length];
        VisualElement _root;
        GizmoElement _gizmo;
        CorridorGaugeElement _corridor;
        bool _bound;

        /// <summary>A button was clicked.</summary>
        public event Action<MapPlanningButton> ButtonClicked;

        /// <summary>A component field (0 prograde, 1 normal, 2 radial) was committed with its text (<c>Enter</c> or focus leaving it).</summary>
        public event Action<int, string> FieldCommitted;

        /// <summary>A component field was abandoned with <c>Esc</c> (the presenter rewrites its value).</summary>
        public event Action<int> FieldReverted;

        /// <summary>The overlay's size in panel pixels.</summary>
        public Vector2 PanelSize => _root != null ? new Vector2(_root.resolvedStyle.width, _root.resolvedStyle.height) : Vector2.zero;

        /// <summary>A component field has the keyboard (<c>KEYS TO FIELD</c>; the planning keys are the field's).</summary>
        public bool HasTextFocus
        {
            get
            {
                Focusable focused = _root?.panel?.focusController?.focusedElement;
                return focused is VisualElement element && (element is TextField || element.GetFirstAncestorOfType<TextField>() != null);
            }
        }

        /// <summary>True when the panel picks a UI element at <paramref name="panelPosition"/> (the HUD and the overlay share the panel).</summary>
        public bool IsOnPanel(Vector2 panelPosition) => _root?.panel != null && _root.panel.Pick(panelPosition) != null;

        public bool IsBound => _bound;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_bound)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            _root = root?.Q("map-root");
            if (_root == null || root.Q("node-panel") == null)
            {
                return false;
            }

            for (int i = 0; i < TextNames.Length; i++)
            {
                _texts[i] = root.Q<Label>(TextNames[i]) ?? throw new InvalidOperationException($"MapOverlay.uxml has no label '{TextNames[i]}'.");
            }

            for (int i = 0; i < RegionNames.Length; i++)
            {
                _regions[i] = root.Q(RegionNames[i]) ?? throw new InvalidOperationException($"MapOverlay.uxml has no element '{RegionNames[i]}'.");
            }

            for (int i = 0; i < ButtonNames.Length; i++)
            {
                var button = (MapPlanningButton)i;
                VisualElement element = root.Q(ButtonNames[i]) ?? throw new InvalidOperationException($"MapOverlay.uxml has no button '{ButtonNames[i]}'.");
                element.RegisterCallback<ClickEvent>(_ => ButtonClicked?.Invoke(button));
            }

            for (int i = 0; i < FieldNames.Length; i++)
            {
                int index = i;
                TextField field = root.Q<TextField>(FieldNames[i]) ?? throw new InvalidOperationException($"MapOverlay.uxml has no field '{FieldNames[i]}'.");
                field.isDelayed = true;
                field.RegisterCallback<KeyDownEvent>(e =>
                {
                    if (e.keyCode == KeyCode.Escape)
                    {
                        Revert(index);
                        e.StopPropagation();
                    }
                    else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                    {
                        FieldCommitted?.Invoke(index, field.value);
                        field.Blur();
                    }
                }, TrickleDown.TrickleDown);
                field.RegisterCallback<FocusOutEvent>(_ => FieldCommitted?.Invoke(index, field.value));
                _fields[i] = field;
            }

            _gizmo = new GizmoElement { name = "gizmo" };
            root.Q("gizmo-layer").Add(_gizmo);
            _corridor = new CorridorGaugeElement { name = "node-corridor" };
            root.Q("node-corridor-host").Add(_corridor);
            _bound = true;
            return true;
        }

        public void SetText(MapPlanningText id, string text) => _texts[(int)id].text = text;

        /// <summary>The node panel's corridor gauge (UX return-and-entry §7.2).</summary>
        public void SetCorridor(in CorridorGaugeState state) => _corridor.SetState(in state);

        public void SetTextClass(MapPlanningText id, string className, bool on) => _texts[(int)id].EnableInClassList(className, on);

        public void SetRegionClass(MapPlanningRegion region, string className, bool on) => _regions[(int)region].EnableInClassList(className, on);

        float _nodePanelMaxHeight = float.NaN;

        /// <summary>
        /// Keeps the node panel's top edge no higher than <paramref name="top"/> (panel pixels from the top; NaN: no limit): the panel stays on
        /// its bottom anchor with its height capped at the room above it, and its body scrolls (gate S6 blocker 4).
        /// </summary>
        public void SetNodePanelTopLimit(float top)
        {
            VisualElement panel = _regions[(int)MapPlanningRegion.NodePanel];
            float room = float.NaN;
            VisualElement parent = panel.parent;
            if (!float.IsNaN(top) && parent != null && parent.layout.height > 0)
            {
                // The bottom anchor does not move with the cap; world pixels to the parent's own (the HUD scale may scale the overlay).
                float scale = parent.worldBound.height / parent.layout.height;
                room = Mathf.Max(0f, (panel.worldBound.yMax - top) / (scale > 0 ? scale : 1f));
            }

            if (float.IsNaN(room) ? float.IsNaN(_nodePanelMaxHeight) : Mathf.Abs(room - _nodePanelMaxHeight) < 0.5f)
            {
                return;
            }

            _nodePanelMaxHeight = room;
            panel.style.maxHeight = float.IsNaN(room) ? new StyleLength(StyleKeyword.None) : new StyleLength(room);
        }

        /// <summary>Places a card's top-left corner at <paramref name="panelPosition"/>.</summary>
        public void SetRegionPosition(MapPlanningRegion region, Vector2 panelPosition) =>
            _regions[(int)region].style.translate = new Translate(panelPosition.x, panelPosition.y);

        /// <summary>Writes a component field's value (skipped while the player is typing in it).</summary>
        public void SetField(int index, string text)
        {
            TextField field = _fields[index];
            if (field.focusController?.focusedElement != field)
            {
                field.SetValueWithoutNotify(text);
            }
        }

        /// <summary>Abandons the entry in the focused component field, if one has the keyboard: reverted, then blurred (<c>Esc</c>).</summary>
        public void RevertFocusedField()
        {
            if (!(_root?.panel?.focusController?.focusedElement is VisualElement focused))
            {
                return;
            }

            for (int i = 0; i < _fields.Length; i++)
            {
                // The field or its inner text input (a TextField delegates its focus).
                if (_fields[i] != null && (_fields[i] == focused || _fields[i].Contains(focused)))
                {
                    Revert(i);
                    return;
                }
            }
        }

        void Revert(int index)
        {
            FieldReverted?.Invoke(index);
            _fields[index].Blur();
        }

        /// <summary>Rewrites a component field's value even while focused (after <c>Esc</c>).</summary>
        public void ResetField(int index, string text) => _fields[index].SetValueWithoutNotify(text);

        public void HideGizmo() => _gizmo.Hide();

        public void ShowGizmo(Vector2 centre, Vector2[] handles, int active, int hovered, Vector2 pull, Vector2 arrowEnd) =>
            _gizmo.Show(centre, handles, active, hovered, pull, arrowEnd);

        public void SetHoverDot(bool shown, Vector2 at) => _gizmo.SetHover(shown, at);
    }
}

using System;
using System.Collections.Generic;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Map
{
    /// <summary>Every text the map overlay shows, named once.</summary>
    public enum MapText
    {
        FocusName, ScaleLabel,
        StripStage, StripStagePercent, StripDeltaV, StripDeltaVTotal,
        StripSpeed, StripSpeedUnit, StripFrame, StripAltitude, StripAltitudeUnit, StripDatum, StripThrottle, StripHold,
    }

    /// <summary>
    /// The map overlay (UX spec §3), a passive view: markers over the map (a pool of glyph + label elements placed in
    /// panel coordinates), the focus read-out, the scale bar and the reduced flight strip with its mini attitude ball.
    /// </summary>
    public sealed class MapOverlayView : MonoBehaviour
    {
        static readonly string[] TextNames =
        {
            "focus-name", "scale-label",
            "strip-stage", "strip-stage-pct", "strip-dv", "strip-dv-total",
            "strip-speed", "strip-speed-unit", "strip-frame", "strip-alt", "strip-alt-unit", "strip-datum", "strip-thr", "strip-hold",
        };

        [SerializeField] UIDocument _document;

        readonly Label[] _texts = new Label[TextNames.Length];
        readonly List<Marker> _markers = new List<Marker>();
        VisualElement _root, _layer, _scaleLine;
        AttitudeBallElement _ball;
        bool _bound;

        /// <summary>The focus read-out was clicked (cycle the focus).</summary>
        public event Action FocusClicked;

        /// <summary>The overlay's size in panel pixels (what marker positions are placed in).</summary>
        public Vector2 PanelSize => _root != null ? new Vector2(_root.resolvedStyle.width, _root.resolvedStyle.height) : Vector2.zero;

        public bool TryBind()
        {
            if (_bound)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            _root = root?.Q("map-root");
            if (_root == null)
            {
                return false;
            }

            for (int i = 0; i < TextNames.Length; i++)
            {
                _texts[i] = root.Q<Label>(TextNames[i]) ?? throw new InvalidOperationException($"MapOverlay.uxml has no label '{TextNames[i]}'.");
            }

            _layer = root.Q("marker-layer");
            _scaleLine = root.Q("scale-line");
            root.Q("focus-block").RegisterCallback<ClickEvent>(_ => FocusClicked?.Invoke());
            _ball = new AttitudeBallElement { name = "mini-adi" };
            _ball.style.flexGrow = 1;
            root.Q("mini-adi-host").Add(_ball);
            KeyboardSafety.ButtonsNonFocusable(root);
            KeyboardSafety.NoTabNavigation(root);
            _bound = true;
            return true;
        }

        public void SetVisible(bool visible) => _root.EnableInClassList("map-root--hidden", !visible);

        public void SetText(MapText id, string text) => _texts[(int)id].text = text;

        public void SetBall(in BallPose pose) => _ball.SetPose(pose);

        public void SetScaleBar(float width) => _scaleLine.style.width = width;

        /// <summary>Shows <paramref name="count"/> markers, building more when needed.</summary>
        public void SetMarkerCount(int count)
        {
            while (_markers.Count < count)
            {
                var marker = new Marker();
                _layer.Add(marker.Root);
                _markers.Add(marker);
            }

            for (int i = 0; i < _markers.Count; i++)
            {
                _markers[i].SetShown(i < count);
            }
        }

        public void SetMarkerPosition(int index, Vector2 panelPosition) =>
            _markers[index].Root.style.translate = new Translate(panelPosition.x, panelPosition.y);

        public void SetMarkerGlyph(int index, MapGlyph glyph, string styleClass) => _markers[index].SetGlyph(glyph, styleClass);

        public void SetMarkerText(int index, string label, string sub)
        {
            Marker marker = _markers[index];
            marker.Label.text = label;
            marker.Sub.text = sub;
            marker.Sub.EnableInClassList("marker-sub--none", string.IsNullOrEmpty(sub));
        }

        public void SetMarkerTextShown(int index, bool shown) => _markers[index].Text.EnableInClassList("marker-text--hidden", !shown);

        /// <summary>Fades a marker (glyph and words) near an open gizmo.</summary>
        public void SetMarkerFaded(int index, bool faded) => _markers[index].Root.EnableInClassList("marker--faded", faded);

        /// <summary>One pooled marker: a glyph at the anchor, a label and a sub-label beside it.</summary>
        sealed class Marker
        {
            string _class;
            bool _shown = true;

            public Marker()
            {
                Root = new VisualElement { pickingMode = PickingMode.Ignore };
                Root.AddToClassList("marker");
                Glyph = new MapGlyphElement();
                Glyph.AddToClassList("marker-glyph");
                Root.Add(Glyph);
                Text = new VisualElement { pickingMode = PickingMode.Ignore };
                Text.AddToClassList("marker-text");
                Label = new Label { pickingMode = PickingMode.Ignore };
                Label.AddToClassList("marker-label");
                Sub = new Label { pickingMode = PickingMode.Ignore };
                Sub.AddToClassList("marker-sub");
                Text.Add(Label);
                Text.Add(Sub);
                Root.Add(Text);
            }

            public VisualElement Root { get; }
            public MapGlyphElement Glyph { get; }
            public VisualElement Text { get; }
            public Label Label { get; }
            public Label Sub { get; }

            public void SetShown(bool shown)
            {
                if (shown != _shown)
                {
                    _shown = shown;
                    Root.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }

            public void SetGlyph(MapGlyph glyph, string styleClass)
            {
                Glyph.SetGlyph(glyph);
                if (!ReferenceEquals(styleClass, _class))
                {
                    if (_class != null)
                    {
                        Root.RemoveFromClassList(_class);
                    }

                    _class = styleClass;
                    Root.AddToClassList(styleClass);
                }
            }
        }
    }
}

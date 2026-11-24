using System;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Hud
{
    /// <summary>Every text the landing instruments show, named once (the view's element table).</summary>
    public enum LandingHudText
    {
        HsValue, HsUnit, TtiValue, Landed, RdrBody, RdrBig, RdrBigUnit, RdrKey, RdrValue, RdrUnit, StopValue, StopUnit, StopIgnition,
        HvrValue, SiteValue, LegsWord, SurfaceBody, SurfaceLanded, SurfacePosition, SurfaceSun, SurfaceParent, SurfaceLiftOff, ClrValue, ClrUnit, ClrRange,
        PadTarget, PadWhen, PadPlane,
        SurfaceReturn,
        StopFrame, SlopeValue,
    }

    /// <summary>The landing instruments' styled regions (for state classes).</summary>
    public enum LandingHudRegion
    {
        SurfaceRows, Landed, AltitudeBlock, LandingBlock, StopRow, StopIgnition, SiteRow, ContactChip, VsValue, StopGauge, SurfaceBlock, OrbitBlock,
        SurfaceSun, ClrRow,
        PadBlock, SurfaceReturn,
        SlopeRow, StopGlyph,
    }

    /// <summary>
    /// The landing instruments on the flight HUD (planning UX §7.1–§7.3), a passive view on the HUD's document: the surface column in the
    /// speed block (HS, TTI, LANDED), RDR in the altitude block (primary or secondary), the landing block (STOP with its gauge and
    /// <c>IGN in</c>, HVR, SITE, LEGS with the contact light), the cross-pointer over the ADI and the site mark in the world view. Cached
    /// elements and setters only.
    /// </summary>
    public sealed class LandingHudView : MonoBehaviour
    {
        static readonly string[] TextNames =
        {
            "hs-value", "hs-unit", "tti-value", "landed-line", "rdr-body", "rdr-big", "rdr-big-unit", "rdr-key", "rdr-value", "rdr-unit",
            "stop-value", "stop-unit", "stop-ign", "hvr-value", "site-value", "legs-word", "surface-body", "surface-landed", "surface-position",
            "surface-sun", "surface-parent", "surface-liftoff", "clr-value", "clr-unit", "clr-range",
            "pad-target", "pad-when", "pad-plane",
            "surface-return",
            "stop-frame", "slope-value",
        };

        static readonly string[] RegionNames =
        {
            "surface-rows", "landed-line", "altitude-block", "landing-block", "stop-row", "stop-ign", "site-row", "contact-chip", "vs-value",
            "stop-gauge-host", "surface-block", "orbit-block", "surface-sun", "clr-row",
            "pad-block", "surface-return",
            "slope-row", "stop-glyph",
        };

        [SerializeField] UIDocument _document;

        readonly Label[] _texts = new Label[TextNames.Length];
        readonly VisualElement[] _regions = new VisualElement[RegionNames.Length];
        GaugeElement _stopGauge;
        LegGlyphsElement _legs;
        CrossPointerElement _crossPointer;
        SiteMarkElement _site;
        VisualElement _root;
        bool _bound;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_bound)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            if (root == null || root.Q("landing-block") == null)
            {
                return false;
            }

            for (int i = 0; i < TextNames.Length; i++)
            {
                _texts[i] = root.Q<Label>(TextNames[i]) ?? throw new InvalidOperationException($"FlightHud.uxml has no label '{TextNames[i]}'.");
            }

            for (int i = 0; i < RegionNames.Length; i++)
            {
                _regions[i] = root.Q(RegionNames[i]) ?? throw new InvalidOperationException($"FlightHud.uxml has no element '{RegionNames[i]}'.");
            }

            _stopGauge = new GaugeElement(GaugeOrientation.Horizontal) { name = "stop-gauge" };
            _stopGauge.AddToClassList("stop-gauge");
            _stopGauge.style.flexGrow = 1;
            _regions[(int)LandingHudRegion.StopGauge].Add(_stopGauge);

            _legs = new LegGlyphsElement { name = "legs" };
            _legs.style.flexGrow = 1;
            root.Q("legs-host").Add(_legs);

            _crossPointer = new CrossPointerElement { name = "cross-pointer" };
            _crossPointer.AddToClassList("cross-pointer");
            _crossPointer.style.position = Position.Absolute;
            _crossPointer.style.left = 0;
            _crossPointer.style.right = 0;
            _crossPointer.style.top = 0;
            _crossPointer.style.bottom = 0;
            _crossPointer.style.display = DisplayStyle.None;
            root.Q("adi-host").Add(_crossPointer);

            Button padWarp = root.Q<Button>("pad-warp") ?? throw new InvalidOperationException("FlightHud.uxml has no button 'pad-warp'.");
            padWarp.clicked += () => PadWarpClicked?.Invoke();
            KeyboardSafety.NonFocusable(padWarp);

            _root = root.Q("hud-root");
            _site = new SiteMarkElement { name = "site-mark" };
            _root.Insert(0, _site);
            _bound = true;
            return true;
        }

        /// <summary>The pad's <c>[Warp to window ;]</c> pressed (UX return-and-entry §5.3).</summary>
        public event Action PadWarpClicked;

        /// <summary>The HUD root's size in panel pixels (the site mark's coordinate space).</summary>
        public Vector2 PanelSize => _root != null ? new Vector2(_root.resolvedStyle.width, _root.resolvedStyle.height) : Vector2.zero;

        public void SetText(LandingHudText id, string text) => _texts[(int)id].text = text;

        public void SetTextClass(LandingHudText id, string className, bool on) => _texts[(int)id].EnableInClassList(className, on);

        public void SetRegionClass(LandingHudRegion region, string className, bool on) => _regions[(int)region].EnableInClassList(className, on);

        /// <summary>The STOP gauge's fill, STOP / RDR (clamped to the bar).</summary>
        public void SetStopGauge(float fraction) => _stopGauge.SetValues(fraction, float.NaN);

        public void SetStopGaugeClass(string className, bool on) => _stopGauge.EnableInClassList(className, on);

        public void SetLegCount(int count) => _legs.SetCount(count);

        public void SetLeg(int index, LegGlyph glyph, float azimuth, float fraction) => _legs.SetLeg(index, glyph, azimuth, fraction);

        public void SetCrossPointerVisible(bool visible) => _crossPointer.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        public void SetCrossPointer(float forward, float lateral) => _crossPointer.SetDeflection(forward, lateral);

        public void SetSiteShown(bool shown) => _site.SetShown(shown);

        public void SetSiteMark(Vector2 panel, float ringRadius, float reachRadius) => _site.SetMark(panel, ringRadius, reachRadius);

        public void SetSiteLabel(string text) => _site.SetLabel(text);

        public void SetSiteDropLine(bool shown, Vector2 top) => _site.SetDropLine(shown, top);

        public void SetSiteLabelBounds(float right, float bottom) => _site.SetLabelBounds(right, bottom);
    }
}

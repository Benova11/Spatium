using System;
using UnityEngine;
using Spatium.UI.Elements;
using UnityEngine.UIElements;

namespace Spatium.UI.Hud
{
    /// <summary>Every text the HUD's planning additions show, named once (the view's element table).</summary>
    public enum PlanningHudText
    {
        WarpNext, VInfValue, VInfUnit, SoiValue,
        TargetName, TargetDistance, TargetDistanceUnit, TargetInclination, TargetPhase, TargetAscending, TargetDescending, TargetEncounter, TargetTag,
        BurnLine, BurnDetail, BurnCountdown, BurnError, BurnStage,
    }

    /// <summary>The HUD's planning regions (for state classes).</summary>
    public enum PlanningHudRegion
    {
        WarpNext, VInfRow, TargetBlock, TargetPhaseRow, BurnBlock, BurnCountdown, BurnBar, BurnError, BurnStage,
    }

    /// <summary>
    /// The flight HUD's planning additions (planning UX §2.2 TARGET block, §4.2 BURN block, §5.1 the ladder's <c>next:</c>,
    /// §5.2 the ORBIT block's v∞ and SOI rows), a passive view on the HUD's own document: cached elements and setters.
    /// </summary>
    public sealed class PlanningHudView : MonoBehaviour
    {
        static readonly string[] TextNames =
        {
            "warp-next", "vinf-value", "vinf-unit", "soi-value",
            "target-name", "target-dist", "target-dist-unit", "target-inc", "target-phase", "target-an", "target-dn", "target-encounter", "target-tag",
            "burn-line", "burn-detail", "burn-countdown", "burn-error", "burn-stage",
        };

        static readonly string[] RegionNames =
        {
            "warp-next", "vinf-row", "target-block", "target-phase-row", "burn-block", "burn-countdown", "burn-bar-host", "burn-error", "burn-stage",
        };

        [SerializeField] UIDocument _document;

        readonly Label[] _texts = new Label[TextNames.Length];
        readonly VisualElement[] _regions = new VisualElement[RegionNames.Length];
        GaugeElement _burnBar;
        bool _bound;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_bound)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            if (root == null || root.Q("target-block") == null)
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

            _burnBar = new GaugeElement(GaugeOrientation.Horizontal) { name = "burn-bar" };
            _burnBar.style.flexGrow = 1;
            _regions[(int)PlanningHudRegion.BurnBar].Add(_burnBar);
            _bound = true;
            return true;
        }

        public void SetText(PlanningHudText id, string text) => _texts[(int)id].text = text;

        public void SetTextClass(PlanningHudText id, string className, bool on) => _texts[(int)id].EnableInClassList(className, on);

        public void SetRegionClass(PlanningHudRegion region, string className, bool on) => _regions[(int)region].EnableInClassList(className, on);

        /// <summary>The burn's bar: the Δv to go over the plan, 0..1.</summary>
        public void SetBurnBar(float fraction) => _burnBar.SetValues(Mathf.Clamp01(fraction), float.NaN);
    }
}

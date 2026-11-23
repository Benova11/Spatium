using System;
using System.Collections.Generic;
using Spatium.UI.Elements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spatium.UI.Hud
{
    /// <summary>Every text the flight HUD shows, named once (the view's element table).</summary>
    public enum HudText
    {
        Met, Utc, WarpRate, WarpReason,
        OrbitBody, ApValue, ApUnit, ApTime, PeValue, PeUnit, PeTime, IncValue, IncUnit, PerValue,
        DvTotal, StageActionText,
        SpeedFrame, SpeedBody, SpeedValue, SpeedUnit, VsValue, VsUnit,
        AltDatum, AltBody, AltValue, AltUnit,
        ThrValue, TwrValue, AccValue,
        HdgValue, PitValue, RolValue,
        AlertLevel, AlertText, AlertBadge,
        MachValue, QValue, AoaValue, AoaUnit, MaxQValue, ThrReason, LoadValue, LoadUnit, MaxQKey,
        TwrBody,

        /// <summary>The save indicator at the right of the UTC line (living-vehicle UX §11.2: <c>SAVED  quicksave</c>).</summary>
        SaveStatus,
    }

    /// <summary>The flight HUD's styled regions (for state classes).</summary>
    public enum HudRegion
    {
        Root, AlertLine, AlertBadge, WarpReason, StageAction, SpeedFrameTag, AscentChip, AlertAction,
        AirRows, MaxQRow, ThrReason, OrbitBlock,
    }

    /// <summary>
    /// The flight HUD (UX spec §2), a passive view (rules §6): holds the <see cref="UIDocument"/>, caches its elements once,
    /// and exposes setters and the player's intents (clicks, throttle drag) as events. Builds the repeated rows (warp
    /// rungs, hold chips, stage rows) when asked; makes no decisions.
    /// </summary>
    public sealed class FlightHudView : MonoBehaviour, Spatium.UI.Settings.IDisplayPanel, IHudColumnBounds
    {
        static readonly string[] TextNames =
        {
            "met", "utc", "warp-rate", "warp-reason",
            "orbit-body", "ap-value", "ap-unit", "ap-time", "pe-value", "pe-unit", "pe-time", "inc-value", "inc-unit", "per-value",
            "dv-total", "stage-action-text",
            "speed-frame", "speed-body", "speed-value", "speed-unit", "vs-value", "vs-unit",
            "alt-datum", "alt-body", "alt-value", "alt-unit",
            "thr-value", "twr-value", "acc-value",
            "hdg-value", "pit-value", "rol-value",
            "alert-level", "alert-text", "alert-badge",
            "mach-value", "q-value", "aoa-value", "aoa-unit", "maxq-value", "thr-reason", "load-value", "load-unit", "maxq-key",
            "twr-body",
            "save-status",
        };

        static readonly string[] RegionNames =
        {
            "hud-root", "alert-line", "alert-badge", "warp-reason", "stage-action", "speed-frame", "ascent-chip", "alert-action",
            "air-rows", "maxq-row", "thr-reason", "orbit-block",
        };

        [SerializeField] UIDocument _document;

        readonly Label[] _texts = new Label[TextNames.Length];
        readonly VisualElement[] _regions = new VisualElement[RegionNames.Length];
        readonly List<Label> _rungs = new List<Label>();
        readonly List<Label> _chips = new List<Label>();
        readonly List<StageRow> _stageRows = new List<StageRow>();
        VisualElement _root, _ladder, _chipRow, _stageList, _frameSrf, _frameOrb;
        AttitudeBallElement _ball;
        GaugeElement _throttle;
        GaugeElement _load;
        int _pointerOver;
        bool _bound;

        /// <summary>A warp rung was clicked (its index).</summary>
        public event Action<int> RungClicked;

        /// <summary>A hold chip was clicked (its index).</summary>
        public event Action<int> HoldClicked;

        /// <summary>The alert line's action (revert to launch, on the vehicle-lost warning) was clicked.</summary>
        public event Action AlertActionClicked;

        /// <summary>The frame toggle was clicked.</summary>
        public event Action FrameToggleClicked;

        /// <summary>The throttle gauge was pressed or dragged (the throttle at the pointer, 0..1).</summary>
        public event Action<float> ThrottleDragged;

        /// <summary>The pointer is over a HUD panel (an "active" cue for the recede, spec §2.4).</summary>
        public bool PointerOverHud => _pointerOver > 0;

        /// <summary>Binds to the document once it has built its tree; false until it has.</summary>
        public bool TryBind()
        {
            if (_bound)
            {
                return true;
            }

            VisualElement root = _document != null ? _document.rootVisualElement : null;
            if (root == null || root.Q("hud-root") == null)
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

            _ladder = root.Q("warp-ladder");
            _chipRow = root.Q("hold-chips");
            _stageList = root.Q("stage-rows");
            _frameSrf = root.Q("frame-srf");
            _frameOrb = root.Q("frame-orb");
            root.Q("frame-toggle").RegisterCallback<ClickEvent>(_ => FrameToggleClicked?.Invoke());
            _regions[(int)HudRegion.SpeedFrameTag].RegisterCallback<ClickEvent>(_ => FrameToggleClicked?.Invoke());
            _regions[(int)HudRegion.AlertAction].RegisterCallback<ClickEvent>(_ => AlertActionClicked?.Invoke());
            _root = root.Q("hud-root");
            _rightColumn = root.Q("right-column");
            new GlossaryLine(root.Q<Label>("glossary-line")).Attach(root);

            _ball = new AttitudeBallElement { name = "adi" };
            _ball.style.flexGrow = 1;
            root.Q("adi-host").Add(_ball);

            _throttle = new GaugeElement(GaugeOrientation.Vertical) { name = "throttle" };
            _throttle.style.flexGrow = 1;
            VisualElement throttleHost = root.Q("throttle-host");
            throttleHost.Add(_throttle);
            throttleHost.RegisterCallback<PointerDownEvent>(e => { throttleHost.CapturePointer(e.pointerId); Drag(throttleHost, e.localPosition); });
            throttleHost.RegisterCallback<PointerMoveEvent>(e => { if (throttleHost.HasPointerCapture(e.pointerId)) Drag(throttleHost, e.localPosition); });
            throttleHost.RegisterCallback<PointerUpEvent>(e => throttleHost.ReleasePointer(e.pointerId));

            _load = new GaugeElement(GaugeOrientation.Horizontal) { name = "load-bar" };
            _load.AddToClassList("load-bar");
            root.Q("load-bar-host").Add(_load);

            root.Query(className: "panel").ForEach(panel =>
            {
                panel.RegisterCallback<PointerEnterEvent>(_ => _pointerOver++);
                panel.RegisterCallback<PointerLeaveEvent>(_ => _pointerOver = Math.Max(0, _pointerOver - 1));
            });

            KeyboardSafety.ButtonsNonFocusable(root);
            KeyboardSafety.NoTabNavigation(root);
            _bound = true;
            return true;
        }

        public void SetText(HudText id, string text) => _texts[(int)id].text = text;

        public void SetTooltip(HudText id, string text) => _texts[(int)id].tooltip = text;

        public void SetTextClass(HudText id, string className, bool on) => _texts[(int)id].EnableInClassList(className, on);

        public void SetRegionClass(HudRegion region, string className, bool on) => _regions[(int)region].EnableInClassList(className, on);

        /// <summary>Sets a region's text when it is a label (the PROG chip).</summary>
        public void SetRegionText(HudRegion region, string text)
        {
            if (_regions[(int)region] is Label label)
            {
                label.text = text;
            }
        }

        public void SetBall(in BallPose pose) => _ball.SetPose(pose);

        VisualElement _rightColumn;

        public float RightColumnBottom => _rightColumn != null && _rightColumn.panel != null ? _rightColumn.worldBound.yMax : float.NaN;

        /// <summary>The HUD's size in panel pixels.</summary>
        public Vector2 PanelSize => _root?.parent != null ? new Vector2(_root.parent.resolvedStyle.width, _root.parent.resolvedStyle.height) : Vector2.zero;

        /// <summary>The HUD's scale (living-vehicle UX §12: HUD scale): its safe area scaled inside the root, the panel asset untouched.</summary>
        public void SetHudScale(float scale)
        {
            _scaled ??= new ScaledBox(_root.Q("hud-safe"), _root, SafeMargin);
            _scaled.SetScale(scale);
        }

        /// <summary>The safe area's inset at 100 % (hud.uss <c>.hud-safe</c>: <c>--margin-safe</c>).</summary>
        const float SafeMargin = 24f;

        ScaledBox _scaled;

        /// <summary>High-contrast panels (UX §12): near-opaque plates.</summary>
        public void SetHighContrast(bool on) => _root?.EnableInClassList("hud-root--high-contrast", on);

        /// <summary>Reduce motion (UX §12): the HUD's fades are instant.</summary>
        public void SetReduceMotion(bool on) => _root?.EnableInClassList("hud--reduce-motion", on);

        /// <summary>Insets the whole HUD from the panel's left and right edges (the 16:9 box on wide screens).</summary>
        public void SetSideInset(float horizontal)
        {
            _root.style.left = horizontal;
            _root.style.right = horizontal;
        }

        public void SetThrottle(float actual, float command) => _throttle.SetValues(actual, command);

        /// <summary>
        /// The load-margin bar: the worst connection's load over its failure load, 0..1 (NaN or 0 shows an empty bar), with
        /// a tick at <paramref name="designLimit"/> (the design limit as a fraction of failure).
        /// </summary>
        public void SetLoad(float fraction, float designLimit) =>
            _load.SetValues(float.IsNaN(fraction) ? 0f : Mathf.Clamp01(fraction), designLimit);

        public void SetLoadClass(string className, bool on) => _load.EnableInClassList(className, on);

        public void SetFrame(bool surface)
        {
            _frameSrf.EnableInClassList("segment--active", surface);
            _frameOrb.EnableInClassList("segment--active", !surface);
        }

        /// <summary>Builds the warp ladder: one rung per label, a divider after <paramref name="dividerAfter"/>.</summary>
        public void BuildRungs(IReadOnlyList<string> labels, int dividerAfter)
        {
            _ladder.Clear();
            _rungs.Clear();
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                var rung = new Label(labels[i]);
                rung.AddToClassList("rung");
                rung.RegisterCallback<ClickEvent>(_ => RungClicked?.Invoke(index));
                _ladder.Add(rung);
                _rungs.Add(rung);
                if (i == dividerAfter)
                {
                    var divider = new VisualElement();
                    divider.AddToClassList("rung-divider");
                    _ladder.Add(divider);
                }
            }
        }

        public void SetRungClass(int index, string className, bool on) => _rungs[index].EnableInClassList(className, on);

        public void BuildHoldChips(IReadOnlyList<string> labels)
        {
            _chipRow.Clear();
            _chips.Clear();
            for (int i = 0; i < labels.Count; i++)
            {
                int index = i;
                var chip = new Label(labels[i]);
                chip.AddToClassList("chip");
                chip.RegisterCallback<ClickEvent>(_ => HoldClicked?.Invoke(index));
                _chipRow.Add(chip);
                _chips.Add(chip);
            }
        }

        public void SetChipClass(int index, string className, bool on) => _chips[index].EnableInClassList(className, on);

        /// <summary>How many hold chips are built (0 before the presenter's first frame).</summary>
        public int HoldChipCount => _chips.Count;

        /// <summary>Shows <paramref name="count"/> stage rows (building more when needed).</summary>
        public void SetStageRowCount(int count)
        {
            while (_stageRows.Count < count)
            {
                var row = new StageRow();
                _stageList.Add(row.Root);
                _stageRows.Add(row);
            }

            for (int i = 0; i < _stageRows.Count; i++)
            {
                // A class, not an inline style: inline display would override the recede rules in hud.uss.
                _stageRows[i].Root.EnableInClassList("stage-row--unused", i >= count);
            }
        }

        public void SetStageRow(int index, string label, string percent, string deltaV, string deltaVUnit, string burn)
        {
            StageRow row = _stageRows[index];
            row.Label.text = label;
            row.Percent.text = percent;
            row.DeltaV.text = deltaV;
            row.DeltaVUnit.text = deltaVUnit;
            row.Burn.text = burn;
        }

        /// <summary>The stage's engine state column (<c>R3</c>, <c>OFF R2</c>, <c>OUT</c>).</summary>
        public void SetStageEngines(int index, string text) => _stageRows[index].Engines.text = text;

        public void SetStageEnginesClass(int index, string className, bool on) => _stageRows[index].Engines.EnableInClassList(className, on);

        public void SetStageBar(int index, float fraction) => _stageRows[index].Bar.SetValues(fraction, float.NaN);

        public void SetStageRowClass(int index, string className, bool on) => _stageRows[index].Root.EnableInClassList(className, on);

        void Drag(VisualElement host, Vector2 local)
        {
            float fraction = 1f - local.y / Mathf.Max(1f, host.contentRect.height);
            ThrottleDragged?.Invoke(Mathf.Clamp01(fraction));
        }

        /// <summary>One stage row: pointer, label, propellant bar, percent, Δv, burn time, engine state.</summary>
        sealed class StageRow
        {
            public StageRow()
            {
                Root = new VisualElement();
                Root.AddToClassList("stage-row");
                Root.Add(Make("stage-pointer", ">"));
                Label = Make("stage-label t-label", string.Empty);
                Root.Add(Label);
                Bar = new GaugeElement(GaugeOrientation.Horizontal);
                Bar.AddToClassList("stage-bar");
                Root.Add(Bar);
                Percent = Make("stage-pct t-mono-caption", string.Empty);
                Root.Add(Percent);
                DeltaV = Make("stage-dv t-mono-caption", string.Empty);
                Root.Add(DeltaV);
                DeltaVUnit = Make("t-caption unit", string.Empty);
                Root.Add(DeltaVUnit);
                Burn = Make("stage-burn t-mono-caption", string.Empty);
                Root.Add(Burn);
                Engines = Make("stage-engines t-mono-caption", string.Empty);
                Root.Add(Engines);
            }

            public VisualElement Root { get; }
            public Label Label { get; }
            public GaugeElement Bar { get; }
            public Label Percent { get; }
            public Label DeltaV { get; }
            public Label DeltaVUnit { get; }
            public Label Burn { get; }
            public Label Engines { get; }

            static Label Make(string classes, string text)
            {
                var label = new Label(text);
                foreach (string c in classes.Split(' '))
                {
                    label.AddToClassList(c);
                }

                return label;
            }
        }
    }
}

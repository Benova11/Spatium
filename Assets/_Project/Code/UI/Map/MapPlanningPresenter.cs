using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Map;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;
using Spatium.UI.Hud;
using UnityEngine;

namespace Spatium.UI.Map
{
    /// <summary>
    /// Drives <see cref="MapPlanningView"/> (planning UX §2.1, §3.1–3.5, §8): the hover card, the gizmo, the object card, the
    /// node panel (components, Δv of available with the stages used, the per-stage burn, ignition lead, ignitions left, the
    /// finite-burn loss, the shortfall / long-burn cautions and the staging advisory, the RESULT rows) and the strip's burn line;
    /// turns the view's buttons and fields into <see cref="IPlanningCommands"/>. Strings are rebuilt only when a value changed.
    /// </summary>
    public sealed class MapPlanningPresenter : IFramePresenter
    {
        const float CardOffset = 14f;

        readonly MapPlanningView _view;
        readonly IPlanningReadModel _planning;
        readonly IUnitFormatter _format;
        readonly MapPlanningCommands _commands;
        readonly ISolarSystem _system;
        readonly IFlightHudModel _hud;
        readonly IMapReadModel _map;

        readonly NodeResultRows _rows;
        readonly Vector2[] _handles = new Vector2[6];
        readonly FormattedValue[] _components = { new FormattedValue(), new FormattedValue(), new FormattedValue() };
        readonly FormattedValue _hoverClock = new FormattedValue(), _hoverIn = new FormattedValue(), _hoverAlt = new FormattedValue(), _hoverSpeed = new FormattedValue();
        readonly FormattedValue _radius = new FormattedValue(), _distance = new FormattedValue();
        readonly FormattedValue _at = new FormattedValue(), _in = new FormattedValue(), _tag = new FormattedValue();
        readonly FormattedValue _dv = new FormattedValue(), _available = new FormattedValue(), _burn = new FormattedValue(), _ignition = new FormattedValue();
        readonly FormattedValue _loss = new FormattedValue(), _share = new FormattedValue(), _shortfall = new FormattedValue(), _needs = new FormattedValue();
        readonly FormattedValue[] _segments = { new FormattedValue(), new FormattedValue(), new FormattedValue(), new FormattedValue() };
        readonly FormattedValue _stripIn = new FormattedValue(), _stripDv = new FormattedValue();

        bool _initialised;
        // The regions' states as the layout ships them (MapOverlay.uxml): hidden cards, panel, cautions; the loss row shown.
        bool _lastHover, _lastCard, _lastPanel, _lastStrip, _lastAlert, _lastAdvisory, _lastLoss = true;
        bool _lastOpen = true, _lastKeys, _lastResultWarning;
        int _lastNodeId = -1, _lastNodeCount = -1, _lastState = -1, _lastIgnitions = int.MinValue, _lastSegments = -1, _lastStripNumber = -1;
        BodyId _lastCardBody;
        bool _lastCardTarget, _lastStripFiring;
        string _lastChain;
        int _lastChainVersion = -1;

        public MapPlanningPresenter(MapPlanningView view, IPlanningReadModel planning, IUnitFormatter format, MapPlanningCommands commands,
            ISolarSystem system, IFlightHudModel hud, IMapReadModel map)
        {
            _view = view;
            _planning = planning;
            _format = format;
            _commands = commands;
            _system = system;
            _hud = hud;
            _map = map;
            _rows = new NodeResultRows(format);
        }

        IMapInteraction Interaction => _commands.Interaction;

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            if (!_initialised)
            {
                _initialised = true;
                _view.ButtonClicked += OnButton;
                _view.FieldCommitted += OnFieldCommitted;
                _view.FieldReverted += OnFieldReverted;
            }

            if (!_commands.View.MapOpen)
            {
                _view.HideGizmo();
                _view.SetHoverDot(false, Vector2.zero);
                return;
            }

            Vector2 panel = _view.PanelSize;
            Vector2 viewport = _map.ViewportPixels;
            if (panel.x <= 0 || viewport.x <= 0)
            {
                return;
            }

            PresentGizmo(panel, viewport);
            PresentHover(panel, viewport);
            PresentObjectCard(panel, viewport);
            PresentNodePanel();
            PresentStrip();
        }

        Vector2 ToPanel(Vector2 screen, Vector2 panel, Vector2 viewport) => Spatium.UI.Elements.PanelPoint.ToPanel(screen, viewport, panel);

        void PresentGizmo(Vector2 panel, Vector2 viewport)
        {
            if (!Interaction.GizmoVisible)
            {
                _view.HideGizmo();
                return;
            }

            for (int i = 0; i < _handles.Length; i++)
            {
                _handles[i] = ToPanel(Interaction.Handle(i), panel, viewport);
            }

            _view.ShowGizmo(ToPanel(Interaction.GizmoCentre, panel, viewport), _handles, Interaction.ActiveHandle, Interaction.HoveredHandle,
                ToPanel(Interaction.ActiveHandlePull, panel, viewport), ToPanel(Interaction.DeltaVArrowEnd, panel, viewport));
        }

        void PresentHover(Vector2 panel, Vector2 viewport)
        {
            bool hover = Interaction.HasHover;
            if (hover != _lastHover)
            {
                _lastHover = hover;
                _view.SetRegionClass(MapPlanningRegion.HoverCard, "hover-card--none", !hover);
            }

            Vector2 at = ToPanel(Interaction.HoverScreen, panel, viewport);
            _view.SetHoverDot(hover, at);
            if (!hover)
            {
                return;
            }

            _view.SetRegionPosition(MapPlanningRegion.HoverCard, at + new Vector2(CardOffset, CardOffset));
            double until = Interaction.HoverTime - _planning.Now;
            bool clock = _format.MissionClock(_hud.MissionElapsed + until, _hoverClock) | _format.TimeTo(until, _hoverIn);
            if (clock)
            {
                _view.SetText(MapPlanningText.HoverTime, _hoverClock.Text + "   in " + _hoverIn.Text);
            }

            if (_format.Distance(Interaction.HoverAltitude, _hoverAlt))
            {
                _view.SetText(MapPlanningText.HoverAltitude, "ALT " + _hoverAlt.Text + " " + _hoverAlt.Unit + " (" + Interaction.HoverBody + ")");
            }

            if (_format.Speed(Interaction.HoverSpeed, _hoverSpeed))
            {
                _view.SetText(MapPlanningText.HoverSpeed, "SPD " + _hoverSpeed.Text + " " + _hoverSpeed.Unit + " ORB " + Interaction.HoverBody);
            }
        }

        void PresentObjectCard(Vector2 panel, Vector2 viewport)
        {
            bool card = Interaction.HasSelectedBody && Interaction.SelectedBodyOnScreen;
            if (card != _lastCard)
            {
                _lastCard = card;
                _view.SetRegionClass(MapPlanningRegion.ObjectCard, "object-card--none", !card);
            }

            if (!card)
            {
                return;
            }

            BodyId id = Interaction.SelectedBody;
            CelestialBodyDefinition body = _system.Bodies.Get(id);
            // Beside the body, kept inside the panel.
            Vector2 at = ToPanel(Interaction.SelectedBodyScreen, panel, viewport) + new Vector2(CardOffset, CardOffset);
            _view.SetRegionPosition(MapPlanningRegion.ObjectCard, new Vector2(Mathf.Clamp(at.x, 24f, panel.x - 240f), Mathf.Clamp(at.y, 24f, panel.y - 200f)));
            bool target = _planning.Target.Kind == TargetKind.Body && _planning.Target.Body == id;
            if (id != _lastCardBody || target != _lastCardTarget)
            {
                _lastCardBody = id;
                _lastCardTarget = target;
                _view.SetText(MapPlanningText.ObjectName, body.Name.ToUpperInvariant());
                _view.SetText(MapPlanningText.ObjectTarget, target ? PlanningText.ClearTarget : PlanningText.SetTarget);
            }

            if (_format.Distance(body.Radius, _radius))
            {
                _view.SetText(MapPlanningText.ObjectRadius, _radius.Text + " " + _radius.Unit);
            }

            double distance = double.NaN;
            if (!_planning.ReferenceBody.IsNone)
            {
                Vector3d bodyPosition = id == _planning.ReferenceBody ? Vector3d.Zero
                    : _system.Ephemeris.StateRelativeTo(id, _planning.ReferenceBody, _planning.Now).Position;
                distance = (bodyPosition - _planning.VehiclePosition).Magnitude;
            }

            if (_format.Distance(distance, _distance))
            {
                _view.SetText(MapPlanningText.ObjectDistance, _distance.Text + " " + _distance.Unit);
            }
        }

        void PresentNodePanel()
        {
            int index = _planning.SelectedIndex;
            bool panel = index >= 0;
            if (panel != _lastPanel)
            {
                _lastPanel = panel;
                _view.SetRegionClass(MapPlanningRegion.NodePanel, "node-panel--none", !panel);
            }

            bool keys = _view.HasTextFocus;
            if (keys != _lastKeys)
            {
                _lastKeys = keys;
                _view.SetRegionClass(MapPlanningRegion.NodeKeys, "node-keys--none", !keys);
            }

            if (!panel)
            {
                _lastNodeId = -1;
                return;
            }

            PlanningNodeReadout node = _planning.Nodes[index];
            bool nodeChanged = node.Id != _lastNodeId || _planning.Nodes.Count != _lastNodeCount;
            if (nodeChanged)
            {
                _lastNodeId = node.Id;
                _lastNodeCount = _planning.Nodes.Count;
                _lastState = -1;
                _view.SetText(MapPlanningText.NodeTitle, PlanningText.Manoeuvre + " " + (index + 1) + " of " + _planning.Nodes.Count);
            }

            PresentStateTag(node);
            PresentWhen(node);
            PresentComponents(node, nodeChanged);
            PresentBurnRows(node, nodeChanged);
            PresentResult(node, nodeChanged);

            bool open = node.OnClosedPath;
            if (open != _lastOpen)
            {
                _lastOpen = open;
                _view.SetRegionClass(MapPlanningRegion.NodeOrbitEarlier, "chip--dimmed", !open);
                _view.SetRegionClass(MapPlanningRegion.NodeOrbitLater, "chip--dimmed", !open);
            }
        }

        void PresentStateTag(PlanningNodeReadout node)
        {
            int state = (int)node.State;
            bool timed = node.State == ManoeuvreNodeState.Imminent;
            bool changed = timed && _format.TimeTo(System.Math.Max(0.0, node.IgnitionTime - _planning.Now), _tag);
            if (state != _lastState || changed)
            {
                _lastState = state;
                _view.SetText(MapPlanningText.NodeTag, timed ? PlanningText.IgnitionIn + " " + _tag.Text : PlanningText.StateTag(node.State));
                _view.SetRegionClass(MapPlanningRegion.NodeTag, "node-tag--caution",
                    node.State == ManoeuvreNodeState.Missed || node.State == ManoeuvreNodeState.Invalid);
            }
        }

        void PresentWhen(PlanningNodeReadout node)
        {
            double until = node.Time - _planning.Now;
            bool changed = _format.MissionClock(_hud.MissionElapsed + until, _at) | _format.TimeTo(until, _in);
            if (changed)
            {
                _view.SetText(MapPlanningText.NodeAt, "at " + _at.Text + "   in " + _in.Text);
            }
        }

        void PresentComponents(PlanningNodeReadout node, bool force)
        {
            if (_format.DeltaVComponent(node.Prograde, _components[0]) || force) _view.SetField(0, _components[0].Text);
            if (_format.DeltaVComponent(node.Normal, _components[1]) || force) _view.SetField(1, _components[1].Text);
            if (_format.DeltaVComponent(node.Radial, _components[2]) || force) _view.SetField(2, _components[2].Text);
        }

        /// <summary>The <c>dv … of</c>, <c>burn</c>, <c>ign in</c> and <c>loss</c> rows and their cautions (UX §3.4, §4.4).</summary>
        void PresentBurnRows(PlanningNodeReadout node, bool force)
        {
            BurnEstimate burn = node.Burn;
            int segments = System.Math.Min(burn.SegmentCount, _segments.Length);
            bool changed = force || segments != _lastSegments;
            _lastSegments = segments;
            changed |= _format.Speed(node.DeltaV, _dv) | _format.DeltaV(burn.DeltaVAvailable, _available);
            if (changed)
            {
                _view.SetText(MapPlanningText.NodeDeltaV, "dv  " + _dv.Text + " " + _dv.Unit + "   of " + _available.Text + " " + _available.Unit
                                                          + (segments > 0 ? " (" + StageList(node, segments, ", ", true) + ")" : string.Empty));
            }

            bool burnChanged = force | _format.TimeTo(burn.BurnTime, _burn) | burn.IgnitionsLeft != _lastIgnitions;
            for (int i = 0; i < segments; i++)
            {
                burnChanged |= _format.TimeTo(node.Segments[i].BurnTime, _segments[i]);
            }

            if (burnChanged || changed)
            {
                _lastIgnitions = burn.IgnitionsLeft;
                string split = segments > 1 ? "   " + SegmentTimes(node, segments) : string.Empty;
                string ignitions = burn.IgnitionsLeft >= 0 ? "   ign " + burn.IgnitionsLeft + " left" : string.Empty;
                _view.SetText(MapPlanningText.NodeBurn, "burn  " + _burn.Text + split + ignitions);
            }

            if (_format.TimeTo(node.IgnitionTime - _planning.Now, _ignition) || force)
            {
                _view.SetText(MapPlanningText.NodeIgnition, "ign in  " + _ignition.Text + "   " + PlanningText.HalfDeltaV);
            }

            bool loss = burn.FiniteBurnLoss > 5.0;
            if (loss != _lastLoss)
            {
                _lastLoss = loss;
                _view.SetRegionClass(MapPlanningRegion.NodeLoss, "node-alert--none", !loss);
            }

            if (loss && (_format.DeltaV(burn.FiniteBurnLoss, _loss) | _format.Percent(burn.PeriodFraction, _share) || force))
            {
                _view.SetText(MapPlanningText.NodeLoss, "loss  est. " + _loss.Text + " " + _loss.Unit + "  " + PlanningText.FiniteBurn + _share.Text + "%" + PlanningText.OfTheOrbit);
            }

            PresentCautions(node, segments, force);
        }

        void PresentCautions(PlanningNodeReadout node, int segments, bool force)
        {
            BurnEstimate burn = node.Burn;
            string alert = null;
            if (node.State == ManoeuvreNodeState.Missed)
            {
                if (_format.TimeTo(_planning.Now - node.Time, _tag) || force || _lastAlertText == null)
                {
                    alert = PlanningText.Missed(_tag.Text);
                }
            }
            else if (node.State == ManoeuvreNodeState.Invalid)
            {
                EncounterReadout encounter = _planning.PlanEncounter;
                bool impact = encounter.Kind == EncounterKind.Impact;
                if (_format.TimeTo(impact ? encounter.ImpactTime - _planning.Now : double.NaN, _tag) || force || _lastAlertText == null)
                {
                    alert = PlanningText.Invalid(impact ? Name(encounter.Body) : string.Empty, _tag.Text);
                }
            }
            else if (burn.IsShort)
            {
                if (_format.DeltaV(burn.DeltaV, _needs) | _format.DeltaV(burn.Shortfall, _shortfall) || force || _lastAlertText == null)
                {
                    alert = PlanningText.Shortfall(node.Index + 1, _needs.Text, _shortfall.Text, StageList(node, segments, ", ", false));
                }
            }
            else if (burn.PeriodFraction > 0.25)
            {
                if (_format.TimeTo(burn.BurnTime, _needs) | _format.Percent(burn.PeriodFraction, _shortfall) || force || _lastAlertText == null)
                {
                    alert = PlanningText.LongBurn(_needs.Text, _shortfall.Text);
                }
            }
            else
            {
                alert = string.Empty;
            }

            if (alert != null && !string.Equals(alert, _lastAlertText, System.StringComparison.Ordinal))
            {
                _lastAlertText = alert;
                _view.SetText(MapPlanningText.NodeAlert, alert);
            }

            bool shown = !string.IsNullOrEmpty(_lastAlertText);
            if (shown != _lastAlert)
            {
                _lastAlert = shown;
                _view.SetRegionClass(MapPlanningRegion.NodeAlert, "node-alert--none", !shown);
            }

            bool advisory = segments > 1 && !burn.IsShort;
            if (advisory != _lastAdvisory || (advisory && force))
            {
                _lastAdvisory = advisory;
                _view.SetRegionClass(MapPlanningRegion.NodeAdvisory, "node-alert--none", !advisory);
                if (advisory)
                {
                    _view.SetText(MapPlanningText.NodeAdvisory, PlanningText.CrossesStage(StageName(node.Segments[1].Activation, true), StageName(node.Segments[0].Activation, true)));
                }
            }
        }

        string _lastAlertText;

        void PresentResult(PlanningNodeReadout node, bool force)
        {
            if (_rows.Update(node.Result, _planning.Now, _system.Bodies) || force)
            {
                for (int i = 0; i < NodeResultRows.Count; i++)
                {
                    _view.SetText(MapPlanningText.NodeResult1 + i, _rows.Row(i));
                }
            }

            if (_rows.ImpactFirst != _lastResultWarning)
            {
                _lastResultWarning = _rows.ImpactFirst;
                _view.SetRegionClass(MapPlanningRegion.NodeResult1, "node-result--warning", _rows.ImpactFirst);
            }

            if (force || _planning.PredictionVersion != _lastChainVersion)
            {
                _lastChainVersion = _planning.PredictionVersion;
                string chain = Chain(node);
                if (!string.Equals(chain, _lastChain, System.StringComparison.Ordinal))
                {
                    _lastChain = chain;
                    _view.SetText(MapPlanningText.NodeChain, chain);
                }
            }
        }

        /// <summary><c>Earth -> Moon -> Earth</c>: the bodies the path visits from the node until the next node (UX §3.4 RESULT).</summary>
        string Chain(PlanningNodeReadout node)
        {
            TrajectoryPrediction plan = _planning.Plan;
            int first = plan.PatchAfterNode(node.Index);
            if (first < 0)
            {
                return string.Empty;
            }

            string chain = Name(plan.Patches[first].Body);
            for (int i = first + 1; i < plan.Patches.Count && plan.Patches[i].AfterNode == node.Index; i++)
            {
                if (plan.Patches[i].Body != plan.Patches[i - 1].Body)
                {
                    chain += PlanningText.Arrow + Name(plan.Patches[i].Body);
                }
            }

            return chain;
        }

        void PresentStrip()
        {
            BurnReadout burn = _planning.Burn;
            bool shown = burn.HasNode;
            if (shown != _lastStrip)
            {
                _lastStrip = shown;
                _view.SetRegionClass(MapPlanningRegion.StripBurn, "strip-burn--none", !shown);
                _view.SetRegionClass(MapPlanningRegion.StripBurnDivider, "strip-burn--none", !shown);
            }

            if (!shown)
            {
                return;
            }

            bool changed = _format.TimeTo(System.Math.Max(0.0, burn.TimeToIgnition), _stripIn) | _format.DeltaV(burn.DeltaVRemaining, _stripDv);
            if (changed || burn.NodeNumber != _lastStripNumber || burn.IsFiring != _lastStripFiring)
            {
                _lastStripNumber = burn.NodeNumber;
                _lastStripFiring = burn.IsFiring;
                _view.SetText(MapPlanningText.StripBurn, burn.IsFiring
                    ? PlanningText.Burn + " " + burn.NodeNumber + "  " + PlanningText.Remaining + " " + _stripDv.Text + " " + _stripDv.Unit
                    : PlanningText.Burn + " " + burn.NodeNumber + " in " + _stripIn.Text + PlanningText.Separator + "dv " + _stripDv.Text + " " + _stripDv.Unit);
            }
        }

        /// <summary>The stages a burn uses: <c>S3 VACUUM, S5 LANDER</c> (full labels) or <c>S3, S5</c>.</summary>
        string StageList(PlanningNodeReadout node, int segments, string separator, bool full)
        {
            string list = string.Empty;
            for (int i = 0; i < segments; i++)
            {
                list += (i > 0 ? separator : string.Empty) + StageName(node.Segments[i].Activation, full);
            }

            return list;
        }

        /// <summary><c>S3 7m 10s + S5 1m 15s</c>.</summary>
        string SegmentTimes(PlanningNodeReadout node, int segments)
        {
            string text = string.Empty;
            for (int i = 0; i < segments; i++)
            {
                text += (i > 0 ? " + " : string.Empty) + StageName(node.Segments[i].Activation, false) + " " + _segments[i].Text;
            }

            return text;
        }

        /// <summary>The HUD's stage label for an activation (<c>S3 VACUUM</c>), or just <c>S3</c>.</summary>
        string StageName(int activation, bool full)
        {
            IReadOnlyList<HudStage> stages = _hud.Stages;
            for (int i = 0; i < stages.Count; i++)
            {
                if (stages[i].Activation == activation && stages[i].Label != null)
                {
                    string label = stages[i].Label;
                    int space = label.IndexOf(' ');
                    return full || space < 0 ? label : label.Substring(0, space);
                }
            }

            return "S" + (activation + 1).ToString(CultureInfo.InvariantCulture);
        }

        string Name(BodyId body) => !body.IsNone && _system.Bodies.Contains(body) ? _system.Bodies.Get(body).Name : PlanningText.Missing;

        void OnButton(MapPlanningButton button)
        {
            int index = _planning.SelectedIndex;
            int id = index >= 0 ? _planning.Nodes[index].Id : 0;
            IPlanningCommands commands = _commands.Planning;
            switch (button)
            {
                case MapPlanningButton.ObjectFocus:
                    _commands.Focus.FocusBody(Interaction.SelectedBody);
                    break;
                case MapPlanningButton.ObjectTarget:
                    commands.ToggleTarget(Interaction.SelectedBody);
                    break;
                case MapPlanningButton.NodePrevious:
                    commands.SelectAdjacentNode(-1);
                    break;
                case MapPlanningButton.NodeNext:
                    commands.SelectAdjacentNode(+1);
                    break;
                case MapPlanningButton.NodeClose:
                    commands.SelectNode(0);
                    break;
                case MapPlanningButton.OrbitEarlier:
                    commands.ShiftOrbits(id, -1);
                    break;
                case MapPlanningButton.OrbitLater:
                    commands.ShiftOrbits(id, 1);
                    break;
                case MapPlanningButton.Warp:
                    commands.WarpToNextEvent();
                    break;
                case MapPlanningButton.Reset:
                    commands.ResetNode(id);
                    break;
                case MapPlanningButton.Delete:
                    commands.DeleteNode(id);
                    break;
            }
        }

        void OnFieldCommitted(int component, string text)
        {
            int index = _planning.SelectedIndex;
            if (index < 0 || !TryParse(text, out double value))
            {
                OnFieldReverted(component);
                return;
            }

            PlanningNodeReadout node = _planning.Nodes[index];
            _commands.Planning.SetComponents(node.Id, component == 0 ? value : node.Prograde, component == 1 ? value : node.Normal,
                component == 2 ? value : node.Radial);
        }

        void OnFieldReverted(int component) => _view.ResetField(component, _components[component].Text);

        /// <summary>Reads a typed component: the formatter's own true minus and digit-group spaces accepted, invariant decimal point.</summary>
        static bool TryParse(string text, out double value)
        {
            string clean = (text ?? string.Empty).Replace(UnitFormatter.Minus, '-').Replace(UnitFormatter.GroupSeparator.ToString(), string.Empty)
                .Replace(" ", string.Empty).Replace("m/s", string.Empty);
            return double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}

using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.UI.Formatting;

namespace Spatium.UI.Hud
{
    /// <summary>
    /// Drives <see cref="PlanningHudView"/> from <see cref="IPlanningReadModel"/> (planning UX §2.2, §4.2, §5.1–5.2): the TARGET
    /// block (distance, relative inclination, phase, relative AN/DN with their plane-change Δv, the encounter row tagged
    /// <c>PLAN</c>/<c>PATH</c>), the BURN block (one quiet line when far, the <c>IGN IN</c> countdown from 10 min), the ORBIT
    /// block's v∞ and SOI rows and the ladder's <c>next:</c> line. Words come from <see cref="PlanningText"/>; a string is built
    /// only when a value it quotes changed.
    /// </summary>
    public sealed class PlanningHudPresenter : IFramePresenter
    {
        readonly PlanningHudView _view;
        readonly IPlanningReadModel _planning;
        readonly IUnitFormatter _format;
        readonly IBodyCatalog _bodies;
        readonly PlanningSettingsAsset _settings;

        readonly FormattedValue _nextIn = new FormattedValue();
        readonly FormattedValue _vInf = new FormattedValue();
        readonly FormattedValue _soiIn = new FormattedValue();
        readonly FormattedValue _distance = new FormattedValue();
        readonly FormattedValue _inclination = new FormattedValue();
        readonly FormattedValue _phase = new FormattedValue();
        readonly FormattedValue _anIn = new FormattedValue(), _anDv = new FormattedValue();
        readonly FormattedValue _dnIn = new FormattedValue(), _dnDv = new FormattedValue();
        readonly FormattedValue _encounterValue = new FormattedValue(), _encounterIn = new FormattedValue();
        readonly FormattedValue _burnIn = new FormattedValue(), _burnDv = new FormattedValue(), _burnTime = new FormattedValue();
        readonly FormattedValue _ignition = new FormattedValue(), _remaining = new FormattedValue();

        NextEventKind _lastNextKind = (NextEventKind)(-1);
        int _lastNextNode = -1;
        BodyId _lastNextBody, _lastSoiBody;
        // The regions' states as the layout ships them (FlightHud.uxml): v∞, TARGET, BURN, the countdown and next: hidden.
        bool _lastVInf, _lastTargetShown, _lastReference, _lastPhase = true, _lastBurnShown, _lastFar, _lastCountdown;
        bool _lastNextShown, _lastSoiShown = true, _lastSoiExit, _lastPlanTag, _lastFiring;
        int _lastBurnNumber = -1, _lastEncounterKind = -1;
        string _lastTargetName;

        public PlanningHudPresenter(PlanningHudView view, IPlanningReadModel planning, IUnitFormatter format, IBodyCatalog bodies, PlanningSettingsAsset settings)
        {
            _view = view;
            _planning = planning;
            _format = format;
            _bodies = bodies;
            _settings = settings;
        }

        public void Present(float frameSeconds)
        {
            if (!_view.TryBind())
            {
                return;
            }

            PresentNextEvent();
            PresentOrbitRows();
            PresentTarget();
            PresentBurn();
        }

        void PresentNextEvent()
        {
            bool shown = _planning.HasNextEvent;
            if (shown != _lastNextShown)
            {
                _lastNextShown = shown;
                _view.SetRegionClass(PlanningHudRegion.WarpNext, "warp-next--none", !shown);
            }

            if (!shown)
            {
                return;
            }

            NextEvent next = _planning.NextEvent;
            int node = next.Kind == NextEventKind.NodeIgnition && _planning.TryGetNode(next.NodeId, out PlanningNodeReadout readout) ? readout.Index + 1 : 0;
            bool changed = _format.TimeTo(System.Math.Max(0.0, next.EventTime - _planning.Now), _nextIn);
            if (changed || next.Kind != _lastNextKind || node != _lastNextNode || next.Body != _lastNextBody)
            {
                _lastNextKind = next.Kind;
                _lastNextNode = node;
                _lastNextBody = next.Body;
                _view.SetText(PlanningHudText.WarpNext, PlanningText.NextEvent(next.Kind, BodyName(next.Body), node, _nextIn.Text));
            }
        }

        void PresentOrbitRows()
        {
            bool vInf = !double.IsNaN(_planning.VInfinity);
            if (vInf != _lastVInf)
            {
                _lastVInf = vInf;
                _view.SetRegionClass(PlanningHudRegion.VInfRow, "vinf-row--none", !vInf);
            }

            if (vInf && _format.Speed(_planning.VInfinity, _vInf))
            {
                _view.SetText(PlanningHudText.VInfValue, _vInf.Text);
                _view.SetText(PlanningHudText.VInfUnit, _vInf.Unit);
            }

            bool soi = _planning.HasSoiChange;
            bool exit = soi && _planning.SoiChangeIsExit;
            bool changed = _format.TimeTo(soi ? _planning.SoiChangeTime - _planning.Now : double.NaN, _soiIn);
            if (changed || soi != _lastSoiShown || exit != _lastSoiExit || _planning.SoiChangeBody != _lastSoiBody)
            {
                _lastSoiShown = soi;
                _lastSoiExit = exit;
                _lastSoiBody = _planning.SoiChangeBody;
                _view.SetText(PlanningHudText.SoiValue, !soi ? PlanningText.Missing
                    : exit ? "exit in " + _soiIn.Text
                    : BodyName(_planning.SoiChangeBody) + " in " + _soiIn.Text);
            }
        }

        void PresentTarget()
        {
            bool shown = _planning.HasTargetReadout;
            if (shown != _lastTargetShown)
            {
                _lastTargetShown = shown;
                _view.SetRegionClass(PlanningHudRegion.TargetBlock, "target-block--none", !shown);
            }

            if (!shown)
            {
                return;
            }

            TargetReadout target = _planning.TargetReadout;
            bool reference = target.IsReferenceBody;
            if (reference != _lastReference || !ReferenceEquals(_lastTargetName, _planning.TargetName))
            {
                _lastReference = reference;
                _lastTargetName = _planning.TargetName;
                _view.SetRegionClass(PlanningHudRegion.TargetBlock, "target-block--reference", reference);
                _view.SetText(PlanningHudText.TargetName, reference ? _planning.TargetName + PlanningText.ReferenceBody : _planning.TargetName);
            }

            if (reference)
            {
                return;
            }

            if (_format.Distance(target.Distance, _distance))
            {
                _view.SetText(PlanningHudText.TargetDistance, _distance.Text);
                _view.SetText(PlanningHudText.TargetDistanceUnit, _distance.Unit);
            }

            if (_format.Inclination(target.RelativeInclination, _inclination))
            {
                _view.SetText(PlanningHudText.TargetInclination, _inclination.Text);
            }

            if (target.HasPhaseAngle != _lastPhase)
            {
                _lastPhase = target.HasPhaseAngle;
                _view.SetRegionClass(PlanningHudRegion.TargetPhaseRow, "row--none", !target.HasPhaseAngle);
            }

            if (_format.Degrees(target.HasPhaseAngle ? target.PhaseAngle : double.NaN, _phase))
            {
                _view.SetText(PlanningHudText.TargetPhase, _phase.Text);
            }

            if (_format.TimeTo(target.TimeToAscendingNode, _anIn) | _format.DeltaV(target.PlaneChangeAtAscendingNode, _anDv))
            {
                _view.SetText(PlanningHudText.TargetAscending, NodeRow(_anIn, _anDv));
            }

            if (_format.TimeTo(target.TimeToDescendingNode, _dnIn) | _format.DeltaV(target.PlaneChangeAtDescendingNode, _dnDv))
            {
                _view.SetText(PlanningHudText.TargetDescending, NodeRow(_dnIn, _dnDv));
            }

            PresentEncounter();
        }

        static string NodeRow(FormattedValue time, FormattedValue dv) =>
            time.Text == FormattedValue.Unknown ? FormattedValue.Unknown : "in " + time.Text + PlanningText.Separator + dv.Text + " " + dv.Unit;

        /// <summary>The encounter row (UX §2.2): <c>SOI in 2d 14h</c> or <c>CA 1 812 km in 2d 22h</c>, from the plan if one exists.</summary>
        void PresentEncounter()
        {
            bool plan = _planning.Nodes.Count > 0;
            EncounterReadout encounter = plan ? _planning.PlanEncounter : _planning.PathEncounter;
            bool ours = encounter.Body == _planning.Target.Body;
            int kind = ours ? (int)encounter.Kind : 0;
            bool soi = kind == (int)EncounterKind.SphereOfInfluence || kind == (int)EncounterKind.Impact && !double.IsNaN(encounter.SoiEntryTime);
            double time = soi ? encounter.SoiEntryTime : encounter.ClosestTime;
            bool changed = _format.TimeTo(kind == 0 ? double.NaN : time - _planning.Now, _encounterIn);
            changed |= _format.Distance(kind == (int)EncounterKind.ClosestApproach ? encounter.ClosestDistance : double.NaN, _encounterValue);
            if (changed || kind != _lastEncounterKind || plan != _lastPlanTag)
            {
                _lastEncounterKind = kind;
                _lastPlanTag = plan;
                _view.SetText(PlanningHudText.TargetTag, plan ? PlanningText.PlanTag : PlanningText.PathTag);
                _view.SetText(PlanningHudText.TargetEncounter, kind == 0 ? PlanningText.Missing
                    : soi ? "SOI in " + _encounterIn.Text
                    : "CA " + _encounterValue.Text + " " + _encounterValue.Unit + " in " + _encounterIn.Text);
            }
        }

        void PresentBurn()
        {
            BurnReadout burn = _planning.Burn;
            bool shown = burn.HasNode;
            if (shown != _lastBurnShown)
            {
                _lastBurnShown = shown;
                _view.SetRegionClass(PlanningHudRegion.BurnBlock, "burn-block--none", !shown);
            }

            if (!shown)
            {
                return;
            }

            bool far = burn.TimeToIgnition > _settings.BurnCountdownSeconds && !burn.IsFiring;
            if (far != _lastFar)
            {
                _lastFar = far;
                _view.SetRegionClass(PlanningHudRegion.BurnBlock, "burn-block--far", far);
            }

            bool changed = _format.TimeTo(System.Math.Max(0.0, burn.TimeToIgnition), _burnIn);
            changed |= _format.DeltaV(burn.IsFiring ? burn.DeltaVRemaining : burn.DeltaVPlanned, _burnDv);
            changed |= _format.TimeTo(burn.BurnTime, _burnTime);
            if (changed || burn.NodeNumber != _lastBurnNumber || burn.IsFiring != _lastFiring)
            {
                _lastBurnNumber = burn.NodeNumber;
                _lastFiring = burn.IsFiring;
                // UX §4.2's one line, broken in two to fit the right column: what and when, then how much and how long.
                _view.SetText(PlanningHudText.BurnLine, burn.IsFiring
                    ? PlanningText.Burn + " " + burn.NodeNumber + "  " + PlanningText.Remaining + " " + _burnDv.Text + " " + _burnDv.Unit
                    : PlanningText.Burn + " " + burn.NodeNumber + "  in " + _burnIn.Text);
                _view.SetText(PlanningHudText.BurnDetail, burn.IsFiring
                    ? _burnTime.Text
                    : "dv " + _burnDv.Text + " " + _burnDv.Unit + PlanningText.Separator + _burnTime.Text);
            }

            bool countdown = !far && !burn.IsFiring;
            if (countdown != _lastCountdown)
            {
                _lastCountdown = countdown;
                _view.SetRegionClass(PlanningHudRegion.BurnCountdown, "burn-countdown--none", !countdown);
            }

            if (countdown && _format.TimeTo(System.Math.Max(0.0, burn.TimeToIgnition), _ignition))
            {
                _view.SetText(PlanningHudText.BurnCountdown, PlanningText.IgnitionIn + " " + _ignition.Text);
            }

            if (burn.IsFiring && _format.DeltaV(burn.DeltaVRemaining, _remaining))
            {
                _view.SetText(PlanningHudText.BurnCountdown, PlanningText.Remaining + " " + _remaining.Text + " " + _remaining.Unit);
            }
        }

        string BodyName(BodyId body) => !body.IsNone && _bodies.Contains(body) ? _bodies.Get(body).Name : string.Empty;
    }
}

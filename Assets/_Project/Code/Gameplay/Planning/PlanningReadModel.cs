using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Session;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// The planning read model (<see cref="IPlanningReadModel"/>), refreshed first among the planning presenters every frame.
    /// It owns one caller-owned <see cref="TrajectoryPrediction"/> each for the plan, the current path and (while a node is moved
    /// in time) the plan without that node — Core's predictor reuses each as its cache.
    /// <para><b>Re-prediction rule.</b> The predictions are recomputed only when (a) the vehicle, its plan revision, its target,
    /// its reference body or its situation changed, or the drag state changed (a release always gets one fine prediction);
    /// (b) the vehicle is off rails (<see cref="Situation.Flying"/>: thrust, drag or physics steps move it off its conic),
    /// every <see cref="PlanningSettingsAsset.RepredictIntervalSeconds"/> of real time; or (c) the present passes the end of
    /// the first patch or a node's time (the path changes there). A coasting vehicle on rails moves along its predicted conic,
    /// so nothing is recomputed while it does. While <see cref="IPlanningSelection.IsDragging"/>, prediction runs at
    /// <see cref="PredictionPrecision.Dragging"/>, and only the plan (and the move base) is re-predicted: the current path does
    /// not depend on the plan, so it is kept unless the vehicle, its body, situation or target changed or time made it due. The
    /// nodes' anchors are read off the plan prediction's node events (the same pre-burn state Core's anchoring would predict),
    /// with <see cref="IManoeuvreAnchoring"/> only for a node the plan did not reach.</para>
    /// <para>The next event (Core's <see cref="INextEventQuery"/>, a full prediction of its own) is asked only after a
    /// re-prediction outside a drag, or once the event it gave has passed — never every frame.</para>
    /// <para>Every frame, cheaply: node states, the burn read-out and the target read-out. The burn's remaining Δv subtracts the
    /// sensed Δv since the node's ignition, the baseline keyed by (vehicle, node) and taken the first frame the node's ignition
    /// time has come or its engine fires inside the ignition window (presentation-side until Core's programs own it).</para>
    /// </summary>
    public sealed class PlanningReadModel : IFramePresenter, IPlanningReadModel, IManoeuvreDirection
    {
        const int SegmentCapacity = 8;

        readonly IUniverseReader _universe;
        readonly PlanningPredictionServices _prediction;
        readonly PlanningBurnServices _burns;
        readonly IPlanningSelection _selection;
        readonly PlanningSettingsAsset _settings;
        readonly PredictionSettings _limits;

        readonly TrajectoryPrediction _plan = new TrajectoryPrediction();
        readonly TrajectoryPrediction _path = new TrajectoryPrediction();
        readonly TrajectoryPrediction _moveBase = new TrajectoryPrediction();
        readonly List<ManoeuvreNode> _moveNodes = new List<ManoeuvreNode>();
        readonly List<PlanningNodeReadout> _nodes = new List<PlanningNodeReadout>();
        readonly List<PlanningNodeReadout> _pool = new List<PlanningNodeReadout>();
        readonly List<ManoeuvreAnchor> _eventAnchors = new List<ManoeuvreAnchor>();
        readonly List<bool> _hasEventAnchor = new List<bool>();
        readonly EncounterReadout _planEncounter = new EncounterReadout();
        readonly EncounterReadout _pathEncounter = new EncounterReadout();
        readonly BurnReadout _burn = new BurnReadout();
        static readonly ManoeuvreNode[] NoNodes = System.Array.Empty<ManoeuvreNode>();

        VehicleId _keyVehicle;
        int _keyRevision = -1;
        PlanTarget _keyTarget;
        BodyId _keyBody;
        Situation _keySituation = (Situation)(-1);
        bool _keyDragging;
        int _keyMoving;
        float _sinceReprediction;
        double _validUntil = double.NegativeInfinity;
        bool _pathDue = true;
        bool _nextEventDue = true;
        FlightPlan _planState = FlightPlan.Empty;
        VehicleId _burnStartVehicle;
        int _burnStartNode;
        Vector3d _burnStartSensed;
        int _execLitNode;

        public PlanningReadModel(IUniverseReader universe, PlanningPredictionServices prediction, PlanningBurnServices burns,
            IPlanningSelection selection, PlanningSettingsAsset settings, PredictionSettings limits)
        {
            _universe = universe;
            _prediction = prediction;
            _burns = burns;
            _selection = selection;
            _settings = settings;
            _limits = limits;
        }

        public bool HasTrajectory { get; private set; }
        public VehicleId Vehicle { get; private set; }
        public BodyId ReferenceBody { get; private set; }
        public Vector3d VehiclePosition { get; private set; }
        public double Now { get; private set; }
        public TrajectoryPrediction Plan => _plan;
        public TrajectoryPrediction Path => _path;
        public TrajectoryPrediction MoveBase => _moveBase;
        public bool HasMoveBase { get; private set; }
        public int PredictionVersion { get; private set; }
        public bool IsComputing => false;
        public int PatchLimit => _settings.PatchesShown;
        public EncounterReadout PlanEncounter => _planEncounter;
        public EncounterReadout PathEncounter => _pathEncounter;
        public IReadOnlyList<PlanningNodeReadout> Nodes => _nodes;
        public int SelectedIndex { get; private set; } = -1;
        public double DeltaVAvailable { get; private set; } = double.NaN;
        public double Shortfall { get; private set; }
        public PlanTarget Target { get; private set; }
        public string TargetName { get; private set; } = string.Empty;
        public bool HasTargetReadout { get; private set; }
        public TargetReadout TargetReadout { get; private set; }
        public Vector3d TargetInVehicle { get; private set; }
        public BurnReadout Burn => _burn;
        public bool HasNextEvent { get; private set; }
        public NextEvent NextEvent { get; private set; }
        public bool HasSoiChange { get; private set; }
        public double SoiChangeTime { get; private set; } = double.NaN;
        public BodyId SoiChangeBody { get; private set; }
        public bool SoiChangeIsExit { get; private set; }
        public double VInfinity { get; private set; } = double.NaN;

        public bool TryGetNode(int nodeId, out PlanningNodeReadout node)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i].Id == nodeId)
                {
                    node = _nodes[i];
                    return true;
                }
            }

            node = null;
            return false;
        }

        public bool TryGetDirection(VehicleId vehicle, out Vector3d direction)
        {
            direction = _burn.RemainingDirection;
            return _burn.HasNode && vehicle == Vehicle && direction.SqrMagnitude > 0;
        }

        public void Present(float frameSeconds)
        {
            _sinceReprediction += frameSeconds;
            if (!_universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                ClearAll();
                return;
            }

            Now = _universe.Time;
            Vehicle = vehicle.Id;
            ReferenceBody = vehicle.ReferenceBody;
            VehiclePosition = vehicle.Position;
            _planState = _prediction.Plans.PlanOf(vehicle.Id);
            Target = _prediction.Plans.TargetOf(vehicle.Id);
            TargetName = Target.Kind == TargetKind.Body && _prediction.Bodies.Contains(Target.Body) ? _prediction.Bodies.Get(Target.Body).Name : string.Empty;
            HasTrajectory = vehicle.Situation == Situation.Flying || vehicle.Situation == Situation.Coasting;
            if (!HasTrajectory)
            {
                ClearPredictions();
                ResetKey();
                PresentTarget(vehicle);
                _burn.Clear();
                HasNextEvent = false;
                return;
            }

            if (Due(vehicle))
            {
                Predict(vehicle);
            }

            PresentNodes();
            PresentBurn(vehicle);
            PresentTarget(vehicle);
            PresentPath(vehicle);
            PresentNextEvent(vehicle);
        }

        /// <summary>Core's next event, asked only when it can have changed (see the class summary).</summary>
        void PresentNextEvent(IVehicleReader vehicle)
        {
            bool passed = HasNextEvent && NextEvent.EventTime <= Now;
            if ((!_nextEventDue && !passed) || _selection.IsDragging)
            {
                return;
            }

            _nextEventDue = false;
            HasNextEvent = _prediction.NextEvents.TryGetNext(vehicle.Id, out NextEvent next);
            NextEvent = next;
        }

        /// <summary>The re-prediction rule (see the class summary).</summary>
        bool Due(IVehicleReader vehicle)
        {
            bool dragging = _selection.IsDragging;
            int moving = _selection.MovingNodeId;
            bool changed = vehicle.Id != _keyVehicle || _planState.Revision != _keyRevision || Target != _keyTarget
                           || vehicle.ReferenceBody != _keyBody || vehicle.Situation != _keySituation || dragging != _keyDragging || moving != _keyMoving;
            bool offRailsDue = vehicle.Situation == Situation.Flying && _sinceReprediction >= _settings.RepredictIntervalSeconds;
            bool passed = Now >= _validUntil;
            if (!changed && !offRailsDue && !passed)
            {
                return false;
            }

            // The current path ignores the plan: a drag or a plan edit leaves it standing.
            _pathDue |= vehicle.Id != _keyVehicle || vehicle.ReferenceBody != _keyBody || vehicle.Situation != _keySituation || Target != _keyTarget
                        || offRailsDue || passed;
            _nextEventDue = true;

            _keyVehicle = vehicle.Id;
            _keyRevision = _planState.Revision;
            _keyTarget = Target;
            _keyBody = vehicle.ReferenceBody;
            _keySituation = vehicle.Situation;
            _keyDragging = dragging;
            _keyMoving = moving;
            return true;
        }

        void Predict(IVehicleReader vehicle)
        {
            _sinceReprediction = 0f;
            PredictionPrecision precision = _selection.IsDragging ? PredictionPrecision.Dragging : PredictionPrecision.Fine;
            BodyId target = Target.Kind == TargetKind.Body ? Target.Body : BodyId.None;
            IReadOnlyList<ManoeuvreNode> nodes = _planState.Nodes;
            int planPatches = System.Math.Min(_limits.MaxPatchLimit, 1 + nodes.Count + _settings.PatchesShown);
            int pathPatches = System.Math.Min(_limits.MaxPatchLimit, 1 + _settings.PatchesShown);
            ITrajectoryPredictor predictor = _prediction.Predictor;
            predictor.Predict(new PredictionRequest(vehicle.ReferenceBody, vehicle.State, Now, planPatches, _limits.MaxHorizon, target, precision), nodes, _plan);
            bool path = _pathDue || !_selection.IsDragging || !_path.HasResult;
            if (path)
            {
                _pathDue = false;
                predictor.Predict(new PredictionRequest(vehicle.ReferenceBody, vehicle.State, Now, pathPatches, _limits.MaxHorizon, target, precision), NoNodes, _path);
            }

            HasMoveBase = false;
            if (_selection.MovingNodeId != 0)
            {
                _moveNodes.Clear();
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (nodes[i].Id != _selection.MovingNodeId)
                    {
                        _moveNodes.Add(nodes[i]);
                    }
                }

                predictor.Predict(new PredictionRequest(vehicle.ReferenceBody, vehicle.State, Now, planPatches, _limits.MaxHorizon, target, precision),
                    _moveNodes, _moveBase);
                HasMoveBase = true;
            }

            _prediction.Encounters.Analyse(_plan, Target, _planEncounter);
            if (path)
            {
                _prediction.Encounters.Analyse(_path, Target, _pathEncounter);
            }

            ReadEventAnchors(nodes.Count);
            FillNodes(vehicle.Id, nodes, precision);
            _validUntil = ValidUntil(nodes);
            PredictionVersion++;
        }

        /// <summary>When the present passes the first patch's end or a future node's time, the path changes there.</summary>
        double ValidUntil(IReadOnlyList<ManoeuvreNode> nodes)
        {
            double until = _path.Patches.Count > 0 ? _path.Patches[0].EndTime : double.PositiveInfinity;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Time > Now && nodes[i].Time < until)
                {
                    until = nodes[i].Time;
                }
            }

            return until;
        }

        /// <summary>
        /// Each node's anchor from the plan prediction's node event: the pre-burn state on the path left by the earlier nodes, in
        /// the patch body's frame, with its basis — what <see cref="IManoeuvreAnchoring"/> would predict again per node.
        /// </summary>
        void ReadEventAnchors(int nodeCount)
        {
            while (_eventAnchors.Count < nodeCount)
            {
                _eventAnchors.Add(default);
                _hasEventAnchor.Add(false);
            }

            for (int i = 0; i < nodeCount; i++)
            {
                _hasEventAnchor[i] = false;
            }

            IReadOnlyList<TrajectoryEvent> events = _plan.Events;
            for (int i = 0; i < events.Count; i++)
            {
                TrajectoryEvent e = events[i];
                if (e.Kind != TrajectoryEventKind.Node || e.NodeIndex < 0 || e.NodeIndex >= nodeCount)
                {
                    continue;
                }

                double mu = _prediction.Bodies.Get(e.Body).GravitationalParameter;
                _eventAnchors[e.NodeIndex] = new ManoeuvreAnchor(e.Time, e.Body, e.State, ManoeuvreBasis.At(e.State), mu, e.PatchIndex);
                _hasEventAnchor[e.NodeIndex] = true;
            }
        }

        bool TryAnchor(VehicleId vehicle, int index, in ManoeuvreNode node, PredictionPrecision precision, out ManoeuvreAnchor anchor)
        {
            if (node.Time < Now)
            {
                anchor = default;
                return false;
            }

            if (_hasEventAnchor[index])
            {
                anchor = _eventAnchors[index];
                return true;
            }

            // The plan stopped short of this node (its patch limit): ask Core, which predicts up to the node's time.
            return _prediction.Anchoring.TryAnchor(vehicle, _planState, node.Time, precision, out anchor);
        }

        void FillNodes(VehicleId vehicle, IReadOnlyList<ManoeuvreNode> nodes, PredictionPrecision precision)
        {
            _nodes.Clear();
            double total = 0.0;
            double available = double.NaN;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (_pool.Count <= i)
                {
                    _pool.Add(new PlanningNodeReadout(SegmentCapacity));
                }

                PlanningNodeReadout readout = _pool[i];
                ManoeuvreNode node = nodes[i];
                readout.Id = node.Id;
                readout.Index = i;
                readout.Time = node.Time;
                readout.FrameBody = node.FrameBody;
                readout.Prograde = node.Prograde;
                readout.Normal = node.Normal;
                readout.Radial = node.Radial;
                readout.DeltaV = node.DeltaVMagnitude;
                readout.HasAnchor = TryAnchor(vehicle, i, in node, precision, out ManoeuvreAnchor anchor);
                readout.Anchor = readout.HasAnchor ? anchor : default;
                readout.InertialDeltaV = readout.HasAnchor ? node.DeltaVIn(anchor.Basis) : Vector3d.Zero;
                BurnConditions conditions = readout.HasAnchor
                    ? BurnConditions.At(in anchor)
                    : new BurnConditions(1.0, double.PositiveInfinity, 0.0, 0.0, double.PositiveInfinity);
                conditions = conditions.With(1.0, double.PositiveInfinity, PlanBurns.DeltaVBefore(nodes, i, Now));
                readout.Burn = _burns.Burns.Estimate(vehicle, node.DeltaVMagnitude, in conditions, readout.Segments);
                _prediction.Encounters.ResultOf(_plan, i, Target, readout.Result);
                if (node.Time >= Now)
                {
                    total += node.DeltaVMagnitude;
                    if (double.IsNaN(available))
                    {
                        available = readout.Burn.DeltaVAvailable;
                    }
                }

                _nodes.Add(readout);
            }

            DeltaVAvailable = available;
            Shortfall = double.IsNaN(available) ? 0.0 : System.Math.Max(0.0, total - available);
        }

        void PresentNodes()
        {
            SelectedIndex = -1;
            for (int i = 0; i < _nodes.Count; i++)
            {
                PlanningNodeReadout node = _nodes[i];
                node.State = _burns.States.Classify(Vehicle, _planState, i, _plan, Now, double.IsNaN(node.Burn.IgnitionLead) ? 0.0 : node.Burn.IgnitionLead);
                if (node.Id == _selection.SelectedNodeId)
                {
                    SelectedIndex = i;
                }
            }
        }

        void PresentBurn(IVehicleReader vehicle)
        {
            _burn.Clear();
            for (int i = 0; i < _nodes.Count; i++)
            {
                PlanningNodeReadout node = _nodes[i];
                if (!ManoeuvreNodeStates.IsUpcoming(node.State) || !node.HasAnchor)
                {
                    continue;
                }

                _burn.HasNode = true;
                _burn.NodeId = node.Id;
                _burn.NodeNumber = i + 1;
                _burn.TimeToNode = node.Time - Now;
                _burn.TimeToIgnition = node.IgnitionTime - Now;
                _burn.DeltaVPlanned = node.DeltaV;
                _burn.BurnTime = node.Burn.BurnTime;
                _burn.IsFiring = _burns.Execution.PhaseOf(vehicle.Id, node.Id) == NodeExecutionPhase.Burning;

                if (_burns.Execution.TryGetBurn(vehicle.Id, out BurnProgress program) && program.NodeId == node.Id)
                {
                    // EXEC flies this node: Core's remaining Δv (its baseline, saved on the vehicle; under an energy cut-off the
                    // energy-equivalent Δv to go) — one definition for the burn line, the ADI marker and the MNV hold.
                    _burn.IsFiring = program.IsFiring;
                    // Begun once its engine has lit (a STAGE wait before ignition is not yet the burn).
                    _execLitNode = program.IsFiring ? node.Id : _execLitNode;
                    _burn.IsSensed = _execLitNode == node.Id;
                    _burn.DeltaVRemaining = program.RemainingMagnitude;
                    _burn.RemainingDirection = program.Remaining.Normalized;
                    _burn.TimeLeft = program.TimeLeft;
                    _burn.IsExecuted = true;
                }
                else
                {
                    // Hand-flown: the presentation-side baseline (sensed Δv from the ignition time), until Core owns one for this case too.
                    Vector3d remaining = node.InertialDeltaV;
                    if (_burns.Sensed.TryGetSensedDeltaV(vehicle.Id, out Vector3d sensed) && BurnStarted(vehicle, node, in sensed))
                    {
                        remaining -= sensed - _burnStartSensed;
                        _burn.IsSensed = true;
                    }

                    _burn.DeltaVRemaining = remaining.Magnitude;
                    _burn.RemainingDirection = remaining.Normalized;
                }

                _burn.RemainingInVehicle = vehicle.Attitude.Inverse.Rotate(_burn.RemainingDirection);
                _burn.AttitudeError = Vector3d.Angle(vehicle.Attitude.Rotate(Vector3d.UnitZ), _burn.RemainingDirection);
                _burn.DeltaVShown = BurnDeltaVDisplay.Shown(_burn);
                return;
            }
        }

        /// <summary>
        /// True once <paramref name="node"/>'s burn has begun on <paramref name="vehicle"/>: its baseline (the sensed Δv at ignition)
        /// is taken the first frame its ignition time has come, or its engine fires inside the ignition window (lit early by
        /// hand), and kept for that (vehicle, node) pair.
        /// </summary>
        bool BurnStarted(IVehicleReader vehicle, PlanningNodeReadout node, in Vector3d sensed)
        {
            if (_burnStartVehicle == vehicle.Id && _burnStartNode == node.Id)
            {
                return true;
            }

            bool lit = vehicle.Throttle > 0 && (node.State == ManoeuvreNodeState.Imminent || node.State == ManoeuvreNodeState.Burning);
            if (Now < node.IgnitionTime && !lit)
            {
                return false;
            }

            _burnStartVehicle = vehicle.Id;
            _burnStartNode = node.Id;
            _burnStartSensed = sensed;
            return true;
        }

        void PresentTarget(IVehicleReader vehicle)
        {
            HasTargetReadout = Target.Kind == TargetKind.Body && _prediction.Bodies.Contains(Target.Body);
            if (!HasTargetReadout)
            {
                TargetReadout = default;
                TargetInVehicle = Vector3d.Zero;
                return;
            }

            TargetReadout = _burns.Targets.Compute(vehicle.ReferenceBody, vehicle.State, Now, Target);
            Vector3d toTarget = Target.Body == vehicle.ReferenceBody
                ? -vehicle.Position
                : _prediction.Ephemeris.StateRelativeTo(Target.Body, vehicle.ReferenceBody, Now).Position - vehicle.Position;
            TargetInVehicle = vehicle.Attitude.Inverse.Rotate(toTarget.Normalized);
        }

        /// <summary>The ORBIT block's additions (UX §5.2): the next SOI change on the current path and v∞ of the current conic.</summary>
        void PresentPath(IVehicleReader vehicle)
        {
            HasSoiChange = false;
            SoiChangeTime = double.NaN;
            IReadOnlyList<TrajectoryEvent> events = _path.Events;
            for (int i = 0; i < events.Count; i++)
            {
                TrajectoryEvent e = events[i];
                if (e.Kind == TrajectoryEventKind.ReferenceChange && e.Time > Now)
                {
                    HasSoiChange = true;
                    SoiChangeTime = e.Time;
                    SoiChangeBody = e.Body;
                    SoiChangeIsExit = !e.OtherBody.IsNone && _prediction.Bodies.Get(e.OtherBody).Parent == e.Body;
                    break;
                }
            }

            double mu = _prediction.Bodies.Get(vehicle.ReferenceBody).GravitationalParameter;
            double energy = vehicle.Velocity.SqrMagnitude * 0.5 - mu / vehicle.Position.Magnitude;
            VInfinity = energy > 0 ? System.Math.Sqrt(2.0 * energy) : double.NaN;
        }

        void ClearAll()
        {
            HasTrajectory = false;
            Vehicle = default;
            Target = PlanTarget.None;
            TargetName = string.Empty;
            HasTargetReadout = false;
            TargetInVehicle = Vector3d.Zero;
            HasNextEvent = false;
            _burn.Clear();
            ClearPredictions();
            ResetKey();
        }

        void ClearPredictions()
        {
            if (_plan.HasResult || _nodes.Count > 0)
            {
                _plan.Clear();
                _path.Clear();
                _moveBase.Clear();
                PredictionVersion++;
            }

            HasMoveBase = false;
            _pathDue = true;
            _nodes.Clear();
            SelectedIndex = -1;
            _planEncounter.Clear();
            _pathEncounter.Clear();
            HasSoiChange = false;
            VInfinity = double.NaN;
            DeltaVAvailable = double.NaN;
            Shortfall = 0.0;
        }

        void ResetKey()
        {
            _keyRevision = -1;
            _validUntil = double.NegativeInfinity;
        }
    }
}

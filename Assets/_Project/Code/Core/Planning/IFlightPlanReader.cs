// ENTRY POINT — Sprint 4 T2: manoeuvre planning in Core (M4 brief §B/§C/§H; UX 2026-11-22 planning-and-landing §2–§3, §12).
// Interfaces and value types are frozen; code the map/HUD against them. Every value is SI (m, s, m/s, rad), double; frames
// are BCI of the named body (shared J2000 ecliptic axes). Allocation-free: callers own every buffer/read-out instance.
//
//   State (saved, per vehicle):  VehicleState.FlightPlan (FlightPlan: nodes, NextNodeId, Revision)
//                                VehicleState.Target     (PlanTarget: Kind, Body)
//   Read the plan/target:        IFlightPlanReader                       (this file)
//   Edit (commands):             IFlightPlanEditor  — Add / SetComponents / Move / ShiftOrbits / Delete / Clear
//                                ITargetEditor      — SetTarget / ClearTarget
//   Predict (UX §12 Prediction): Prediction.ITrajectoryPredictor.Predict(PredictionRequest, plan.Nodes, TrajectoryPrediction)
//                                  → Patches[] {Body, Start/EndTime, Kind, End, NextBody, AfterNode/IsPlanned, Elements}
//                                  → Events[]  {Kind: ReferenceChange|ClosestApproach|Periapsis|Apoapsis|Impact|AtmosphereEntry|Node,
//                                               Time, Body, OtherBody, Distance, State, PatchIndex, NodeIndex}
//                                Keep one TrajectoryPrediction per consumer (it is the cache); call twice for PLAN (with nodes)
//                                and PATH (no nodes). PredictionPrecision.Dragging while a handle/node is dragged, Fine on release.
//   Draw:                        Prediction.ITrajectorySampler — Sample / SampleInFrame (draw frame = focused body) /
//                                SampleInFrameAt (rigid at an epoch) / TrySampleAt (hover card, trajectory_sample(t, frame))
//   Node anchor + gizmo basis:   IManoeuvreAnchoring.TryAnchor → ManoeuvreAnchor {Body, State, Basis(P,N,R), AngularRate, Period}
//   Burn rows (dv/burn/ign/loss):INodeBurnCalculator.Estimate(vehicle, dv, BurnConditions.At(anchor), segments) → BurnEstimate
//   Node state (UX §3.5):        INodeStateClassifier.Classify(...)  (BURNING/DONE via the INodeExecutionStatus hook, EXEC later)
//   RESULT / encounter rows:     IEncounterAnalysis.Analyse(prediction, target, EncounterReadout) / ResultOf(prediction, i, target, NodeResult)
//   Target block:                ITargetReadoutCalculator.Compute(refBody, state, time, target) → TargetReadout
//   Warp to next event (;):      INextEventQuery.TryGetNext(vehicle) → NextEvent {Kind, EventTime, ArrivalTime}
//   Tunables:                    PlanningSettings, PredictionSettings (one home each)

using Spatium.Core.Vehicles;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The read side of planning (ISP: the UI reads, commands go through <see cref="IFlightPlanEditor"/> and
    /// <see cref="ITargetEditor"/>): each vehicle's flight plan and target as they stand in simulation state.
    /// </summary>
    public interface IFlightPlanReader
    {
        /// <summary><paramref name="vehicle"/>'s plan; <see cref="FlightPlan.Empty"/> for an unknown vehicle.</summary>
        FlightPlan PlanOf(VehicleId vehicle);

        /// <summary><paramref name="vehicle"/>'s target; <see cref="PlanTarget.None"/> for an unknown vehicle.</summary>
        PlanTarget TargetOf(VehicleId vehicle);
    }
}

using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Planning
{
    /// <summary>
    /// The planning read model (planning UX §12: prediction, encounter, plan/nodes, target, burn and warp fields that exist in
    /// Core today), refreshed once per frame for the active vehicle. The map, the HUD and the node panel read it; nothing here
    /// is formatted. Predictions are Core's own <see cref="TrajectoryPrediction"/> instances, owned here (one per use: the plan,
    /// the current path, and the plan without the node being moved) — treat them as read-only.
    /// </summary>
    public interface IPlanningReadModel
    {
        /// <summary>An active vehicle with a trajectory (in flight): the predictions below are valid.</summary>
        bool HasTrajectory { get; }

        /// <summary>The active vehicle (also when it has no trajectory: target and nodes are kept).</summary>
        VehicleId Vehicle { get; }

        /// <summary>The vehicle's reference body.</summary>
        BodyId ReferenceBody { get; }

        /// <summary>The vehicle's position relative to <see cref="ReferenceBody"/> (BCI), m.</summary>
        Vector3d VehiclePosition { get; }

        /// <summary>Simulation time of this frame's refresh, s since J2000.</summary>
        double Now { get; }

        /// <summary>The path through the plan's nodes (<c>PLAN</c>).</summary>
        TrajectoryPrediction Plan { get; }

        /// <summary>The current path, no nodes (<c>PATH</c>: "what happens if you do not burn").</summary>
        TrajectoryPrediction Path { get; }

        /// <summary>The path through every node but the one being moved in time (valid while <see cref="HasMoveBase"/>): its time is picked on it.</summary>
        TrajectoryPrediction MoveBase { get; }

        /// <summary>A node is being moved along the path (<see cref="MoveBase"/> is valid).</summary>
        bool HasMoveBase { get; }

        /// <summary>Bumped on every re-prediction: drawing caches re-sample when it changes.</summary>
        int PredictionVersion { get; }

        /// <summary><c>prediction.is_computing</c>: prediction runs inside the frame here, so always false (the hook for a threaded predictor).</summary>
        bool IsComputing { get; }

        /// <summary><c>prediction.patch_limit</c>: patches shown after the current one.</summary>
        int PatchLimit { get; }

        /// <summary>The encounter on the whole plan (HUD and map rows; tag <c>PLAN</c>).</summary>
        EncounterReadout PlanEncounter { get; }

        /// <summary>The encounter on the current path (tag <c>PATH</c>).</summary>
        EncounterReadout PathEncounter { get; }

        /// <summary>The nodes in time order.</summary>
        IReadOnlyList<PlanningNodeReadout> Nodes { get; }

        /// <summary>The selected node's index in <see cref="Nodes"/>; −1 when none.</summary>
        int SelectedIndex { get; }

        /// <summary><c>plan.dv_available_mps</c>: vacuum Δv on board before the first future node.</summary>
        double DeltaVAvailable { get; }

        /// <summary><c>plan.shortfall_mps</c>: the future nodes' Δv beyond <see cref="DeltaVAvailable"/> (0 when it fits).</summary>
        double Shortfall { get; }

        /// <summary>The vehicle's target.</summary>
        PlanTarget Target { get; }

        /// <summary><c>target.name</c>; empty without a target.</summary>
        string TargetName { get; }

        /// <summary>The target read-out (distance, relative inclination, phase, relative nodes) is valid.</summary>
        bool HasTargetReadout { get; }

        /// <summary>Core's target read-out for the vehicle now.</summary>
        TargetReadout TargetReadout { get; }

        /// <summary>Unit direction from the vehicle to the target in the vehicle's axes (the ADI's target diamond); zero when none.</summary>
        Vector3d TargetInVehicle { get; }

        /// <summary>The burn read-out for the next node.</summary>
        BurnReadout Burn { get; }

        /// <summary><c>warp.next_event</c> is valid.</summary>
        bool HasNextEvent { get; }

        /// <summary><c>warp.next_event</c>: Core's next event on the plan.</summary>
        NextEvent NextEvent { get; }

        /// <summary>The next sphere-of-influence change on the current path (the ORBIT block's <c>SOI</c> row) exists.</summary>
        bool HasSoiChange { get; }

        /// <summary>Its time, s since J2000.</summary>
        double SoiChangeTime { get; }

        /// <summary>The body entered (or, on an exit, returned to).</summary>
        BodyId SoiChangeBody { get; }

        /// <summary>The change leaves the current body's sphere (<c>SOI exit in …</c>).</summary>
        bool SoiChangeIsExit { get; }

        /// <summary>The current conic's hyperbolic excess speed, m/s; NaN while bound.</summary>
        double VInfinity { get; }

        /// <summary>The node with id <paramref name="nodeId"/>, if present.</summary>
        bool TryGetNode(int nodeId, out PlanningNodeReadout node);
    }
}

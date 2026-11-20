using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Vehicles;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Dev-only start for the planning captures (Sprint 4 T5): the stock LV-9's upper stack — everything above the second stage,
    /// i.e. the third stage and the spacecraft, tanks full — placed in a circular parking orbit in the Moon's orbit plane, so
    /// a trans-lunar injection can be planned without flying the ascent. Also a free-return solver that drives a node through
    /// <see cref="IPlanningCommands"/> (Newton on node time and prograde Δv against Core's own encounter analysis) and a
    /// "flown" TLI (the vehicle set on the planned post-burn conic). Editor tooling only; never in a build.
    /// </summary>
    static class ParkingOrbitStart
    {
        public static readonly BodyId Earth = new BodyId("earth");
        public static readonly BodyId Moon = new BodyId("moon");

        /// <summary>The trimmed blueprint's name ends so (the start command recognises the session by it).</summary>
        public const string UpperStackSuffix = " upper stack";

        /// <summary>Brief §C: the 200 km parking orbit, the free-return TLI (3,158.7 m/s, Moon leading by 132.83°).</summary>
        public const double ParkingAltitude = 200e3;
        public const double FreeReturnDeltaV = 3158.7;
        public const double FreeReturnLead = 132.83 * System.Math.PI / 180.0;

        /// <summary>The node is planned this long after the placement (the lead is set for that instant).</summary>
        public const double NodeAfter = 1500.0;

        /// <summary>When the vehicle was placed (simulation time); the node goes at this + <see cref="NodeAfter"/>.</summary>
        public static double PlacedAt { get; private set; }

        /// <summary>
        /// The stock LV-9 blueprint without its lower stages: every stage before the first that ignites the vacuum engine is
        /// dropped, together with the parts those stages hold and everything hanging below them.
        /// </summary>
        public static VehicleBlueprint UpperStack(VehicleBlueprint full) => Trimmed(full, "engine_vacuum", UpperStackSuffix);

        /// <summary>
        /// <paramref name="full"/> without the stages before the first that holds a <paramref name="partId"/> part: those stages'
        /// parts and everything hanging below them dropped, the blueprint named with <paramref name="suffix"/>.
        /// </summary>
        public static VehicleBlueprint Trimmed(VehicleBlueprint full, string partId, string suffix)
        {
            var byId = new Dictionary<int, PartPlacement>();
            foreach (PartPlacement part in full.Parts)
            {
                byId[part.InstanceId] = part;
            }

            int first = 0;
            for (int i = 0; i < full.Stages.Count && first == 0; i++)
            {
                foreach (int id in full.Stages[i].PartInstanceIds)
                {
                    if (byId.TryGetValue(id, out PartPlacement part) && part.PartId == partId)
                    {
                        first = i;
                    }
                }
            }

            var dropped = new HashSet<int>();
            for (int i = 0; i < first; i++)
            {
                foreach (int id in full.Stages[i].PartInstanceIds)
                {
                    dropped.Add(id);
                }
            }

            var parts = new List<PartPlacement>();
            foreach (PartPlacement part in full.Parts)
            {
                if (!Below(part, dropped, byId))
                {
                    parts.Add(part);
                }
            }

            var stages = new List<BlueprintStage>();
            for (int i = first; i < full.Stages.Count; i++)
            {
                stages.Add(full.Stages[i]);
            }

            return new VehicleBlueprint(full.Name + suffix, parts, stages);
        }

        static bool Below(PartPlacement part, HashSet<int> dropped, Dictionary<int, PartPlacement> byId)
        {
            for (PartPlacement p = part; p != null; p = p.ParentInstanceId >= 0 && byId.TryGetValue(p.ParentInstanceId, out PartPlacement parent) ? parent : null)
            {
                if (dropped.Contains(p.InstanceId))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The session request for the upper stack (a stock flight of LV-9 with the trimmed blueprint).</summary>
        public static SessionRequest Request(IObjectResolver root)
        {
            root.Resolve<IStockVehicles>().TryGet("lv9", out StockVehicle lv9);
            SessionRequest stock = root.Resolve<IFlowRequests>().StockFlight(lv9);
            return new SessionRequest(UpperStack(lv9.Blueprint), stock.AscentProgram, stock.ReturnToAssembly, stock.LaunchSiteId);
        }

        /// <summary>
        /// Places the active vehicle on a circular orbit <paramref name="altitude"/> above Earth in the Moon's orbit plane, moving
        /// with the Moon, where the Moon will lead it by <paramref name="lead"/> (rad) <paramref name="after"/> seconds from now.
        /// </summary>
        public static void PlaceInOrbit(IObjectResolver container, double altitude, double lead, double after)
        {
            var universe = container.Resolve<UniverseState>();
            var catalog = container.Resolve<IBodyCatalog>();
            var ephemeris = container.Resolve<IEphemeris>();
            universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState vehicle);
            double now = universe.Time;
            CelestialBodyDefinition earth = catalog.Get(Earth);
            StateVector moon = ephemeris.StateRelativeTo(Moon, Earth, now);
            Vector3d u = moon.Position.Normalized;
            Vector3d h = Vector3d.Cross(moon.Position, moon.Velocity).Normalized;
            Vector3d w = Vector3d.Cross(h, u);
            double r = earth.Radius + altitude;
            double n = System.Math.Sqrt(earth.GravitationalParameter / (r * r * r));
            double moonRate = Vector3d.Cross(moon.Position, moon.Velocity).Magnitude / moon.Position.SqrMagnitude;
            // At now + after the Moon (angle moonRate·after past u) must lead the vehicle by `lead`.
            double angle = moonRate * after - lead - n * after;
            Vector3d radial = u * System.Math.Cos(angle) + w * System.Math.Sin(angle);
            Vector3d along = Vector3d.Cross(h, radial);
            Vector3d position = radial * r;
            Vector3d velocity = along * System.Math.Sqrt(earth.GravitationalParameter / r);
            SetState(container, vehicle, Earth, position, velocity);
            PlacedAt = now;
            container.Resolve<IUniverseReader>().TryGetActiveVehicle(out IVehicleReader reader);
            Debug.Log($"PlayCapture: placed '{vehicle.Name}' in a {altitude / 1000:F0} km circular orbit in the Moon's plane, mass {reader.Mass / 1000:F1} t" +
                      $" (stages {vehicle.StageCount}, current {vehicle.CurrentStage}, parts {vehicle.Parts.Count}).");
        }

        /// <summary>Puts the vehicle at a state, free and on its way (no surface hold, no spin, nose along the velocity).</summary>
        public static void SetState(IObjectResolver container, VehicleState vehicle, BodyId body, Vector3d position, Vector3d velocity)
        {
            QuaternionD attitude = QuaternionD.FromTo(Vector3d.UnitZ, velocity.Normalized);
            vehicle.ReferenceBody = body;
            vehicle.Position = position;
            vehicle.Velocity = velocity;
            vehicle.Attitude = attitude;
            vehicle.PreviousAttitude = attitude;
            vehicle.AngularVelocity = Vector3d.Zero;
            vehicle.SurfaceAnchor = SurfaceAnchor.None;
            vehicle.Situation = Situation.Flying;
            vehicle.PreviousReferencePosition = position;
        }

        /// <summary>
        /// Drives node <paramref name="nodeId"/> to a free return through the commands: a scan of the node's time (±25 min) and
        /// Δv (±8 m/s) picks the direct encounter nearest the wanted periselene, then Newton on (time, Δv) brings
        /// the periselene to <paramref name="periselene"/> and the return perigee to <paramref name="perigee"/> (m above datum).
        /// </summary>
        public static void SolveFreeReturn(IObjectResolver container, int nodeId, double deltaV, double periselene, double perigee)
        {
            var commands = container.Resolve<IPlanningCommands>();
            var plans = container.Resolve<IFlightPlanReader>();
            var universe = container.Resolve<IUniverseReader>();
            VehicleId id = universe.ActiveVehicleId;
            plans.PlanOf(id).TryGet(nodeId, out ManoeuvreNode node);
            double t0 = node.Time;
            // A direct transfer (SOI within 5 days of the node) near the planned phase: scan ±25 min and four Δv around the brief's.
            double bestTime = t0, bestDv = deltaV, bestMiss = double.PositiveInfinity;
            for (int k = -2; k <= 2; k++)
            {
                for (int i = -50; i <= 50; i++)
                {
                    double t = t0 + i * 30.0;
                    double v = deltaV + k * 4.0;
                    if (t < universe.Time + 300)
                    {
                        continue;
                    }

                    Evaluate(container, nodeId, t, v, out double pe, out _, out double soiIn);
                    double miss = double.IsNaN(pe) || soiIn - t > 5 * 86400.0 ? double.PositiveInfinity : System.Math.Abs(pe - periselene);
                    if (miss < bestMiss)
                    {
                        bestMiss = miss;
                        bestTime = t;
                        bestDv = v;
                    }
                }
            }

            UnityEngine.Debug.Log($"PlayCapture: free-return scan: best node at +{bestTime - universe.Time:F0} s, {bestDv:F1} m/s, periselene miss {bestMiss / 1000:F0} km");
            deltaV = bestDv;
            double time = bestTime, dv = deltaV;
            for (int iteration = 0; iteration < 12; iteration++)
            {
                Evaluate(container, nodeId, time, dv, out double pe, out double ret, out _);
                if (double.IsNaN(pe))
                {
                    break;
                }

                double f1 = pe - periselene;
                double f2 = double.IsNaN(ret) ? 0.0 : ret - perigee;
                if (System.Math.Abs(f1) < 500 && (double.IsNaN(ret) || System.Math.Abs(f2) < 2000))
                {
                    break;
                }

                const double dt = 0.5, ddv = 0.05;
                Evaluate(container, nodeId, time + dt, dv, out double peT, out double retT, out _);
                Evaluate(container, nodeId, time, dv + ddv, out double peV, out double retV, out _);
                double a = (peT - pe) / dt, b = (peV - pe) / ddv;
                if (double.IsNaN(ret) || double.IsNaN(retT) || double.IsNaN(retV))
                {
                    // No return patch yet: steer the periselene by Δv alone.
                    dv -= f1 / b;
                    continue;
                }

                double c = (retT - ret) / dt, d = (retV - ret) / ddv;
                double det = a * d - b * c;
                if (System.Math.Abs(det) < 1e-12)
                {
                    break;
                }

                double stepT = (d * f1 - b * f2) / det;
                double stepV = (-c * f1 + a * f2) / det;
                time -= Clamp(stepT, 60.0);
                dv -= Clamp(stepV, 5.0);
            }

            commands.EndDrag();
            commands.MoveNode(nodeId, time);
            commands.SetComponents(nodeId, dv, 0, 0);
        }

        static double Clamp(double value, double limit) => System.Math.Max(-limit, System.Math.Min(limit, value));

        /// <summary>Sets the node and reads Core's encounter: periselene altitude and return perigee altitude (NaN when none).</summary>
        public static void Evaluate(IObjectResolver container, int nodeId, double time, double dv, out double periselene, out double perigee, out double soiEntry)
        {
            var commands = container.Resolve<IPlanningCommands>();
            commands.MoveNode(nodeId, time);
            commands.SetComponents(nodeId, dv, 0, 0);
            var universe = container.Resolve<IUniverseReader>();
            universe.TryGetActiveVehicle(out IVehicleReader vehicle);
            FlightPlan plan = container.Resolve<IFlightPlanReader>().PlanOf(vehicle.Id);
            var prediction = new TrajectoryPrediction();
            container.Resolve<ITrajectoryPredictor>().Predict(
                new PredictionRequest(vehicle.ReferenceBody, vehicle.State, universe.Time, 5, 30 * 86400.0, Moon, PredictionPrecision.Dragging),
                plan.Nodes, prediction);
            var readout = new EncounterReadout();
            container.Resolve<IEncounterAnalysis>().Analyse(prediction, PlanTarget.ForBody(Moon), readout);
            bool soi = readout.Kind == EncounterKind.SphereOfInfluence || readout.Kind == EncounterKind.Impact;
            periselene = soi ? readout.PeriapsisAltitude : double.NaN;
            perigee = soi && readout.HasReturn ? readout.ReturnPeriapsisAltitude : double.NaN;
            soiEntry = readout.SoiEntryTime;
        }

        /// <summary>
        /// "Flies" node <paramref name="nodeId"/> impulsively for the coast captures: the vehicle is given the planned post-burn
        /// state now (the burn moved forward in time by the node's lead — the Moon lags by n_M·Δt, a few hundred km of
        /// periselene), and the node is deleted.
        /// </summary>
        public static void FlyNodeImpulsively(IObjectResolver container, int nodeId)
        {
            var universe = container.Resolve<UniverseState>();
            universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState vehicle);
            var plan = container.Resolve<IFlightPlanReader>().PlanOf(vehicle.Id);
            plan.TryGet(nodeId, out ManoeuvreNode node);
            var prediction = new TrajectoryPrediction();
            container.Resolve<ITrajectoryPredictor>().Predict(
                new PredictionRequest(vehicle.ReferenceBody, vehicle.State, universe.Time, 3, 30 * 86400.0, Moon, PredictionPrecision.Fine), plan.Nodes, prediction);
            int index = plan.IndexOf(nodeId);
            TrajectoryPatch after = prediction.Patches[prediction.PatchAfterNode(index)];
            StateVector now = after.StartState;
            container.Resolve<IPlanningCommands>().DeleteNode(nodeId);
            SetState(container, vehicle, after.Body, now.Position, now.Velocity);
            Debug.Log($"PlayCapture: flew node {nodeId} impulsively (dv {node.DeltaVMagnitude:F1} m/s): now on the post-burn conic, r={now.Position.Magnitude / 1000:F0} km.");
        }
    }
}

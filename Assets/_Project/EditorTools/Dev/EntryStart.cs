using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Dev-only start for the entry captures (S5 T5): the stock LV-9's capsule and heat shield alone at the entry interface (121.9 km),
    /// 10.98 km/s inertial at a flight-path angle the scenario names, heading north from the equator — the entry LongRun's setup
    /// (<c>Tests/EditMode/Sim/EntryMission</c>) — at the longitude whose landing point (≈ 2 700 km on) is ocean in the most sunlight, the
    /// shield into the flow and the lift up. Editor tooling only; never in a build.
    /// </summary>
    static class EntryStart
    {
        public static readonly BodyId Earth = new BodyId("earth");

        public const string CapsuleSuffix = " capsule";

        const double InterfaceAltitude = 121_900.0, Speed = 10_980.0, LandingLatitude = 24.0 * MathD.DegreesToRadians, LandingAfter = 900.0;

        /// <summary>The flight-path angle at the interface for this run, rad (set by the scenario before the session starts).</summary>
        public static double FlightPathAngle { get; set; } = -6.5 * MathD.DegreesToRadians;

        /// <summary>Where the landing should come down (S5 T8: <c>entry_land</c> asks for land; the sea otherwise).</summary>
        public static SurfaceKind LandingSurface { get; set; } = SurfaceKind.Water;

        /// <summary>Apex first (S5 T8, <c>entry_apex</c>: the capsule turned about the local vertical by 180°, as the Core test's <c>Backwards</c>).</summary>
        public static bool Backwards { get; set; }

        /// <summary>The longitude chosen for the interface, rad.</summary>
        public static double Longitude { get; private set; }

        /// <summary>The stock LV-9's session reduced to its capsule and heat shield.</summary>
        public static SessionRequest Request(IObjectResolver root)
        {
            root.Resolve<IStockVehicles>().TryGet("lv9", out StockVehicle lv9);
            SessionRequest stock = root.Resolve<IFlowRequests>().StockFlight(lv9);
            return new SessionRequest(Capsule(lv9.Blueprint), stock.AscentProgram, stock.ReturnToAssembly, stock.LaunchSiteId);
        }

        /// <summary>The capsule and the heat shield of <paramref name="full"/> (the first of each), the one whose parent is gone as the root.</summary>
        static VehicleBlueprint Capsule(VehicleBlueprint full)
        {
            var keep = new HashSet<int>();
            foreach (string id in new[] { "capsule_2m5", "heatshield_2m5" })
            {
                foreach (PartPlacement part in full.Parts)
                {
                    if (part.PartId == id)
                    {
                        keep.Add(part.InstanceId);
                        break;
                    }
                }
            }

            var parts = new List<PartPlacement>();
            foreach (PartPlacement part in full.Parts)
            {
                if (keep.Contains(part.InstanceId))
                {
                    parts.Add(keep.Contains(part.ParentInstanceId) ? part
                        : new PartPlacement(part.InstanceId, part.PartId, -1, part.AttachNodeId, part.ParentAttachNodeId, part.Position, part.Rotation, part.Settings));
                }
            }

            return new VehicleBlueprint(full.Name + CapsuleSuffix, parts, new BlueprintStage[0]);
        }

        /// <summary>Places the active vehicle at the interface and sets the entry hold with the lift up.</summary>
        public static void Place(IObjectResolver container)
        {
            var universe = container.Resolve<UniverseState>();
            var frames = container.Resolve<IBodyFrames>();
            universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState vehicle);
            double time = universe.Time;
            Longitude = Daylight(container, time, LandingSurface);
            var where = new GeodeticCoordinate(0, Longitude, InterfaceAltitude);
            Vector3d position = frames.SurfacePosition(Earth, where, time);
            QuaternionD local = frames.LocalFrameToInertial(Earth, where, time);
            double gamma = FlightPathAngle;
            Vector3d velocity = local.Rotate(new Vector3d(0, System.Math.Cos(gamma), System.Math.Sin(gamma))) * Speed;
            Vector3d air = (velocity - frames.RotationVelocityAt(Earth, position)).Normalized;
            ParkingOrbitStart.SetState(container, vehicle, Earth, position, velocity);
            Vector3d up = BankGeometry.LiftUp(position, air);
            vehicle.Attitude = QuaternionD.FromBasis(Vector3d.Cross(up, -air), up, -air);
            if (Backwards)
            {
                Vector3d vertical = position.Normalized;
                vehicle.Attitude = (QuaternionD.AxisAngle(vertical, System.Math.PI) * vehicle.Attitude).Normalized;
            }

            vehicle.PreviousAttitude = vehicle.Attitude;
            Debug.Log($"PlayCapture: placed '{vehicle.Name}' at the interface {InterfaceAltitude / 1000:F1} km, {Speed:F0} m/s inertial, γ {gamma * MathD.RadiansToDegrees:F2} deg, " +
                      $"lon {Longitude * MathD.RadiansToDegrees:F1} deg, heading north, t={time:F0} s (parts {vehicle.Parts.Count})");
        }

        /// <summary>The longitude (5° steps) whose landing point is of <paramref name="kind"/> with the Sun highest at the landing.</summary>
        static double Daylight(IObjectResolver container, double time, SurfaceKind kind)
        {
            var sites = container.Resolve<ILandingSiteReadouts>();
            var terrain = container.Resolve<ITerrainModel>();
            double best = -150 * MathD.DegreesToRadians, bestSun = double.NegativeInfinity;
            for (int k = -36; k < 36; k++)
            {
                double lon = k * 5 * MathD.DegreesToRadians;
                if (terrain.KindAt(Earth, new GeodeticCoordinate(LandingLatitude, lon, 0)) != kind)
                {
                    continue;
                }

                double sun = sites.SunElevation(Earth, LandingLatitude, lon, time + LandingAfter);
                if (sun > bestSun)
                {
                    bestSun = sun;
                    best = lon;
                }
            }

            return best;
        }
    }

    /// <summary>
    /// The entry captures' session start (dev only, installed by <see cref="PlayCapture"/>): the sandbox's own start order, then — when the
    /// session flies the LV-9 capsule — the capsule placed at the interface before the session gate opens.
    /// </summary>
    sealed class EntryStartCommand : ISandboxStartCommand
    {
        readonly SandboxStartOrder _order;
        readonly ISessionRequestSource _request;
        readonly IObjectResolver _container;

        public EntryStartCommand(SandboxStartOrder order, ISessionRequestSource request, IObjectResolver container)
        {
            _order = order;
            _request = request;
            _container = container;
        }

        public async UniTask ExecuteAsync(CancellationToken cancellationToken = default)
        {
            await new SandboxStartCommand(_order).ExecuteAsync(cancellationToken);
            string name = _request.CurrentSession?.Vehicle?.Name;
            if (name != null && name.EndsWith(EntryStart.CapsuleSuffix))
            {
                EntryStart.Place(_container);
            }
        }
    }
}

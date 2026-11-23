using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Planning;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Dev-only start for the <c>descent</c> capture (Sprint 4 T4): the stock LV-9's lander stack — the spacecraft above the
    /// third stage (capsule, service module, lander and legs), the descent engine's stage next — in a 100 km circular lunar orbit
    /// through the Tranquillitatis site, as the LunarLandingMission LongRun flies it: the LOI propellant (912 m/s) drawn from the
    /// descent stage, the orbit retrograde (east to west over the site, as the free return arrives: S6 T11) and the epoch moved to the
    /// Sun's aim over the site behind that approach at the landing (Core's <see cref="ISitePassPlanner.SunCrossing"/>: the lunar morning), the
    /// site targeted, and a deorbit node (100 × 15 km) planned 900 s after the placement. Editor tooling only; never in a build.
    /// </summary>
    static class LunarOrbitStart
    {
        public static readonly BodyId Moon = new BodyId("moon");

        /// <summary>The trimmed blueprint's name ends so (the start command recognises the session by it).</summary>
        public const string LanderStackSuffix = " lander stack";

        /// <summary>The site (brief §D): 0.7° N, 23.5° E, SW Mare Tranquillitatis.</summary>
        public static readonly double SiteLatitude = 0.7 * MathD.DegreesToRadians, SiteLongitude = 23.5 * MathD.DegreesToRadians;

        /// <summary>The orbit and the deorbit: 100 km circular, periapsis 15 km, 16° (orbit angle) before the site; node 900 s on.</summary>
        const double Altitude = 100e3, Periapsis = 15e3, PeriapsisLead = 16.0 * MathD.DegreesToRadians, DeorbitAfter = 900.0;

        /// <summary>Lunar orbit insertion's Δv, already spent from the descent stage (m/s).</summary>
        const double LoiDeltaV = 912.0;

        /// <summary>The deorbit node's id, once planned.</summary>
        public static int DeorbitNode { get; private set; }

        /// <summary>The stock LV-9's session trimmed to its lander stack.</summary>
        public static SessionRequest Request(IObjectResolver root)
        {
            root.Resolve<IStockVehicles>().TryGet("lv9", out StockVehicle lv9);
            SessionRequest stock = root.Resolve<IFlowRequests>().StockFlight(lv9);
            return new SessionRequest(ParkingOrbitStart.Trimmed(lv9.Blueprint, "engine_lander", LanderStackSuffix), stock.AscentProgram,
                stock.ReturnToAssembly, stock.LaunchSiteId);
        }

        /// <summary>Moves the epoch, places the active vehicle, spends the LOI propellant, targets the site and plans the deorbit.</summary>
        public static void Place(IObjectResolver container)
        {
            var universe = container.Resolve<UniverseState>();
            var catalog = container.Resolve<IBodyCatalog>();
            var frames = container.Resolve<IBodyFrames>();
            universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState vehicle);
            CelestialBodyDefinition moon = catalog.Get(Moon);
            double mu = moon.GravitationalParameter, radius = moon.Radius, r = radius + Altitude;
            double vc = System.Math.Sqrt(mu / r), period = MathD.TwoPi * r / vc;
            double rp = radius + Periapsis, va = System.Math.Sqrt(mu * 2 * rp / (r * (r + rp)));
            double landing = DeorbitAfter + 0.5 * period + 700.0;

            // Retrograde, as the free return arrives: the orbit normal against the Moon's spin, the track westward over the site.
            Vector3d pole = frames.AngularVelocity(Moon).Normalized;
            var target = new SurfaceSite(Moon, SiteLatitude, SiteLongitude);
            double aim = container.Resolve<ISitePassPlanner>().SunCrossing(target, universe.Time + landing, container.Resolve<OutboundPlanningSettings>().SunAim, -pole);
            if (double.IsNaN(aim))
            {
                Debug.LogWarning("PlayCapture: no Sun crossing behind a retrograde approach within 31 days; the epoch is left as it is.");
            }

            universe.Restore(double.IsNaN(aim) ? universe.Time : aim - landing, 0, universe.FixedStepSinceBase);
            double now = universe.Time;

            Vector3d site = frames.SurfacePosition(Moon, new GeodeticCoordinate(SiteLatitude, SiteLongitude, 0), now + landing).Normalized;
            Vector3d east = Vector3d.Cross(pole, site).Normalized;
            Vector3d normal = Vector3d.Cross(east, site).Normalized;
            Vector3d deorbitDirection = -QuaternionD.AxisAngle(normal, -PeriapsisLead).Rotate(site);
            Vector3d start = QuaternionD.AxisAngle(normal, -vc / r * DeorbitAfter).Rotate(deorbitDirection);
            Vector3d velocity = Vector3d.Cross(normal, start) * vc;
            ParkingOrbitStart.SetState(container, vehicle, Moon, start * r, velocity);
            vehicle.Attitude = QuaternionD.FromTo(Vector3d.UnitZ, -velocity.Normalized);
            vehicle.PreviousAttitude = vehicle.Attitude;

            double built = container.Resolve<IMassProperties>().Get(vehicle).Mass;
            double spent = SpendLoi(container, vehicle, built);
            container.Resolve<ITargetEditor>().SetTarget(vehicle.Id, PlanTarget.ForSite(Moon, SiteLatitude, SiteLongitude));
            var editor = container.Resolve<IFlightPlanEditor>();
            DeorbitNode = editor.Add(vehicle.Id, now + DeorbitAfter).NodeId;
            editor.SetComponents(vehicle.Id, DeorbitNode, -(vc - va), 0, 0);
            double sun = container.Resolve<ILandingSiteReadouts>().SunElevation(Moon, SiteLatitude, SiteLongitude, now + landing);
            var passes = container.Resolve<ISitePassPlanner>();
            double tail = passes.SunOffTail(target, passes.TrackOver(target, normal, now + landing), now + landing);
            Debug.Log($"PlayCapture: placed '{vehicle.Name}' in a {Altitude / 1000:F0} km lunar orbit at t={now:F0} s, {built / 1000:F2} t built, " +
                      $"{spent / 1000:F2} t LOI propellant drawn; deorbit node {DeorbitNode} {vc - va:F2} m/s retrograde in {DeorbitAfter:F0} s; " +
                      $"Sun {sun * 180 / System.Math.PI:F1} deg over the site at the planned landing, {tail * 180 / System.Math.PI:F1} deg off the approach's tail (stages {vehicle.StageCount}, parts {vehicle.Parts.Count}).");
        }

        /// <summary>Draws the LOI's propellant from the descent stage's section (the lander engine's mixture); returns the mass drawn.</summary>
        static double SpendLoi(IObjectResolver container, VehicleState vehicle, double built)
        {
            var parts = container.Resolve<IPartCatalog>();
            int index = -1;
            for (int i = 0; i < vehicle.Parts.Count && index < 0; i++)
            {
                // The descent stage's own tanks (the return stage flies the same engine: drawing from its section emptied S11 RETURN).
                index = vehicle.Parts[i].DefinitionId == "lander_descent_3m7" ? i : -1;
            }

            EngineModuleDefinition engine = null;
            foreach (IPartModuleDefinition module in parts.Get("engine_lander").Modules)
            {
                engine = module as EngineModuleDefinition ?? engine;
            }

            if (index < 0 || engine == null)
            {
                return 0.0;
            }

            double drawn = built * (1 - System.Math.Exp(-LoiDeltaV / (engine.VacuumIsp * PhysicalConstants.StandardGravity)));
            int section = container.Resolve<IVehicleTopology>().Get(vehicle).Section[index];
            var source = container.Resolve<IPropellantSource>();
            double total = 0;
            foreach (PropellantRatio ratio in engine.Propellants)
            {
                total += source.Draw(vehicle, section, ratio.Resource, drawn * ratio.MassFraction);
            }

            vehicle.InvalidateMass();
            return total;
        }
    }
}

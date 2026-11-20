using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Vehicles;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Dev only (look captures, Sprint 4 T7): puts the stock LV-9's lander stack — descent stage with its legs, the return stage
    /// and the capsule — straight into a state at the Moon, replacing the session's vehicle: in a circular orbit, hovering
    /// (the caller pauses the clock: no descent guidance exists yet) or standing on its legs. Also moves the session clock to a
    /// chosen Sun elevation at a place. Self-contained under this name: the map branch's "start in orbit" is separate.
    /// </summary>
    static class MoonStart
    {
        /// <summary>The landing region (M4 brief §E): SW Mare Tranquillitatis.</summary>
        public const double SiteLatitudeDegrees = 0.70, SiteLongitudeDegrees = 23.50;

        static readonly BodyId Moon = new BodyId("moon");
        static readonly BodyId Sun = new BodyId("sun");

        /// <summary>The LV-9 parts above its spacecraft decoupler (instance ids of <c>Lv9ContentBuilder</c>).</summary>
        static readonly HashSet<int> LanderStack = new HashSet<int> { 1, 2, 3, 4, 5, 6, 20, 21, 22, 23, 24, 25, 26, 30, 31, 32, 33 };

        /// <summary>Moves the universe clock to the first time after now when the Sun stands <paramref name="elevationDegrees"/> above the horizon at the place, rising (morning).</summary>
        public static double SetSunElevation(IObjectResolver container, double latitudeDegrees, double longitudeDegrees, double elevationDegrees)
        {
            var state = container.Resolve<UniverseState>();
            double from = state.Time;
            double step = 1800.0;
            double previous = SunElevation(container, latitudeDegrees, longitudeDegrees, from);
            for (double t = from + step; t < from + 31.0 * 86400.0; t += step)
            {
                double now = SunElevation(container, latitudeDegrees, longitudeDegrees, t);
                if (previous < elevationDegrees && now >= elevationDegrees)
                {
                    double lo = t - step, hi = t;
                    for (int i = 0; i < 40; i++)
                    {
                        double mid = 0.5 * (lo + hi);
                        if (SunElevation(container, latitudeDegrees, longitudeDegrees, mid) < elevationDegrees) lo = mid; else hi = mid;
                    }

                    state.Restore(hi, 0, 0);
                    Debug.Log($"PlayCapture: clock moved to t={hi:F0} ({(hi - from) / 86400.0:F2} d later): Sun {SunElevation(container, latitudeDegrees, longitudeDegrees, hi):F2}° up at ({latitudeDegrees:F2}, {longitudeDegrees:F2}).");
                    return hi;
                }

                previous = now;
            }

            throw new InvalidOperationException("No such Sun elevation within a lunar day.");
        }

        /// <summary>The Sun's elevation above the Moon's local horizon at a place, degrees.</summary>
        public static double SunElevation(IObjectResolver container, double latitudeDegrees, double longitudeDegrees, double time)
        {
            var frames = container.Resolve<IBodyFrames>();
            var ephemeris = container.Resolve<IEphemeris>();
            var where = new GeodeticCoordinate(latitudeDegrees * MathD.DegreesToRadians, longitudeDegrees * MathD.DegreesToRadians, 0);
            Vector3d place = frames.SurfacePosition(Moon, where, time);
            Vector3d toSun = (ephemeris.StateRelativeTo(Sun, Moon, time).Position - place).Normalized;
            return System.Math.Asin(MathD.Clamp(Vector3d.Dot(toSun, place.Normalized), -1, 1)) * MathD.RadiansToDegrees;
        }

        /// <summary>The longitude (degrees) where the Sun stands at <paramref name="elevationDegrees"/> on the morning side of the equator now.</summary>
        public static double MorningLongitude(IObjectResolver container, double elevationDegrees)
        {
            double time = container.Resolve<UniverseState>().Time;
            double best = 0, bestError = double.MaxValue;
            for (double lon = -180; lon < 180; lon += 0.05)
            {
                double e = SunElevation(container, 0, lon, time);
                double rising = SunElevation(container, 0, lon - 0.5, time) < e ? 1 : 0;
                double error = System.Math.Abs(e - elevationDegrees);
                if (rising > 0 && error < bestError)
                {
                    bestError = error;
                    best = lon;
                }
            }

            return best;
        }

        /// <summary>A circular orbit, <paramref name="altitude"/> m above the datum, passing over the place heading east now.</summary>
        public static VehicleState Orbit(IObjectResolver container, double latitudeDegrees, double longitudeDegrees, double altitude)
        {
            double time = container.Resolve<UniverseState>().Time;
            var frames = container.Resolve<IBodyFrames>();
            CelestialBodyDefinition moon = container.Resolve<IBodyCatalog>().Get(Moon);
            var where = new GeodeticCoordinate(latitudeDegrees * MathD.DegreesToRadians, longitudeDegrees * MathD.DegreesToRadians, altitude);
            QuaternionD local = frames.LocalFrameToInertial(Moon, where, time);
            Vector3d position = frames.SurfacePosition(Moon, where, time);
            Vector3d velocity = local.Rotate(Vector3d.UnitX) * System.Math.Sqrt(moon.GravitationalParameter / position.Magnitude);
            return Replace(container, new VehiclePlacement(Moon, new StateVector(position, velocity), local, Vector3d.Zero, Situation.Flying), false);
        }

        /// <summary>
        /// Hovering upright <paramref name="radarAltitude"/> m above the ground at the place, at rest over the surface, legs down.
        /// The caller pauses the clock (a dev hold; there is no descent program yet).
        /// </summary>
        public static VehicleState Hover(IObjectResolver container, double latitudeDegrees, double longitudeDegrees, double radarAltitude) =>
            AboveGround(container, latitudeDegrees, longitudeDegrees, radarAltitude);

        /// <summary>
        /// Standing on its legs at the place: placed with its lowest pad <paramref name="clearance"/> m above the ground under it, at rest
        /// over the surface; the contact model lets it settle (a drop of a few centimetres) and the surface hold takes it.
        /// </summary>
        public static VehicleState Landed(IObjectResolver container, double latitudeDegrees, double longitudeDegrees, double clearance = 0.03) =>
            AboveGround(container, latitudeDegrees, longitudeDegrees, clearance);

        static VehicleState AboveGround(IObjectResolver container, double latitudeDegrees, double longitudeDegrees, double padClearance)
        {
            double time = container.Resolve<UniverseState>().Time;
            var frames = container.Resolve<IBodyFrames>();
            var terrain = container.Resolve<ITerrainModel>();
            double radius = container.Resolve<IBodyCatalog>().Get(Moon).Radius;
            var where = new GeodeticCoordinate(latitudeDegrees * MathD.DegreesToRadians, longitudeDegrees * MathD.DegreesToRadians, 0);
            QuaternionD local = frames.LocalFrameToInertial(Moon, where, time);

            // First at a guess, legs deployed at once; then lifted so the lowest pad clears the ground under it by the clearance.
            Vector3d guess = frames.SurfacePosition(Moon, where, time) * ((radius + terrain.HeightAt(Moon, where) + 50.0) / radius);
            VehicleState vehicle = Replace(container, Placement(container, guess, local), true);
            var candidates = new ContactCandidate[16];
            int count = container.Resolve<IContactGeometry>().Collect(vehicle, time, ref candidates);
            double lift = double.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (candidates[i].Leg == null)
                {
                    continue;
                }

                Vector3d pad = guess + vehicle.Attitude.Rotate(candidates[i].Point);
                GeodeticCoordinate under = frames.ToGeodetic(Moon, pad, time);
                double ground = radius + terrain.HeightAt(Moon, under);
                lift = System.Math.Max(lift, ground + padClearance - pad.Magnitude);
            }

            Vector3d position = guess + guess.Normalized * lift;
            vehicle = Replace(container, Placement(container, position, local), true);
            GeodeticCoordinate at = frames.ToGeodetic(Moon, position, time);
            Debug.Log($"PlayCapture: lander placed at ({at.Latitude * MathD.RadiansToDegrees:F4}, {at.Longitude * MathD.RadiansToDegrees:F4}), ground {terrain.HeightAt(Moon, at):F1} m, " +
                      $"pads {padClearance:F2} m above it ({count} contact points).");
            return vehicle;
        }

        /// <summary>
        /// Moves the active vehicle (kept upright, at rest over the surface) so its lowest pad is <paramref name="radarAltitude"/> m above
        /// the ground under the place — a dev hold for paused captures; the previous pose is overwritten so nothing interpolates.
        /// </summary>
        public static void MoveTo(IObjectResolver container, double latitudeDegrees, double longitudeDegrees, double radarAltitude)
        {
            var state = container.Resolve<UniverseState>();
            state.TryGetVehicle(state.ActiveVehicleId, out VehicleState vehicle);
            double time = state.Time;
            var frames = container.Resolve<IBodyFrames>();
            var terrain = container.Resolve<ITerrainModel>();
            double radius = container.Resolve<IBodyCatalog>().Get(Moon).Radius;
            var where = new GeodeticCoordinate(latitudeDegrees * MathD.DegreesToRadians, longitudeDegrees * MathD.DegreesToRadians, 0);
            QuaternionD local = frames.LocalFrameToInertial(Moon, where, time);
            vehicle.Attitude = local;
            vehicle.PreviousAttitude = local;
            vehicle.AngularVelocity = Vector3d.Zero;
            double padDepth = PadDepth(container, vehicle, time);
            Vector3d up = frames.SurfacePosition(Moon, where, time).Normalized;
            // State.Position is the centre of mass; the frame origin (where the pads are measured from) is above it.
            container.Resolve<IUniverseReader>().TryGetActiveVehicle(out IVehicleReader reader);
            Vector3d frameOrigin = up * (radius + terrain.HeightAt(Moon, where) + radarAltitude + padDepth);
            vehicle.Position = frameOrigin + local.Rotate(reader.CentreOfMass);
            vehicle.Velocity = frames.RotationVelocityAt(Moon, vehicle.Position);
            vehicle.PreviousReferencePosition = reader.ReferencePosition;
        }

        /// <summary>A circular orbit about the Earth, <paramref name="altitude"/> m up, over the equator at longitude 0 now, heading east.</summary>
        public static VehicleState EarthOrbit(IObjectResolver container, double altitude)
        {
            var earth = new BodyId("earth");
            double time = container.Resolve<UniverseState>().Time;
            var frames = container.Resolve<IBodyFrames>();
            CelestialBodyDefinition body = container.Resolve<IBodyCatalog>().Get(earth);
            var where = new GeodeticCoordinate(0, 0, altitude);
            QuaternionD local = frames.LocalFrameToInertial(earth, where, time);
            Vector3d position = frames.SurfacePosition(earth, where, time);
            Vector3d velocity = local.Rotate(Vector3d.UnitX) * System.Math.Sqrt(body.GravitationalParameter / position.Magnitude);
            return Replace(container, new VehiclePlacement(earth, new StateVector(position, velocity), local, Vector3d.Zero, Situation.Flying), false);
        }

        /// <summary>The scene direction from the floating origin to a body's centre now.</summary>
        public static Vector3 SceneDirectionTo(IObjectResolver container, BodyId body) =>
            Spatium.Gameplay.Space.SceneSpace.ToScene(container.Resolve<Spatium.Gameplay.Space.IFloatingOrigin>().OffsetTo(body, Vector3d.Zero).Normalized);

        /// <summary>How far the lowest deployed pad is below the vehicle origin along the vehicle's +Z (its up when standing), m.</summary>
        static double PadDepth(IObjectResolver container, VehicleState vehicle, double time)
        {
            var candidates = new ContactCandidate[16];
            int count = container.Resolve<IContactGeometry>().Collect(vehicle, time, ref candidates);
            double depth = 0;
            for (int i = 0; i < count; i++)
            {
                if (candidates[i].Leg != null)
                {
                    depth = System.Math.Max(depth, -candidates[i].Point.Z);
                }
            }

            return depth;
        }

        /// <summary>Compass bearing (degrees from north, east positive) and elevation of a body as seen from the active vehicle's place now.</summary>
        public static (double azimuth, double elevation) BearingOf(IObjectResolver container, BodyId body)
        {
            var state = container.Resolve<UniverseState>();
            state.TryGetVehicle(state.ActiveVehicleId, out VehicleState vehicle);
            var frames = container.Resolve<IBodyFrames>();
            BodyId home = vehicle.ReferenceBody;
            GeodeticCoordinate where = frames.ToGeodetic(home, vehicle.Position, state.Time);
            QuaternionD local = frames.LocalFrameToInertial(home, where, state.Time);
            Vector3d to = local.Inverse.Rotate((container.Resolve<IEphemeris>().StateRelativeTo(body, home, state.Time).Position - vehicle.Position).Normalized);
            return (System.Math.Atan2(to.X, to.Y) * MathD.RadiansToDegrees, System.Math.Asin(MathD.Clamp(to.Z, -1, 1)) * MathD.RadiansToDegrees);
        }

        /// <summary>
        /// The active vehicle's leg pads now: scene positions (through the floating origin) and how far each is above (+) or below (−)
        /// the Core ground under it, m — the render-versus-contact check of the footpad shot.
        /// </summary>
        public static List<(Vector3 scene, double clearance)> Pads(IObjectResolver container)
        {
            var state = container.Resolve<UniverseState>();
            state.TryGetVehicle(state.ActiveVehicleId, out VehicleState vehicle);
            var frames = container.Resolve<IBodyFrames>();
            var terrain = container.Resolve<ITerrainModel>();
            var origin = container.Resolve<Spatium.Gameplay.Space.IFloatingOrigin>();
            double radius = container.Resolve<IBodyCatalog>().Get(Moon).Radius;
            var candidates = new ContactCandidate[16];
            int count = container.Resolve<IContactGeometry>().Collect(vehicle, state.Time, ref candidates);
            container.Resolve<IUniverseReader>().TryGetActiveVehicle(out IVehicleReader reader);
            var pads = new List<(Vector3, double)>();
            for (int i = 0; i < count; i++)
            {
                if (candidates[i].Leg == null)
                {
                    continue;
                }

                Vector3d pad = reader.ReferencePosition + vehicle.Attitude.Rotate(candidates[i].Point);
                GeodeticCoordinate under = frames.ToGeodetic(Moon, pad, state.Time);
                pads.Add((origin.ToScene(Moon, pad), pad.Magnitude - radius - terrain.HeightAt(Moon, under)));
            }

            return pads;
        }

        static VehiclePlacement Placement(IObjectResolver container, Vector3d position, QuaternionD attitude)
        {
            Vector3d velocity = container.Resolve<IBodyFrames>().RotationVelocityAt(Moon, position);
            return new VehiclePlacement(Moon, new StateVector(position, velocity), attitude, Vector3d.Zero, Situation.Flying);
        }

        /// <summary>Builds the lander stack at the placement, makes it the active vehicle and removes every other vehicle.</summary>
        static VehicleState Replace(IObjectResolver container, in VehiclePlacement placement, bool legsDown)
        {
            var state = container.Resolve<UniverseState>();
            container.Resolve<IStockVehicles>().TryGet("lv9", out StockVehicle lv9);
            VehicleState vehicle = container.Resolve<IVehicleFactory>().Create(LanderOf(lv9.Blueprint), placement);
            state.Vehicles.RemoveAll(v => v.Id != vehicle.Id);
            state.ActiveVehicleId = vehicle.Id;
            if (legsDown)
            {
                // Deployed long enough ago to be fully down now.
                container.Resolve<ILandingGearCommands>().Deploy(vehicle, state.Time - 1000.0);
            }

            return vehicle;
        }

        /// <summary>LV-9's spacecraft above the decoupler, with the stages that fire it (descent engine, lift-off, return engine, shield).</summary>
        static VehicleBlueprint LanderOf(VehicleBlueprint lv9)
        {
            var parts = new List<PartPlacement>();
            for (int i = 0; i < lv9.Parts.Count; i++)
            {
                if (LanderStack.Contains(lv9.Parts[i].InstanceId))
                {
                    parts.Add(lv9.Parts[i]);
                }
            }

            var stages = new List<BlueprintStage>();
            for (int i = 0; i < lv9.Stages.Count; i++)
            {
                var ids = new List<int>();
                foreach (int id in lv9.Stages[i].PartInstanceIds)
                {
                    if (LanderStack.Contains(id))
                    {
                        ids.Add(id);
                    }
                }

                if (ids.Count > 0)
                {
                    stages.Add(new BlueprintStage(ids));
                }
            }

            return new VehicleBlueprint("LV-9 lander", parts, stages, VehicleBlueprint.NoAscentStages);
        }
    }
}

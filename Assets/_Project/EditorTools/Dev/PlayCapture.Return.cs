using System;
using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Recovery;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Recovery;
using Spatium.Gameplay.Sea;
using Spatium.Gameplay.Vehicles;
using Spatium.EditorTools.Content;
using UnityEditor;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The look of coming home (Sprint 5 T7), headless:
    /// <list type="bullet">
    /// <item><c>entry_look</c> — the stock capsule (LV-9's capsule and heat shield) placed at the entry interface the way the Core LongRun
    /// does (121.9 km, 10.98 km/s inertial, γ −6.5°, along the equator) and flown by the game's own ENTRY program: the day entry (first
    /// glow, peak heating, the wake wide, the cockpit window at peak, drogues, mains, 1 km above the sea, the splash, afloat with the Sun
    /// low), then a night entry to its peak heating (close, the wake, the cockpit), then the capsule with its service module left on
    /// (the module glowing, then broken off). Quiet stretches are flown at full physics in one frame (the coordinator's own steps).</item>
    /// <item><c>sea_look</c> — the sea alone, the capsule held (paused) over open ocean at 10 km, 1 km, 50 m and the surface, at noon,
    /// with the Sun low and at night.</item>
    /// <item><c>moon_terminator</c> — review fixes: the Moon's ground at PDI with the Sun just below the local horizon, and landed at an
    /// 11° Sun (the terrain-detail seam), each with the terrain's shadow casting on and off (the diagnosis).</item>
    /// <item><c>cockpit_stage</c> — review fix: the cockpit view kept across a staging (the capsule's shell stays hidden).</item>
    /// </list>
    /// The parachutes are drawn by a capture-only stand-in (<see cref="CanopyStandIn"/>) until T5's parachute view lands: it poses the
    /// look assets (<c>FX/CanopyDrogue</c>, <c>FX/CanopyMain</c>) from <see cref="IParachuteReadouts"/>.
    /// </summary>
    static partial class PlayCapture
    {
        static readonly BodyId EarthBody = new BodyId("earth");
        const double InterfaceAltitude = 121_900.0, InterfaceSpeed = 10_980.0, InterfaceGamma = -6.5 * MathD.DegreesToRadians;
        static Action<Context> s_everyFrame;

        static bool BuildReturn(string name, List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            void Shot(double t, string shot) => At(t, c => Capture(c, shot));
            void Frames(double from, double to, string what)
            {
                At(from, FramesStart);
                for (double t = from + 1.0 / 60.0; t < to; t += 1.0 / 60.0)
                {
                    At(t, FrameSample);
                }

                At(to, c => FramesReport(c, what));
            }

            switch (name)
            {
                case "entry_look":
                {
                    At(0.05, c => s_everyFrame = CanopyStandIn.Update);
                    // Day: from the morning side heading west, toward the dawn terminator: the peak in daylight, the splash with the Sun low.
                    At(0.1, c => FlyRequest(c, CapsuleRequest(c.Container, false)));
                    At(0.5, HideHud);
                    At(0.6, c => PlaceAtInterface(c, -55.0, west: true));
                    At(0.7, c => c.Autopilot.Engage(FlightProgramId.Entry));
                    At(0.8, c => FastForward(c, x => Flux(x) > 1.2e5, 900, "first glow"));
                    At(0.85, c => c.Camera.SetOrbit(Heading(c) + 35f, 4f, 22f));
                    Shot(2.8, "01_first_glow");
                    At(2.9, c => FastForwardToPeak(c));
                    At(2.95, c => c.Camera.SetOrbit(Heading(c) + 40f, -6f, 26f));
                    Frames(3.2, 4.9, "entry plasma at peak heating, close");
                    Shot(5.0, "02_peak_heating_day");
                    At(5.05, c => c.Camera.SetOrbit(Heading(c) + 100f, 10f, 230f));
                    Shot(6.5, "03_wake_wide_day");
                    At(6.55, Cockpit);
                    At(6.6, c => Head(c, 0f, 18f, 75f));
                    Shot(8.5, "04_cockpit_window_peak_day");
                    At(8.55, c => c.Container.Resolve<ICameraModeCommands>().Select(CameraMode.Chase));
                    At(8.6, c => FastForward(c, x => ChuteOut(x, 0), 900, "drogues"));
                    At(8.65, c => FastForward(c, x => false, 3.0, "drogues filling"));
                    At(8.7, c => c.Camera.SetOrbit(Heading(c) + 70f, -20f, 45f));
                    Shot(10.5, "05_drogues");
                    At(10.6, c => FastForward(c, x => ChuteOut(x, 1), 600, "mains"));
                    At(10.65, c => FastForward(c, x => false, 10.0, "mains filling"));
                    At(10.7, c => c.Camera.SetOrbit(Heading(c) + 60f, -25f, 80f));
                    Shot(12.5, "06_mains");
                    At(12.6, c => FastForward(c, x => Altitude(x) < 1000.0, 900, "1 km"));
                    At(12.65, c => c.Camera.SetOrbit(Heading(c) + 90f, 28f, 70f));
                    Shot(14.5, "07_1km_above_sea");
                    // From 60 m at ~8.5 m/s the capsule meets the water about 7 s later, flown in real time.
                    At(14.6, c => FastForward(c, x => Altitude(x) < 60.0, 600, "60 m"));
                    At(14.65, c => c.Camera.SetOrbit(Heading(c) + 150f, 3f, 32f));
                    At(20.0, c => LogSplash(c));
                    Shot(22.0, "08_splash");
                    Shot(22.6, "08b_splash_spray");
                    At(22.7, c => LogSplash(c));
                    At(30.0, c => c.Camera.SetOrbit(Heading(c) + 200f, 2f, 16f));
                    Frames(31.0, 33.8, "afloat: ocean surface, splash foam");
                    Shot(34.0, "09_afloat_low_sun");
                    At(34.1, c => c.Camera.SetOrbit(Heading(c) + 120f, 12f, 60f));
                    Shot(36.0, "10_afloat_foam_wide");

                    // Night: the peak over the dark side.
                    At(36.2, c => FlyRequest(c, CapsuleRequest(c.Container, false)));
                    At(36.6, c => PlaceAtInterface(c, 175.0, west: true));
                    At(36.7, c => c.Autopilot.Engage(FlightProgramId.Entry));
                    At(36.8, c => FastForwardToPeak(c));
                    At(36.85, c => c.Camera.SetOrbit(Heading(c) + 40f, -6f, 26f));
                    Shot(39.0, "11_peak_heating_night");
                    At(39.05, c => c.Camera.SetOrbit(Heading(c) + 100f, 10f, 230f));
                    Shot(40.5, "12_wake_wide_night");
                    At(40.55, Cockpit);
                    At(40.6, c => Head(c, 0f, 18f, 75f));
                    Shot(42.5, "13_cockpit_window_peak_night");
                    At(42.55, c => c.Container.Resolve<ICameraModeCommands>().Select(CameraMode.Chase));

                    // A stage left on: the service module ahead of the shield takes the heat, glows and fails.
                    At(42.8, c => FlyRequest(c, CapsuleRequest(c.Container, true)));
                    At(43.2, c => PlaceAtInterface(c, -55.0, west: true));
                    At(43.3, c => c.Flight.SetHoldMode(AttitudeMode.Free));
                    At(43.4, c => FastForward(c, x => HottestRatio(x) > 0.85, 600, "service module hot"));
                    At(43.45, c => c.Camera.SetOrbit(Heading(c) + 50f, 0f, 30f));
                    Shot(45.0, "14_stage_left_on_glowing");
                    At(45.1, c => FastForward(c, x => PartCount(x) < 3, 300, "service module lost"));
                    At(45.15, c => FastForward(c, x => false, 1.5, "after the break"));
                    At(45.2, c => c.Camera.SetOrbit(Heading(c) + 50f, 0f, 40f));
                    Shot(47.0, "15_stage_left_on_broken_off");
                    At(47.1, c => s_everyFrame = null);
                    return true;
                }

                case "entry_diag":
                {
                    // Dev diagnosis: the close peak-heating view with each part of the plasma switched off in turn.
                    At(0.1, c => FlyRequest(c, CapsuleRequest(c.Container, false)));
                    At(0.5, HideHud);
                    At(0.6, c => PlaceAtInterface(c, -55.0, west: true));
                    At(0.7, c => c.Autopilot.Engage(FlightProgramId.Entry));
                    At(0.8, c => FastForwardToPeak(c));
                    At(0.85, c => { c.Warp.TogglePause(); c.Camera.SetOrbit(Heading(c) + 40f, -6f, 26f); });
                    string[] parts = { "none", "Plasma Light", "Sparks", "Shock", "Wake", "vis0", "capsule" };
                    for (int i = 0; i < parts.Length; i++)
                    {
                        string off = parts[i];
                        double t = 2.5 + 1.5 * i;
                        At(t, c => DiagOff(c, off));
                        Shot(t + 1.2, $"0{i}_off_{off.Replace(' ', '_')}");
                    }

                    return true;
                }

                case "sea_night_diag":
                {
                    // Dev diagnosis: why the night sea renders black — with and without the ocean surface, and high above the clouds.
                    At(0.1, c => FlyRequest(c, CapsuleRequest(c.Container, false)));
                    At(0.5, HideHud);
                    At(0.6, c => HoldOverSea(c, 180.0, 1000.0));
                    At(0.65, c => c.Camera.SetOrbit(SunBearing(c) + 150f, 14f, 40f));
                    Shot(3.0, "01_night_1km");
                    At(3.1, c => OceanRendering(false));
                    Shot(4.5, "02_night_1km_no_ocean");
                    At(4.6, c => OceanRendering(true));
                    At(4.7, c => HoldOverSea(c, 180.0, 60000.0));
                    Shot(7.0, "03_night_60km");
                    At(7.1, c => HoldOverSea(c, 150.0, 1000.0));
                    Shot(9.5, "04_late_evening_1km");
                    return true;
                }

                case "sea_look":
                {
                    At(0.1, c => FlyRequest(c, CapsuleRequest(c.Container, false)));
                    At(0.5, HideHud);
                    double t = 0.6;
                    (string label, double hour)[] suns = { ("noon", 0.0), ("low_sun", -80.0), ("night", 180.0) };
                    (string label, double altitude, float elevation, float distance)[] heights =
                    {
                        ("10km", 10000.0, 18f, 40f), ("1km", 1000.0, 14f, 40f), ("50m", 50.0, 8f, 45f), ("surface", 1.5, 3f, 22f),
                    };
                    int n = 1;
                    foreach ((string sun, double hour) in suns)
                    {
                        foreach ((string label, double altitude, float elevation, float distance) in heights)
                        {
                            double h = hour, a = altitude;
                            float e = elevation, d = distance;
                            string shot = $"{n:D2}_{sun}_{label}";
                            At(t, c => HoldOverSea(c, h, a));
                            At(t + 0.05, c => c.Camera.SetOrbit(SunBearing(c) + 150f, e, d));
                            Shot(t + 2.5, shot);
                            t += 2.7;
                            n++;
                        }
                    }

                    return true;
                }

                case "moon_terminator":
                {
                    const double Lat = MoonStart.SiteLatitudeDegrees, Lon = MoonStart.SiteLongitudeDegrees;
                    At(0.02, c => Get<Spatium.Gameplay.Bodies.ITerrainLoader>(c).Request(new BodyId("moon")));
                    At(0.05, c =>
                    {
                        double started = Time.realtimeSinceStartupAsDouble;
                        s_holdAt = 0.05;
                        s_hold = ctx => !Get<IHeightFieldSource>(ctx).TryGet(new BodyId("moon"), out _) && Time.realtimeSinceStartupAsDouble - started < 60.0;
                    });
                    At(0.1, HideHud);
                    At(0.2, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, -1.0));
                    At(0.3, c => HoverPaused(c, Lat, Lon, 15000));
                    At(0.35, c => c.Camera.SetOrbit(SunBearing(c) + 180f, 14f, 70f));
                    Shot(4.0, "01_pdi_sun_below_horizon");
                    At(4.05, c => TerrainShadows(false));
                    Shot(5.5, "02_pdi_sun_below_horizon_no_terrain_casting");
                    At(5.55, c => TerrainShadows(true));
                    At(5.6, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, 11.0));
                    At(5.7, c => { ResumeClock(c); MoonStart.Landed(c.Container, Lat, Lon); });
                    At(5.8, c => c.Camera.SetOrbit(SunBearing(c) + 120f, 22f, 90f));
                    Shot(10.0, "03_landed_11deg");
                    At(10.05, c => TerrainShadows(false));
                    Shot(11.5, "04_landed_11deg_no_terrain_casting");
                    At(11.55, c => TerrainShadows(true));
                    return true;
                }

                case "cockpit_stage":
                {
                    At(0.1, c => FlyRequest(c, CapsuleRequest(c.Container, true)));
                    At(0.5, c =>
                    {
                        ParkingOrbitStart.PlaceInOrbit(c.Container, ParkingOrbitStart.ParkingAltitude, 0.0, 0.0);
                        c.Flight.SetHoldMode(AttitudeMode.Free);
                        SunlitEarthView(c, 35.0, 38.0);
                    });
                    At(0.6, Cockpit);
                    Shot(3.0, "01_cockpit_before_staging");
                    At(3.1, c => c.Flight.RequestStage());
                    At(3.4, c => c.Flight.RequestStage());
                    At(4.0, c => Debug.Log($"PlayCapture: after staging the vehicle has {PartCount(c)} parts; cockpit shown " +
                                           $"{c.Container.Resolve<Spatium.Gameplay.Cockpit.ICockpitInterior>().Shown}"));
                    Shot(5.0, "02_cockpit_after_staging");
                    return true;
                }

                default:
                    return false;
            }
        }

        // ---- set-up ---------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A stock flight of LV-9's capsule and heat shield (the return vehicle), with its service module still on when
        /// <paramref name="withService"/> (the stage left attached): their parts and the stages that only hold them.
        /// </summary>
        static SessionRequest CapsuleRequest(IObjectResolver root, bool withService)
        {
            root.Resolve<IStockVehicles>().TryGet("lv9", out StockVehicle lv9);
            SessionRequest stock = root.Resolve<IFlowRequests>().StockFlight(lv9);
            var keep = new HashSet<string> { "capsule_2m5", "heatshield_2m5" };
            if (withService)
            {
                keep.Add("service_3m7");
            }

            var ids = new HashSet<int>();
            var parts = new List<PartPlacement>();
            foreach (PartPlacement part in lv9.Blueprint.Parts)
            {
                if (keep.Contains(part.PartId))
                {
                    parts.Add(part);
                    ids.Add(part.InstanceId);
                }
            }

            var stages = new List<BlueprintStage>();
            foreach (BlueprintStage stage in lv9.Blueprint.Stages)
            {
                bool all = stage.PartInstanceIds.Count > 0;
                foreach (int id in stage.PartInstanceIds)
                {
                    all &= ids.Contains(id);
                }

                if (all)
                {
                    stages.Add(stage);
                }
            }

            var blueprint = new VehicleBlueprint(lv9.Blueprint.Name + (withService ? " capsule and service module" : " capsule"), parts, stages);
            Debug.Log($"PlayCapture: capsule request: {parts.Count} parts, {stages.Count} stages.");
            return new SessionRequest(blueprint, stock.AscentProgram, stock.ReturnToAssembly, stock.LaunchSiteId);
        }

        /// <summary>
        /// The active vehicle at the entry interface over the equator, <paramref name="hourAngle"/> degrees from local noon (negative:
        /// morning), heading west or east at the LongRun's speed and flight-path angle, its heat shield into the flow and lift up.
        /// </summary>
        static void PlaceAtInterface(Context c, double hourAngle, bool west)
        {
            var universe = c.Container.Resolve<UniverseState>();
            if (!universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState vehicle))
            {
                throw new InvalidOperationException("PlayCapture: no active vehicle to place at the entry interface.");
            }

            var frames = c.Container.Resolve<IBodyFrames>();
            double time = universe.Time;
            double longitude = SubsolarLongitude(c) + hourAngle * MathD.DegreesToRadians;
            var where = new GeodeticCoordinate(0.0, MathD.WrapPi(longitude), InterfaceAltitude);
            Vector3d position = frames.SurfacePosition(EarthBody, where, time);
            QuaternionD local = frames.LocalFrameToInertial(EarthBody, where, time);
            double east = west ? -1.0 : 1.0;
            Vector3d velocity = local.Rotate(new Vector3d(east * System.Math.Cos(InterfaceGamma), 0.0, System.Math.Sin(InterfaceGamma))) * InterfaceSpeed;
            ParkingOrbitStart.SetState(c.Container, vehicle, EarthBody, position, velocity);
            Vector3d air = (velocity - frames.RotationVelocityAt(EarthBody, position)).Normalized;
            Vector3d up = BankGeometry.LiftUp(position, air);
            QuaternionD attitude = QuaternionD.FromBasis(Vector3d.Cross(up, -air), up, -air);
            vehicle.Attitude = attitude;
            vehicle.PreviousAttitude = attitude;
            Debug.Log($"PlayCapture: entry interface at longitude {where.Longitude * MathD.RadiansToDegrees:F1}°, {hourAngle:F0}° from noon, heading " +
                      $"{(west ? "west" : "east")}; {vehicle.Parts.Count} parts.");
        }

        /// <summary>The active vehicle held (clock paused) <paramref name="altitude"/> m over open ocean on the equator near <paramref name="hourAngle"/>.</summary>
        static void HoldOverSea(Context c, double hourAngle, double altitude)
        {
            var universe = c.Container.Resolve<UniverseState>();
            universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState vehicle);
            var frames = c.Container.Resolve<IBodyFrames>();
            c.Container.Resolve<ILandSeaMaskSource>().TryGet(EarthBody, out LandSeaMask mask);
            double longitude = SubsolarLongitude(c) + hourAngle * MathD.DegreesToRadians;
            // The nearest longitude on the equator whose surroundings (±60 km) are all sea.
            for (int k = 0; k < 360 && mask != null; k++)
            {
                double tryAt = longitude + (k % 2 == 0 ? 1 : -1) * (k / 2) * MathD.DegreesToRadians;
                if (mask.IsWater(0.0, tryAt) && mask.IsWater(0.0, tryAt + 0.01) && mask.IsWater(0.0, tryAt - 0.01) && mask.IsWater(0.01, tryAt)
                    && mask.IsWater(-0.01, tryAt))
                {
                    longitude = tryAt;
                    break;
                }
            }

            double time = universe.Time;
            var where = new GeodeticCoordinate(0.0, MathD.WrapPi(longitude), altitude);
            Vector3d position = frames.SurfacePosition(EarthBody, where, time);
            ParkingOrbitStart.SetState(c.Container, vehicle, EarthBody, position, frames.RotationVelocityAt(EarthBody, position));
            QuaternionD local = frames.LocalFrameToInertial(EarthBody, where, time);
            // Apex up (+Z along the local vertical).
            vehicle.Attitude = local;
            vehicle.PreviousAttitude = local;
            if (c.Container.Resolve<ISimulationClockControl>().RequestedWarpRate > 0)
            {
                c.Warp.TogglePause();
            }

            Debug.Log($"PlayCapture: held {altitude:F0} m over the sea at longitude {where.Longitude * MathD.RadiansToDegrees:F1}° ({hourAngle:F0}° from noon).");
        }

        static void HoverPaused(Context c, double lat, double lon, double radarAltitude)
        {
            if (c.Container.Resolve<ISimulationClockControl>().RequestedWarpRate > 0)
            {
                c.Warp.TogglePause();
            }

            MoonStart.Hover(c.Container, lat, lon, radarAltitude);
        }

        static void ResumeClock(Context c)
        {
            if (c.Container.Resolve<ISimulationClockControl>().RequestedWarpRate <= 0)
            {
                c.Warp.TogglePause();
            }
        }

        /// <summary>Dev diagnosis only: the ocean surface drawn or not.</summary>
        static void OceanRendering(bool on)
        {
            foreach (OceanSurfaceView ocean in UnityEngine.Object.FindObjectsByType<OceanSurfaceView>(FindObjectsSortMode.None))
            {
                ocean.GetComponent<MeshRenderer>().forceRenderingOff = !on;
            }

            Debug.Log($"PlayCapture: ocean rendering {(on ? "on" : "off")}; exposure EV " +
                      $"{UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<UnityEngine.Rendering.HighDefinition.Exposure>().fixedExposure.value:F2}");
        }

        /// <summary>Dev diagnosis only: switches one part of every entry plasma off (and the shield glow), logging the exposure.</summary>
        static void DiagOff(Context c, string what)
        {
            foreach (Spatium.Gameplay.Entry.EntryEffectsView view in UnityEngine.Object.FindObjectsByType<Spatium.Gameplay.Entry.EntryEffectsView>(FindObjectsSortMode.None))
            {
                foreach (Transform child in view.transform)
                {
                    if (child.name == what)
                    {
                        child.gameObject.SetActive(false);
                    }
                }
            }

            if (what == "vis0")
            {
                ContentUtil.Write(c.Container.Resolve<Spatium.Gameplay.Entry.EntryEffectsSettings>(), ("_shieldVisibility", 0f));
            }

            if (what == "capsule")
            {
                foreach (PartView part in UnityEngine.Object.FindObjectsByType<PartView>(FindObjectsSortMode.None))
                {
                    foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(true))
                    {
                        renderer.forceRenderingOff = true;
                    }
                }
            }

            var glow = c.Container.Resolve<Spatium.Gameplay.Entry.IEntryGlow>();
            string ev = "?";
            foreach (UnityEngine.Rendering.Volume volume in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
            {
                if (volume.HasInstantiatedProfile() && volume.profile.TryGet(out UnityEngine.Rendering.HighDefinition.Exposure exposure))
                {
                    ev = exposure.fixedExposure.value.ToString("F2");
                }
            }

            Debug.Log($"PlayCapture: diag off '{what}': brightest {glow.BrightestShock:E2} nits, exposure EV {ev}");
        }

        /// <summary>Dev diagnosis only: every terrain patch's shadow casting on or off (is the ground's seam a shadow-cascade artefact?).</summary>
        static void TerrainShadows(bool on)
        {
            foreach (Spatium.Gameplay.Terrain.TerrainPatchView patch in UnityEngine.Object.FindObjectsByType<Spatium.Gameplay.Terrain.TerrainPatchView>(FindObjectsSortMode.None))
            {
                foreach (Renderer renderer in patch.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            Debug.Log($"PlayCapture: terrain shadow casting {(on ? "on" : "off")}.");
        }

        static double SubsolarLongitude(Context c)
        {
            var catalog = c.Container.Resolve<IBodyCatalog>();
            var ephemeris = c.Container.Resolve<IEphemeris>();
            var frames = c.Container.Resolve<IBodyFrames>();
            double time = c.Container.Resolve<UniverseState>().Time;
            Vector3d toSun = ephemeris.StateRelativeTo(catalog.Root, EarthBody, time).Position.Normalized;
            return frames.ToGeodetic(EarthBody, toSun * catalog.Get(EarthBody).Radius, time).Longitude;
        }

        // ---- flying it ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Flies the simulation on at full physics inside this frame (the coordinator's own fixed steps, 1× warp) until
        /// <paramref name="until"/> holds or <paramref name="maxSeconds"/> of simulation time have passed.
        /// </summary>
        static void FastForward(Context c, Func<Context, bool> until, double maxSeconds, string what)
        {
            var coordinator = c.Container.Resolve<ISimulationCoordinator>();
            var universe = c.Container.Resolve<UniverseState>();
            ResumeClock(c);
            double start = universe.Time;
            double wall = Time.realtimeSinceStartupAsDouble;
            while (!until(c) && universe.Time - start < maxSeconds)
            {
                coordinator.Advance(0.1);
            }

            Debug.Log($"PlayCapture: flew {universe.Time - start:F1} s to '{what}' in {Time.realtimeSinceStartupAsDouble - wall:F1} s wall: {Telemetry(c)}");
        }

        /// <summary>To the peak of the stagnation flux (flown on until it has fallen 2 % from its highest).</summary>
        static void FastForwardToPeak(Context c)
        {
            double peak = 0;
            FastForward(c, x =>
            {
                double flux = Flux(x);
                peak = System.Math.Max(peak, flux);
                return peak > 2e5 && flux < 0.98 * peak;
            }, 900, "peak heating");
        }

        static bool TryActive(Context c, out IVehicleReader vehicle) => c.Container.Resolve<IUniverseReader>().TryGetActiveVehicle(out vehicle);

        static double Flux(Context c) =>
            TryActive(c, out IVehicleReader v) && c.Container.Resolve<IEntryReadouts>().TryGet(v.Id, out EntryReadout r) ? r.StagnationFlux : 0.0;

        static double HottestRatio(Context c) =>
            TryActive(c, out IVehicleReader v) && c.Container.Resolve<IEntryReadouts>().TryGet(v.Id, out EntryReadout r) && r.HottestLimit > 0
                ? r.HottestTemperature / r.HottestLimit
                : 0.0;

        static int PartCount(Context c) => TryActive(c, out IVehicleReader v) ? v.Parts.Count : 0;

        static double Altitude(Context c)
        {
            if (!TryActive(c, out IVehicleReader v))
            {
                return double.NaN;
            }

            return v.Situation != Situation.Flying ? 0.0 : Conditions(c, v).Altitude;
        }

        static FlightConditions Conditions(Context c, IVehicleReader v) =>
            c.Container.Resolve<IFlightConditions>().For(v.ReferenceBody, v.Position, v.Velocity, v.Attitude);

        static readonly ParachuteSetReadout[] s_chutes = new ParachuteSetReadout[4];

        static bool ChuteOut(Context c, int set)
        {
            if (!TryActive(c, out IVehicleReader v))
            {
                return true;
            }

            int count = c.Container.Resolve<IParachuteReadouts>().Read(v.Id, s_chutes, out _);
            return v.Situation != Situation.Flying || (set < count && s_chutes[set].State != ParachuteCanopyState.Packed);
        }

        /// <summary>The bearing of the vehicle's air-relative motion, degrees from north (the camera is placed relative to it).</summary>
        static float Heading(Context c)
        {
            if (!TryActive(c, out IVehicleReader v))
            {
                return 0f;
            }

            var frames = c.Container.Resolve<IBodyFrames>();
            double time = c.Container.Resolve<UniverseState>().Time;
            GeodeticCoordinate here = frames.ToGeodetic(v.ReferenceBody, v.Position, time);
            QuaternionD local = frames.LocalFrameToInertial(v.ReferenceBody, here, time);
            Vector3d air = local.Inverse.Rotate(v.Velocity - frames.RotationVelocityAt(v.ReferenceBody, v.Position));
            if (air.X * air.X + air.Y * air.Y < 1.0)
            {
                return 0f;
            }

            return (float)(System.Math.Atan2(air.X, air.Y) * MathD.RadiansToDegrees);
        }

        /// <summary>The Sun's compass bearing from the focus, degrees (works on any body).</summary>
        static float SunBearing(Context c)
        {
            var origin = c.Container.Resolve<Spatium.Gameplay.Space.IFloatingOrigin>();
            var catalog = c.Container.Resolve<IBodyCatalog>();
            var frames = c.Container.Resolve<IBodyFrames>();
            GeodeticCoordinate here = frames.ToGeodetic(origin.Body, origin.Position, origin.Time);
            QuaternionD local = frames.LocalFrameToInertial(origin.Body, here, origin.Time);
            Vector3d sun = local.Inverse.Rotate(origin.OffsetTo(catalog.Root, Vector3d.Zero));
            return (float)(System.Math.Atan2(sun.X, sun.Y) * MathD.RadiansToDegrees);
        }

        static string Telemetry(Context c)
        {
            if (!TryActive(c, out IVehicleReader v))
            {
                return "no vehicle";
            }

            FlightConditions flight = Conditions(c, v);
            c.Container.Resolve<IEntryReadouts>().TryGet(v.Id, out EntryReadout r);
            return $"{v.Situation} alt {flight.Altitude / 1000:F1} km, air {flight.AirSpeed:F0} m/s, rho {flight.Air.Density:E2}, flux {r.StagnationFlux / 1e6:F2} MW/m2, " +
                   $"shield {r.ShieldSurfaceTemperature:F0} K, hottest {r.HottestTemperature:F0}/{r.HottestLimit:F0} K, g {r.SensedAcceleration / 9.80665:F1}, parts {v.Parts.Count}";
        }

        static void LogSplash(Context c)
        {
            if (TryActive(c, out IVehicleReader v) && c.Container.Resolve<Spatium.Core.Contact.ITouchdownReader>().TryGetLastTouchdown(v.Id, out TouchdownReport report))
            {
                Debug.Log($"PlayCapture: touchdown on {report.Surface} at {report.SinkRate:F1} m/s, ({report.Location.Latitude * MathD.RadiansToDegrees:F2}, " +
                          $"{report.Location.Longitude * MathD.RadiansToDegrees:F2}), outcome {report.Outcome}; {Telemetry(c)}");
            }
            else
            {
                Debug.Log($"PlayCapture: no touchdown yet; {Telemetry(c)}");
            }
        }

        /// <summary>
        /// Capture-only parachute drawing until T5's functional parachute view lands (its presenter will own this): for every set out of
        /// its pack, its canopies (the look prefabs) at the capsule's apex, trailing downstream, clustered a few degrees apart, opened by
        /// the set's state (reefed, full, torn), lit by the sea's sunlight; cut away on the water. Not shipped (EditorTools).
        /// </summary>
        static class CanopyStandIn
        {
            static readonly List<ParachuteCanopyView> s_drogues = new List<ParachuteCanopyView>();
            static readonly List<ParachuteCanopyView> s_mains = new List<ParachuteCanopyView>();

            public static void Update(Context c)
            {
                if (c.Container == null || !TryActive(c, out IVehicleReader v))
                {
                    Show(s_drogues, 0);
                    Show(s_mains, 0);
                    return;
                }

                int count = c.Container.Resolve<IParachuteReadouts>().Read(v.Id, s_chutes, out _);
                var views = c.Container.Resolve<IVehicleViewLookup>();
                if (v.Situation != Situation.Flying || !views.TryGetVehicle(v.Id.Value, out VehicleView view))
                {
                    Show(s_drogues, 0);
                    Show(s_mains, 0);
                    return;
                }

                Vector3 downstream = -Spatium.Gameplay.Space.SceneSpace.ToScene(Conditions(c, v).AirVelocity).normalized;
                Vector3 apex = view.transform.TransformPoint(new Vector3(0f, 1.25f, 0f));
                float sunlight = c.Container.Resolve<IOceanFrame>().Sunlight;
                if (count < 2)
                {
                    Show(s_mains, 0);
                }

                for (int k = 0; k < count && k < 2; k++)
                {
                    ParachuteSetReadout set = s_chutes[k];
                    List<ParachuteCanopyView> list = k == 0 ? s_drogues : s_mains;
                    bool main = set.Name == "Main" || k == 1;
                    // The drogues are released when the mains come out.
                    bool active = set.State != ParachuteCanopyState.Packed && !(k == 0 && count > 1 && s_chutes[1].State != ParachuteCanopyState.Packed);
                    Show(list, active ? set.Canopies : 0, main ? EntryLookAddress.Main : EntryLookAddress.Drogue);
                    for (int i = 0; active && i < list.Count; i++)
                    {
                        float spread = set.Canopies > 1 ? (main ? 14f : 9f) : 0f;
                        Vector3 side = Vector3.Cross(downstream, Mathf.Abs(downstream.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                        Quaternion around = Quaternion.AngleAxis(360f * i / Mathf.Max(1, set.Canopies), downstream);
                        Vector3 axis = Quaternion.AngleAxis(spread, around * side) * downstream;
                        ParachuteCanopyView canopy = list[i];
                        canopy.SetPose(apex, axis);
                        canopy.SetInflation(set.State == ParachuteCanopyState.Reefed ? 0.55f : 1f);
                        canopy.SetReef(set.State == ParachuteCanopyState.Reefed ? 0.35f : 1f);
                        canopy.SetTorn(set.State == ParachuteCanopyState.Torn);
                        canopy.SetPhase(0.31f * i);
                        canopy.SetSunlight(new Color(sunlight, sunlight * 0.98f, sunlight * 0.95f, 0f));
                    }
                }
            }

            static void Show(List<ParachuteCanopyView> list, int count, string path = null)
            {
                // A new session's scene took the old instances with it.
                list.RemoveAll(view => view == null);
                while (path != null && list.Count < count)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    list.Add(UnityEngine.Object.Instantiate(prefab).GetComponent<ParachuteCanopyView>());
                }

                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null)
                    {
                        list[i].gameObject.SetActive(i < count);
                    }
                }
            }
        }

        static class EntryLookAddress
        {
            public const string Drogue = "Assets/_Project/Prefabs/FX/CanopyDrogue.prefab";
            public const string Main = "Assets/_Project/Prefabs/FX/CanopyMain.prefab";
        }
    }
}

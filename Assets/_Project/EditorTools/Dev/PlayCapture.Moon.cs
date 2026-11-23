using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The Moon's look captures (Sprint 4 T7): <c>moon_orbit</c>, <c>moon_descent</c>, <c>moon_surface</c>, <c>moon_dust</c>,
    /// <c>moon_from_earth_orbit</c>. The lander stack is put in place by <see cref="MoonStart"/>; close-ups the orbit camera
    /// cannot frame (a footpad, the Moon through a long lens) use a dev camera rendering into the capture target.
    /// </summary>
    static partial class PlayCapture
    {
        static Camera s_devCamera;

        /// <summary>While set and true, the scenario's time stands still (checked by Drive); <see cref="s_holdAt"/> is when it began.</summary>
        static Func<Context, bool> s_hold;
        static double s_holdAt;
        static double s_frameLast;
        static readonly List<double> s_frameTimes = new List<double>();

        /// <summary>Renders the capture target from a dev camera at <paramref name="position"/> looking at <paramref name="target"/> (scene space).</summary>
        static void DevView(Context context, Vector3 position, Vector3 target, float fieldOfView)
        {
            if (s_devCamera == null)
            {
                Camera main = Camera.main;
                var go = new GameObject("PlayCapture Dev Camera");
                s_devCamera = go.AddComponent<Camera>();
                HDAdditionalCameraData data = go.AddComponent<HDAdditionalCameraData>();
                data.volumeLayerMask = main.GetComponent<HDAdditionalCameraData>().volumeLayerMask;
                data.antialiasing = main.GetComponent<HDAdditionalCameraData>().antialiasing;
                data.SMAAQuality = main.GetComponent<HDAdditionalCameraData>().SMAAQuality;
                s_devCamera.cullingMask = main.cullingMask;
                s_devCamera.nearClipPlane = 0.05f;
                s_devCamera.farClipPlane = main.farClipPlane;
            }

            Vector3 up = context.Container.Resolve<Spatium.Gameplay.Cameras.ICameraFocus>().LocalUp;
            s_devCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, up));
            s_devCamera.fieldOfView = fieldOfView;
            s_devCamera.targetTexture = context.Target;
            s_devCamera.enabled = true;
            Camera.main.targetTexture = null;
        }

        /// <summary>The flight camera's own vertical field of view (the scene's).</summary>
        const float NormalLens = 60f;

        /// <summary>Narrows (or restores) the flight camera's field of view, degrees — far shots keep the flight camera's own sky.</summary>
        static void LongLens(Context context, float degrees)
        {
            Get<Spatium.Gameplay.Cameras.CameraView>(context).SetFieldOfView(degrees);
        }

        /// <summary>
        /// The flight camera looking down <paramref name="elevation"/>° past the vehicle, 60° off the line away from the Sun: the
        /// light rakes across the view, and the view stays near the orbit's ground track (the ±6° band of 474 m height data).
        /// </summary>
        static void AcrossTheSun(Context context, float elevation, float distance)
        {
            (double az, double _) = MoonStart.BearingOf(context.Container, new BodyId("sun"));
            context.Camera.SetOrbit((float)(az + 60.0), elevation, distance);
        }

        static void EndDevView(Context context)
        {
            if (s_devCamera != null)
            {
                s_devCamera.enabled = false;
                s_devCamera.targetTexture = null;
            }

            Camera.main.targetTexture = context.Target;
        }

        static T Get<T>(Context context) => (T)context.Container.Resolve(typeof(T));

        /// <summary>Starts sampling the frame time (wall clock per rendered frame).</summary>
        static readonly double[] s_lookAltitudes = { 10000, 2000, 500, 100, 20 };
        static int s_lookNext;
        static double s_lookLandedAt = -1;
        static bool s_lookDone;
        static bool s_lookSampling;
        static double s_lookLast;
        static int s_lookGc;
        static readonly List<double> s_lookFrames = new List<double>();
        static Context s_lookContext;

        /// <summary>The frame a capture was last read back on (its GPU readback and PNG write make that frame and the next long).</summary>
        static int s_lastCaptureFrame = -100;
        static int s_lookCaptureFrames;

        static void DescentLookReset()
        {
            s_lookNext = 0;
            s_lookLandedAt = -1;
            s_lookDone = false;
            s_lookFrames.Clear();
        }

        /// <summary>Every 0.1 s of the real descent: shots by radar altitude, touchdown and after cut-off; frame costs from 15 km.</summary>
        static void WatchDescentLook(Context c)
        {
            if (s_lookDone || !c.Universe.TryGetActiveVehicle(out IVehicleReader vehicle) || vehicle.ReferenceBody != new BodyId("moon"))
            {
                return;
            }

            c.Container.Resolve<Spatium.Core.Contact.ISurfaceReadouts>().TryGet(vehicle.Id, 0.0, out Spatium.Core.Contact.SurfaceReadout surface);
            double altitude = surface.RadarAltitude;
            bool landed = vehicle.Situation == Situation.Landed;
            if (!s_lookSampling && altitude < 15000 && !landed && vehicle.Situation == Situation.Flying)
            {
                s_lookContext = c;
                s_lookSampling = true;
                s_lookLast = Time.realtimeSinceStartupAsDouble;
                s_lookGc = GC.CollectionCount(0);
                UnityEngine.Rendering.RenderPipelineManager.endContextRendering += SampleLookFrame;
                (double az, double _) = MoonStart.BearingOf(c.Container, new BodyId("sun"));
                c.Camera.SetOrbit((float)(az + 130.0), 16f, 45f);
                Debug.Log($"PlayCapture: descent look sampling from radar {altitude:F0} m");
            }

            while (s_lookNext < s_lookAltitudes.Length && altitude <= s_lookAltitudes[s_lookNext] && !landed)
            {
                Capture(c, $"d{s_lookNext + 1}_{s_lookAltitudes[s_lookNext]:F0}m");
                Debug.Log($"PlayCapture: descent look at radar {altitude:F0} m: terrain {TerrainDiagnostics.Describe(Get<Spatium.Gameplay.Terrain.TerrainPresenter>(c))}");
                s_lookNext++;
            }

            if (landed && s_lookLandedAt < 0)
            {
                s_lookLandedAt = c.Universe.Time;
                if (s_lookSampling)
                {
                    UnityEngine.Rendering.RenderPipelineManager.endContextRendering -= SampleLookFrame;
                    s_lookSampling = false;
                    s_frameTimes.Clear();
                    s_frameTimes.AddRange(s_lookFrames);
                    FramesReport(c, $"real descent 15 km to touchdown, {s_lookCaptureFrames} capture frames left out, " +
                                    $"{GC.CollectionCount(0) - s_lookGc} gen-0 collections");
                }

                Capture(c, "d6_touchdown");
            }
            else if (landed && c.Universe.Time > s_lookLandedAt + 4.0)
            {
                Capture(c, "d7_after_cutoff");
                s_lookDone = true;
            }
        }

        /// <summary>One rendered frame of the real descent: its wall-clock cost; a long one is logged with what the terrain was doing.</summary>
        static void SampleLookFrame(UnityEngine.Rendering.ScriptableRenderContext context, List<Camera> cameras)
        {
            if (cameras.Count == 0 || cameras[0] != Camera.main)
            {
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            double ms = (now - s_lookLast) * 1000.0;
            s_lookLast = now;
            // A capture's readback and PNG write are the harness's cost, not the game's: those frames are left out.
            if (Time.frameCount - s_lastCaptureFrame <= 2)
            {
                s_lookCaptureFrames++;
                return;
            }

            s_lookFrames.Add(ms);
            if (ms > 40.0 && s_lookContext != null)
            {
                Debug.Log($"PlayCapture: long frame {ms:F0} ms (frame {Time.frameCount}, gen-0 GCs {GC.CollectionCount(0) - s_lookGc}): " +
                          TerrainDiagnostics.Describe(Get<Spatium.Gameplay.Terrain.TerrainPresenter>(s_lookContext)));
            }
        }

        static void FramesStart(Context context)
        {
            s_frameTimes.Clear();
            s_frameLast = Time.realtimeSinceStartupAsDouble;
        }

        static void FrameSample(Context context)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            s_frameTimes.Add((now - s_frameLast) * 1000.0);
            s_frameLast = now;
        }

        static void FramesReport(Context context, string what)
        {
            if (s_frameTimes.Count == 0)
            {
                return;
            }

            var sorted = new List<double>(s_frameTimes);
            sorted.Sort();
            double sum = 0;
            foreach (double t in sorted)
            {
                sum += t;
            }

            Debug.Log($"PlayCapture: frame times ({what}, {sorted.Count} frames, batch-mode editor at the capture size): mean {sum / sorted.Count:F1} ms, " +
                      $"median {sorted[sorted.Count / 2]:F1} ms, p95 {sorted[(int)(sorted.Count * 0.95)]:F1} ms, max {sorted[sorted.Count - 1]:F1} ms");
        }

        /// <summary>The middle of the lander's pads, scene space (the ground under it).</summary>
        static Vector3 PadCentre(Context context)
        {
            Vector3 sum = Vector3.zero;
            List<(Vector3 scene, double clearance)> pads = MoonStart.Pads(context.Container);
            foreach ((Vector3 scene, double _) in pads)
            {
                sum += scene;
            }

            return sum / Mathf.Max(1, pads.Count);
        }

        /// <summary>The Moon's look captures show the image without the HUD (the mood board's comparison).</summary>
        static void HideHud(Context context)
        {
            context.UiTarget = null;
            ApplyMaterialOverrides();
        }

        /// <summary>
        /// Dev tuning: <c>SPATIUM_LOOK="Regolith._GrainSlope=0;MoonSky._LunarPhotometry=0"</c> sets material floats for this run on
        /// runtime copies (the assets are untouched): the terrain's material is swapped on the body profile for the session.
        /// </summary>
        static void ApplyMaterialOverrides()
        {
            string spec = Environment.GetEnvironmentVariable("SPATIUM_LOOK");
            if (string.IsNullOrEmpty(spec))
            {
                return;
            }

            foreach (string item in spec.Split(';'))
            {
                string[] parts = item.Split('=');
                string[] target = parts[0].Split('.');
                if (parts.Length != 2 || target.Length != 2)
                {
                    continue;
                }

                string path = target[0] == "Regolith" ? "Assets/_Project/Art/Planets/Moon/Regolith.mat" : "Assets/_Project/Art/Planets/Moon/MoonSky.mat";
                var material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
                material.SetFloat(target[1], float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
                Debug.Log($"PlayCapture: look override {target[0]}.{target[1]} = {parts[1]} (not saved)");
            }
        }

        static void LogPads(Context context, string when)
        {
            var text = new System.Text.StringBuilder($"PlayCapture: pads ({when}) clearance over the Core ground, m:");
            foreach ((Vector3 _, double clearance) in MoonStart.Pads(context.Container))
            {
                text.Append(' ').Append(clearance.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }

            Debug.Log("PlayCapture: terrain " + TerrainDiagnostics.Describe(Get<Spatium.Gameplay.Terrain.TerrainPresenter>(context))
                      + $" rocks={Get<Spatium.Gameplay.Terrain.RockPresenter>(context).DrawnCount}");
            var universe = Get<IUniverseReader>(context);
            universe.TryGetActiveVehicle(out IVehicleReader vehicle);
            Debug.Log(text.Append(" situation=").Append(vehicle.Situation).ToString());
        }

        static partial class Scenarios
        {
            const double Lat = MoonStart.SiteLatitudeDegrees, Lon = MoonStart.SiteLongitudeDegrees;

            /// <summary>
            /// The Moon's terrain loads when a session first reaches it (ITerrainLoader): every Moon scenario asks for it at once and
            /// holds its time until it is registered (a few seconds of loading and decoding), so the lander is placed on the real ground.
            /// </summary>
            const double TerrainWait = 0.2;

            static bool BuildMoon(string name, List<Step> steps)
            {
                if (name == "descent_look")
                {
                    // The real descent (T4's `descent`: deorbit, DESCENT, touchdown by the flight computer) watched for the look:
                    // shots at set radar altitudes, at touchdown and after cut-off, and every frame's cost from 15 km down.
                    Descent(steps);
                    steps.Add(new Step { At = 0.05, Do = c => DescentLookReset() });
                    for (int i = 0; i < 24000; i++)
                    {
                        steps.Add(new Step { At = 1.25 + i * 0.1, Do = WatchDescentLook });
                    }

                    return true;
                }

                int first = steps.Count;
                if (!BuildMoonSteps(name, steps))
                {
                    // Not a Moon scenario: drop what BuildMoonSteps added before matching the name (its HideHud hid later builders' HUD).
                    steps.RemoveRange(first, steps.Count - first);
                    return false;
                }

                for (int i = first; i < steps.Count; i++)
                {
                    steps[i].At += TerrainWait;
                }

                steps.Add(new Step { At = 0.02, Do = c => Get<Spatium.Gameplay.Bodies.ITerrainLoader>(c).Request(new BodyId("moon")) });
                steps.Add(new Step
                {
                    At = 0.05,
                    Do = c =>
                    {
                        double started = Time.realtimeSinceStartupAsDouble;
                        s_holdAt = 0.05;
                        s_hold = ctx =>
                        {
                            bool waiting = !Get<Spatium.Core.Terrain.IHeightFieldSource>(ctx).TryGet(new BodyId("moon"), out _)
                                           && Time.realtimeSinceStartupAsDouble - started < 60.0;
                            if (!waiting)
                            {
                                Debug.Log($"PlayCapture: Moon terrain registered after {Time.realtimeSinceStartupAsDouble - started:F1} s (wall clock).");
                            }

                            return waiting;
                        };
                    },
                });
                return true;
            }

            static bool BuildMoonSteps(string name, List<Step> steps)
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

                At(0.05, HideHud);

                switch (name)
                {
                    case "moon_orbit":
                        // 100 km circular: near the morning terminator (Sun 6° up under the vehicle), looking down 35° across the Sun's
                        // rays (they rake the terrain from the side), then straight down; near local noon; the approach from 40,000 km
                        // (the Moon as the sky's planet, whole); the night side looking away from the Sun (stars at the shadow exposure).
                        At(0.1, c => MoonStart.Orbit(c.Container, Lat, MoonStart.MorningLongitude(c.Container, 6.0), 100000));
                        At(0.2, c => AcrossTheSun(c, 35f, 45f));
                        Frames(1.0, 4.0, "100 km orbit, terminator");
                        Shot(4.0, "01_terminator_horizon");
                        At(4.05, c => c.Camera.SetOrbit(100f, 89f, 60f));
                        Shot(5.0, "02_terminator_down");
                        At(5.05, c => MoonStart.Orbit(c.Container, Lat, MoonStart.MorningLongitude(c.Container, 75.0), 100000));
                        At(5.1, c => AcrossTheSun(c, 25f, 45f));
                        Shot(8.0, "03_noon_horizon");
                        At(8.05, c => c.Camera.SetOrbit(100f, 89f, 60f));
                        Shot(9.0, "04_noon_down");
                        At(9.05, c => MoonStart.Orbit(c.Container, Lat, MoonStart.MorningLongitude(c.Container, 30.0), 40000000));
                        At(9.1, c =>
                        {
                            LongLens(c, 7.5f);
                            c.Camera.SetOrbit(0f, 89f, 20000f);
                        });
                        Shot(11.0, "05_approach_40000km");
                        At(11.05, c => LongLens(c, NormalLens));
                        At(11.1, c => MoonStart.Orbit(c.Container, Lat, MoonStart.MorningLongitude(c.Container, 6.0) - 70.0, 100000));
                        At(11.2, c =>
                        {
                            // Up into the sky away from the Earth: the camera on the Earth's side of the vehicle, below it, looking
                            // up past it (the Earth behind the camera; its overexposed disc and the lens's bloom out of frame).
                            (double az, double _) = MoonStart.BearingOf(c.Container, new BodyId("earth"));
                            c.Camera.SetOrbit((float)az, -30f, 40f);
                        });
                        Shot(15.0, "06_night_side_stars");
                        return true;

                    case "moon_far":
                        // The Moon as the sky's planet from the coast inward (above the terrain's hand-over): the whole disc each time.
                        double[] altitudes = { 1.0e6, 5.0e6, 2.0e7, 4.0e7 };
                        for (int i = 0; i < altitudes.Length; i++)
                        {
                            double altitude = altitudes[i];
                            double at = 0.1 + 2.0 * i;
                            At(at, c => MoonStart.Orbit(c.Container, Lat, MoonStart.MorningLongitude(c.Container, 50.0), altitude));
                            At(at + 0.2, c =>
                            {
                                // The flight camera 20 km above the vehicle looking down past it (a speck) at the whole disc.
                                double diameter = 2.0 * System.Math.Asin(1.7374e6 / (1.7374e6 + altitude)) * 180.0 / System.Math.PI;
                                LongLens(c, (float)(diameter * 1.5));
                                c.Camera.SetOrbit(0f, 89f, 20000f);
                            });
                            Shot(at + 1.6, $"0{i + 1}_from_{altitude / 1000:F0}km");
                            At(at + 1.7, c => LongLens(c, NormalLens));
                        }

                        // Either side of the terrain's hand-over (400 km), the same ground straight down: the two must match.
                        At(8.05, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, 40.0));
                        At(8.1, c => MoonStart.Orbit(c.Container, Lat, Lon, 450000));
                        At(8.2, c => { LongLens(c, 40f); c.Camera.SetOrbit(0f, 89f, 20000f); });
                        Shot(9.6, "05_handover_450km_sky");
                        At(9.7, c => MoonStart.Orbit(c.Container, Lat, Lon, 350000));
                        Shot(11.6, "06_handover_350km_terrain");
                        At(11.7, c => LongLens(c, NormalLens));
                        return true;

                    case "moon_descent":
                        // Held (clock paused) over the landing region with the Sun 12° up: 30 km, 5 km, 500 m, 50 m; then a
                        // continuous descent from 30 km to 20 m in 40 s (the vehicle moved each frame, paused) for frame times.
                        At(0.1, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, 12.0));
                        Hold(steps, 0.2, 30000, 135f, 20f, 70f);
                        Shot(3.0, "01_30km");
                        Hold(steps, 3.1, 5000, 135f, 25f, 70f);
                        Shot(6.0, "02_5km");
                        Hold(steps, 6.1, 500, 135f, 25f, 60f);
                        Shot(9.0, "03_500m");
                        Hold(steps, 9.1, 50, 135f, 15f, 55f);
                        Shot(12.0, "04_50m");
                        Hold(steps, 12.1, 30000, 135f, 25f, 70f);
                        At(12.5, FramesStart);
                        for (int i = 1; i <= 2400; i++)
                        {
                            double t = 12.5 + i / 60.0;
                            double altitude = 30000.0 * System.Math.Pow(20.0 / 30000.0, i / 2400.0);
                            At(t, c => { MoonStart.MoveTo(c.Container, Lat, Lon, altitude); FrameSample(c); });
                            // A burst between 5 km and 500 m, two frames apart each time: patches that pop between them show.
                            if (i >= 588 && i <= 1342 && (i - 588) % 84 < 2)
                            {
                                int frame = i;
                                Shot(t + 0.001, $"burst_{frame:D4}_{altitude:F0}m");
                            }
                        }

                        At(52.6, c => FramesReport(c, "continuous descent 30 km to 20 m in 40 s"));
                        Shot(53.0, "05_after_descent_20m");
                        return true;

                    case "moon_surface":
                        // Standing at the site. Low Sun (10°): wide, the Earth in the sky, a footpad, the shadow; then a high Sun.
                        At(0.1, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, 10.0));
                        At(0.2, c => MoonStart.Landed(c.Container, Lat, Lon));
                        At(0.3, c => c.Camera.SetOrbit(140f, 4f, 48f));
                        At(5.0, c => LogPads(c, "settled"));
                        Frames(2.0, 5.0, "on the surface, wide");
                        Shot(5.5, "01_wide_low_sun");
                        At(5.6, c =>
                        {
                            (double az, double el) = MoonStart.BearingOf(c.Container, new BodyId("earth"));
                            Debug.Log($"PlayCapture: Earth at azimuth {az:F1}°, elevation {el:F1}°");
                            // The flight camera low on the side away from the Earth, wide, looking up at the lander with the Earth
                            // over it (it stands ~66° up here).
                            LongLens(c, 96f);
                            c.Camera.SetOrbit((float)(az + 180.0), -21f, 13f);
                        });
                        Shot(6.5, "02_earth_in_sky");
                        At(6.55, c =>
                        {
                            LongLens(c, NormalLens);
                            // Looking up from beside the lander with a long lens, the Earth on the axis (the capture camera's
                            // sky is true there): the disc large enough to read.
                            // Standing 12 m from the lander on the Earth's side, clear of it.
                            Vector3 up = Get<Spatium.Gameplay.Cameras.ICameraFocus>(c).LocalUp;
                            Vector3 toEarth = MoonStart.SceneDirectionTo(c.Container, new BodyId("earth"));
                            Vector3 eye = PadCentre(c) + Vector3.ProjectOnPlane(toEarth, up).normalized * 12f + up * 1.7f;
                            DevView(c, eye, eye + toEarth, 8f);
                        });
                        Shot(7.0, "02b_earth_look_up");
                        At(7.05, EndDevView);
                        At(7.1, c =>
                        {
                            (Vector3 pad, double _) = MoonStart.Pads(c.Container)[0];
                            Vector3 up = Get<Spatium.Gameplay.Cameras.ICameraFocus>(c).LocalUp;
                            Vector3 side = Vector3.Cross(up, Vector3.right).normalized;
                            DevView(c, pad + up * 0.9f + side * 2.6f, pad + up * 0.15f, 40f);
                        });
                        Shot(7.5, "03_footpad");
                        At(7.55, EndDevView);
                        At(7.6, c =>
                        {
                            (double az, double _) = MoonStart.BearingOf(c.Container, new BodyId("sun"));
                            c.Camera.SetOrbit((float)az, 32f, 55f);
                        });
                        Shot(8.5, "04_shadow");
                        At(8.6, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, 55.0));
                        At(8.7, c => MoonStart.Landed(c.Container, Lat, Lon));
                        At(8.8, c => c.Camera.SetOrbit(140f, 4f, 48f));
                        Shot(13.0, "05_wide_high_sun");
                        return true;

                    case "moon_dust":
                        // The descent engine firing near the ground: 25 m, 8 m, 2 m above it, then cut-off.
                        At(0.1, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, 12.0));
                        Hold(steps, 0.2, 25, 150f, 6f, 60f);
                        At(0.4, c =>
                        {
                            c.Warp.TogglePause();
                            c.Flight.RequestStage();
                            c.Flight.SetThrottle(0.6);
                        });
                        At(2.4, c => c.Warp.TogglePause());
                        Shot(3.0, "01_25m_firing");
                        At(3.1, c => { c.Warp.TogglePause(); MoonStart.MoveTo(c.Container, Lat, Lon, 8); });
                        At(3.6, c => c.Warp.TogglePause());
                        Shot(4.5, "02_8m_firing");
                        At(4.6, c => { c.Warp.TogglePause(); MoonStart.MoveTo(c.Container, Lat, Lon, 2); });
                        At(5.1, c => c.Warp.TogglePause());
                        Shot(6.0, "03_2m_firing");
                        At(6.1, c => { c.Warp.TogglePause(); c.Flight.SetThrottle(0); });
                        At(6.4, c => c.Warp.TogglePause());
                        Shot(6.9, "04_cutoff");
                        return true;

                    case "moon_from_earth_orbit":
                        // The lander stack in a 200 km Earth orbit: the Moon past the vehicle, then through a long lens.
                        At(0.1, c => MoonStart.EarthOrbit(c.Container, 200000));
                        At(0.2, c =>
                        {
                            (double az, double el) = MoonStart.BearingOf(c.Container, new BodyId("moon"));
                            Debug.Log($"PlayCapture: Moon at azimuth {az:F1}°, elevation {el:F1}°");
                            c.Camera.SetOrbit((float)(az + 180.0), (float)(-el + 4.0), 40f);
                        });
                        Shot(3.0, "01_moon_past_vehicle");
                        At(3.1, c =>
                        {
                            // From 20 km behind the vehicle, through it, at the Moon.
                            (double az, double el) = MoonStart.BearingOf(c.Container, new BodyId("moon"));
                            LongLens(c, 1.2f);
                            c.Camera.SetOrbit((float)(az + 180.0), (float)(-el), 20000f);
                        });
                        Shot(4.0, "02_moon_long_lens");
                        At(4.05, c => LongLens(c, NormalLens));
                        return true;

                    default:
                        return false;
                }
            }

            /// <summary>Holds the lander <paramref name="radarAltitude"/> m above the site (clock paused) and frames it.</summary>
            static void Hold(List<Step> steps, double at, double radarAltitude, float azimuth, float elevation, float distance)
            {
                steps.Add(new Step
                {
                    At = at,
                    Do = c =>
                    {
                        if (Get<ISimulationClockControl>(c).RequestedWarpRate > 0)
                        {
                            c.Warp.TogglePause();
                        }

                        MoonStart.Hover(c.Container, Lat, Lon, radarAltitude);
                        c.Camera.SetOrbit(azimuth, elevation, distance);
                    },
                });
            }
        }
    }
}

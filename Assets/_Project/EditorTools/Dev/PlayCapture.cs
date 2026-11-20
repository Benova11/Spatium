using System;
using System.Collections.Generic;
using System.IO;
using Spatium.App;
using Spatium.Core.Flight;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Session;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Headless look-and-behaviour check: boots the game in play mode in a batch-mode editor, runs a scripted
    /// scenario against the session's command interfaces, and writes camera captures to
    /// <c>Library/captures/&lt;scenario&gt;/</c>. Deterministic frame time (60 fps capture rate), silent.
    /// Usage: <c>tools/art/play-capture.sh &lt;scenario&gt;</c>.
    /// </summary>
    [InitializeOnLoad]
    static class PlayCapture
    {
        const string ScenarioKey = "Spatium.PlayCapture.Scenario";

        // Capture size: 1920×1080 unless "-captureSize 2560x1440" is on the command line.
        static int Width => CaptureSize().x;
        static int Height => CaptureSize().y;

        sealed class Step
        {
            public double At;
            public Action<Context> Do;
        }

        sealed class Context
        {
            public IObjectResolver Container;
            public IFlightCommands Flight;
            public IWarpCommands Warp;
            public IAutopilot Autopilot;
            public Spatium.Gameplay.Cameras.ICameraCommands Camera;
            public IUniverseReader Universe;
            public Spatium.Gameplay.Map.IViewModeCommands View;
            public Camera MapCamera;
            public string OutDir;
            public RenderTexture Target;

            /// <summary>The HUD panel's own target: UI Toolkit draws into it and Capture composites it over the camera.</summary>
            public RenderTexture UiTarget;
            public UnityEngine.UIElements.PanelSettings Panel;
        }

        static List<Step> s_steps;
        static int s_next;
        static Context s_context;
        static double s_startTime;
        static int s_waitFrames;
        static double s_waitStarted;

        static PlayCapture()
        {
            if (!string.IsNullOrEmpty(SessionState.GetString(ScenarioKey, "")))
            {
                EditorApplication.update += Update;
            }
        }

        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-scenario");
            string scenario = index >= 0 && index + 1 < args.Length ? args[index + 1] : "orbit";
            SessionState.SetString(ScenarioKey, scenario);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Boot.unity");
            EditorApplication.update += Update;
            EditorApplication.EnterPlaymode();
        }

        static void Update()
        {
            if (!EditorApplication.isPlaying)
            {
                return;
            }

            try
            {
                Drive();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Finish(1);
            }
        }

        static void Drive()
        {
            if (s_context == null)
            {
                if (s_waitFrames++ == 0)
                {
                    s_waitStarted = EditorApplication.timeSinceStartup;
                }

                // Wall clock, not frames: loading the part prefabs takes seconds while a batch-mode editor spins thousands of updates.
                if (EditorApplication.timeSinceStartup - s_waitStarted > 120.0)
                {
                    throw new TimeoutException("PlayCapture: the sandbox session never started.");
                }

                var scope = UnityEngine.Object.FindFirstObjectByType<SandboxLifetimeScope>();
                if (scope == null || scope.Container == null || !scope.Container.Resolve<ISessionGate>().IsOpen)
                {
                    return;
                }

                string scenario = SessionState.GetString(ScenarioKey, "orbit");
                Time.captureFramerate = 60;
                s_context = new Context
                {
                    Container = scope.Container,
                    Flight = scope.Container.Resolve<IFlightCommands>(),
                    Warp = scope.Container.Resolve<IWarpCommands>(),
                    Autopilot = scope.Container.Resolve<IAutopilot>(),
                    Camera = scope.Container.Resolve<Spatium.Gameplay.Cameras.ICameraCommands>(),
                    Universe = scope.Container.Resolve<IUniverseReader>(),
                    View = scope.Container.Resolve<Spatium.Gameplay.Map.IViewModeCommands>(),
                    MapCamera = scope.Container.Resolve<Spatium.Gameplay.Map.MapView>().Camera,
                    OutDir = Path.Combine(Directory.GetCurrentDirectory(), "Library/captures", scenario),
                    Target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB),
                };
                Directory.CreateDirectory(s_context.OutDir);
                Camera.main.targetTexture = s_context.Target;
                s_context.MapCamera.targetTexture = s_context.Target;
                RouteUi(s_context);
                s_steps = Scenarios.Build(scenario);
                s_next = 0;
                s_startTime = Time.timeAsDouble;
                Debug.Log($"PlayCapture: scenario '{scenario}' started, {s_steps.Count} steps.");
                return;
            }

            double elapsed = Time.timeAsDouble - s_startTime;
            while (s_next < s_steps.Count && s_steps[s_next].At <= elapsed)
            {
                s_steps[s_next].Do(s_context);
                s_next++;
            }

            if (s_next >= s_steps.Count)
            {
                Finish(0);
            }
        }

        static void Finish(int code)
        {
            if (s_context?.Panel != null)
            {
                // The panel settings are an asset: leave them as the scene builder wrote them.
                s_context.Panel.targetTexture = null;
                s_context.Panel.clearColor = false;
            }

            SessionState.SetString(ScenarioKey, "");
            Debug.Log("PlayCapture: finished with code " + code);
            EditorApplication.Exit(code);
        }

        static Vector2Int CaptureSize()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-captureSize");
            if (index >= 0 && index + 1 < args.Length)
            {
                string[] parts = args[index + 1].Split('x');
                if (parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h))
                {
                    return new Vector2Int(w, h);
                }
            }

            return new Vector2Int(1920, 1080);
        }

        /// <summary>
        /// Renders the HUD panel into its own transparent texture (the scene's documents share one panel), so captures
        /// show exactly what a player sees: the camera image with the UI composited over it.
        /// </summary>
        static void RouteUi(Context context)
        {
            var document = UnityEngine.Object.FindAnyObjectByType<UnityEngine.UIElements.UIDocument>();
            if (document == null || document.panelSettings == null)
            {
                Debug.Log("PlayCapture: no UI document in the scene; captures show the cameras only.");
                return;
            }

            context.UiTarget = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            context.Panel = document.panelSettings;
            context.Panel.targetTexture = context.UiTarget;
            context.Panel.clearColor = true;
            context.Panel.colorClearValue = Color.clear;
        }

        static Color32[] Read(RenderTexture source)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = source;
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            Color32[] pixels = texture.GetPixels32();
            UnityEngine.Object.Destroy(texture);
            return pixels;
        }

        static float[] s_toLinear;

        /// <summary>UI over camera, premultiplied "over", blended in linear light as the GPU would.</summary>
        static void Composite(Color32[] scene, Color32[] ui)
        {
            if (s_toLinear == null)
            {
                s_toLinear = new float[256];
                for (int i = 0; i < 256; i++)
                {
                    s_toLinear[i] = Mathf.GammaToLinearSpace(i / 255f);
                }
            }

            for (int i = 0; i < scene.Length; i++)
            {
                Color32 u = ui[i];
                if (u.a == 0)
                {
                    continue;
                }

                float keep = 1f - u.a / 255f;
                Color32 c = scene[i];
                scene[i] = new Color32(
                    Encode(s_toLinear[u.r] + s_toLinear[c.r] * keep),
                    Encode(s_toLinear[u.g] + s_toLinear[c.g] * keep),
                    Encode(s_toLinear[u.b] + s_toLinear[c.b] * keep), 255);
            }
        }

        static byte Encode(float linear) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(linear)) * 255f), 0, 255);

        static void Capture(Context context, string name)
        {
            Color32[] pixels = Read(context.Target);
            if (context.UiTarget != null)
            {
                Composite(pixels, Read(context.UiTarget));
            }

            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(context.OutDir, name + ".png"), texture.EncodeToPNG());
            UnityEngine.Object.Destroy(texture);

            string telemetry = "no active vehicle";
            if (context.Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                var orbits = context.Container.Resolve<Spatium.Core.Vehicles.IOrbitReader>();
                string orbit = orbits.TryGet(vehicle.Id, out var readout)
                    ? $"alt={readout.Local.Altitude / 1000:F1}km vs={readout.Local.VerticalSpeed:F0} ap={readout.Orbit.ApoapsisAltitude / 1000:F0}km pe={readout.Orbit.PeriapsisAltitude / 1000:F0}km warp={context.Container.Resolve<ISimulationClock>().WarpRate:F0} "
                    : "";
                telemetry = orbit + $"t={context.Universe.Time:F1} r={vehicle.Position.Magnitude:F0} v={vehicle.Velocity.Magnitude:F1} " +
                            $"mass={vehicle.Mass:F0} stage={vehicle.CurrentStage}/{vehicle.StageCount} situation={vehicle.Situation} parts={vehicle.Parts.Count}";
            }

            var trajectory = context.Container.Resolve<Spatium.Gameplay.Map.IMapTrajectory>();
            if (trajectory.PatchCount > 0)
            {
                var patch = trajectory.Patches[0];
                telemetry += $" | patches={trajectory.PatchCount} end={patch.End} n={patch.Count} p0={patch.Points[0].Magnitude:F0} pMid={patch.Points[patch.Count / 2].Magnitude:F0} peAlt={patch.PeriapsisAltitude:F0} apAlt={patch.ApoapsisAltitude:F0}";
            }

            Debug.Log($"PlayCapture: captured {name} — {telemetry}");
        }

        /// <summary>The scripted scenarios. Times are seconds of game time since the session started.</summary>
        static class Scenarios
        {
            public static List<Step> Build(string name)
            {
                var steps = new List<Step>();
                void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
                void Shot(double t, string shot) => At(t, c => Capture(c, shot));

                switch (name)
                {
                    case "pad":
                        At(0.2, c => c.Camera.SetOrbit(125f, 6f, 150f));
                        Shot(2.0, "01_pad");
                        At(2.05, c => c.Camera.SetOrbit(150f, 12f, 55f));
                        Shot(2.3, "01b_pad_close");
                        At(2.35, c => c.Camera.SetOrbit(125f, 6f, 150f));
                        At(2.1, c => c.Autopilot.EngageAscent());
                        Shot(5.0, "02_ignition");
                        Shot(9.0, "03_liftoff");
                        Shot(20.0, "04_climb");
                        Shot(45.0, "05_pitch");
                        break;
                    case "ascent":
                        At(0.5, c => c.Camera.SetOrbit(140f, 10f, 160f));
                        At(1.0, c => c.Autopilot.EngageAscent());
                        Shot(14.0, "00_t13_tower_clear");
                        At(20.0, c => c.Warp.SetRate(4));
                        At(27.0, c => c.Camera.SetOrbit(200f, -25f, 220f));
                        Shot(30.0, "00b_t60_from_below");
                        At(30.5, c => c.Camera.SetOrbit(140f, 12f, 140f));
                        Shot(40.0, "01_t150");
                        Shot(70.0, "02_t270");
                        Shot(110.0, "03_t430");
                        Shot(180.0, "04_t700");
                        Shot(260.0, "05_t1000");
                        At(261.0, c => { c.View.SetMapOpen(true); c.View.FocusNext(); c.View.FocusNext(); c.View.SetMapViewDistance(4.5e7); });
                        Shot(263.0, "06_map");
                        At(263.5, c => { c.View.SetMapOpen(false); c.Warp.SetRate(1000); });
                        Shot(268.0, "07_warp_1000x");
                        break;
                    case "hud":
                        // Full HUD while coasting; a burn (Active, stage stack, warp limited); quiet for 8 s (receded);
                        // the booster burned out (caution: the Alert state).
                        Shot(2.0, "01_coast");
                        At(2.1, c => { c.Flight.SetHoldMode(AttitudeMode.Prograde); c.Flight.RequestStage(); c.Flight.SetThrottle(1); c.Warp.SetRate(1000); });
                        Shot(4.0, "02_burn_active");
                        At(4.1, c => { c.Flight.SetThrottle(0); c.Warp.SetRate(1); });
                        Shot(15.0, "03_quiet");
                        At(15.1, c => { c.Flight.SetThrottle(1); c.Warp.SetRate(4); });
                        Shot(58.0, "04_alert_depleted");
                        break;
                    case "map_overlay":
                        // A short prograde burn so the apsides separate, then the map at two zoom levels.
                        At(0.5, c => { c.Flight.SetHoldMode(AttitudeMode.Prograde); c.Flight.RequestStage(); c.Flight.SetThrottle(1); c.Warp.SetRate(4); });
                        At(4.5, c => { c.Flight.SetThrottle(0); c.Warp.SetRate(1); });
                        At(5.0, c => { c.View.SetMapOpen(true); c.View.SetMapViewDistance(4.0e7); });
                        Shot(7.0, "01_map_orbit");
                        At(7.1, c => c.View.SetMapViewDistance(1.2e9));
                        Shot(8.5, "02_map_moon");
                        break;
                    default:
                        throw new ArgumentException("Unknown scenario: " + name);
                }

                steps.Sort((a, b) => a.At.CompareTo(b.At));
                return steps;
            }
        }
    }
}

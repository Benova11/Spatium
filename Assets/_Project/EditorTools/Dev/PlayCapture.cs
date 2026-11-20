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
        const int Width = 1920;
        const int Height = 1080;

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
        }

        static List<Step> s_steps;
        static int s_next;
        static Context s_context;
        static double s_startTime;
        static int s_waitFrames;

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
                if (++s_waitFrames > 3000)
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
            SessionState.SetString(ScenarioKey, "");
            Debug.Log("PlayCapture: finished with code " + code);
            EditorApplication.Exit(code);
        }

        static void Capture(Context context, string name)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = context.Target;
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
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
                        At(0.2, c => c.Camera.SetOrbit(120f, 4f, 130f));
                        Shot(2.0, "01_pad");
                        At(2.05, c => c.Camera.SetOrbit(60f, 25f, 400f));
                        Shot(2.08, "01b_pad_wide");
                        At(2.1, c => c.Autopilot.EngageAscent());
                        Shot(5.0, "02_ignition");
                        Shot(9.0, "03_liftoff");
                        Shot(20.0, "04_climb");
                        Shot(45.0, "05_pitch");
                        break;
                    case "ascent":
                        At(1.0, c => c.Autopilot.EngageAscent());
                        At(20.0, c => c.Warp.SetRate(4));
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
                    default:
                        throw new ArgumentException("Unknown scenario: " + name);
                }

                steps.Sort((a, b) => a.At.CompareTo(b.At));
                return steps;
            }
        }
    }
}

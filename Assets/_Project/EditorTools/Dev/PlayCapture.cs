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
            public SandboxLifetimeScope Scope;
            public IObjectResolver Container;
            public ISessionCommands Session;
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
        static bool s_rebinding;
        static double s_rebindStarted;
        static SandboxLifetimeScope s_previousScope;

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
            if (s_context == null || s_rebinding)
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

                var scope = UnityEngine.Object.FindAnyObjectByType<SandboxLifetimeScope>();
                if (scope == null || scope == s_previousScope || scope.Container == null || !scope.Container.Resolve<ISessionGate>().IsOpen)
                {
                    return;
                }

                if (s_rebinding)
                {
                    // A reverted session: the scene and its scope are new. Scenario time stood still while it loaded.
                    Bind(s_context, scope);
                    s_rebinding = false;
                    s_startTime += Time.timeAsDouble - s_rebindStarted;
                    Debug.Log("PlayCapture: rebound to the reverted session.");
                    return;
                }

                string scenario = SessionState.GetString(ScenarioKey, "orbit");
                Time.captureFramerate = 60;
                s_context = new Context
                {
                    OutDir = Path.Combine(Directory.GetCurrentDirectory(), "Library/captures", scenario),
                    Target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB),
                };
                Directory.CreateDirectory(s_context.OutDir);
                Bind(s_context, scope);
                RouteUi(s_context);
                s_steps = Scenarios.Build(scenario);
                s_next = 0;
                s_startTime = Time.timeAsDouble;
                Debug.Log($"PlayCapture: scenario '{scenario}' started, {s_steps.Count} steps.");
                return;
            }

            double elapsed = Time.timeAsDouble - s_startTime;
            while (!s_rebinding && s_next < s_steps.Count && s_steps[s_next].At <= elapsed)
            {
                s_steps[s_next].Do(s_context);
                s_next++;
            }

            if (s_next >= s_steps.Count && !s_rebinding)
            {
                Finish(0);
            }
        }

        /// <summary>Points the context at a session's scope: its commands, readers and cameras.</summary>
        static void Bind(Context context, SandboxLifetimeScope scope)
        {
            IObjectResolver container = scope.Container;
            context.Scope = scope;
            context.Container = container;
            context.Flight = container.Resolve<IFlightCommands>();
            context.Warp = container.Resolve<IWarpCommands>();
            context.Autopilot = container.Resolve<IAutopilot>();
            context.Session = container.Resolve<ISessionCommands>();
            context.Camera = container.Resolve<Spatium.Gameplay.Cameras.ICameraCommands>();
            context.Universe = container.Resolve<IUniverseReader>();
            context.View = container.Resolve<Spatium.Gameplay.Map.IViewModeCommands>();
            context.MapCamera = container.Resolve<Spatium.Gameplay.Map.MapView>().Camera;
            Camera.main.targetTexture = context.Target;
            context.MapCamera.targetTexture = context.Target;
        }

        /// <summary>Reverts to launch and holds the scenario until the new session's scope is up.</summary>
        static void Revert(Context context)
        {
            s_previousScope = context.Scope;
            s_rebinding = true;
            s_rebindStarted = Time.timeAsDouble;
            s_waitFrames = 0;
            context.Session.RevertToLaunch();
            Debug.Log("PlayCapture: revert to launch requested.");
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

            // What the HUD says: the mission clock as formatted for display, the autopilot, and the current alert.
            var model = context.Container.Resolve<Spatium.Gameplay.Hud.IFlightHudModel>();
            var alerts = context.Container.Resolve<Spatium.Gameplay.Hud.IAlertFeed>();
            var met = new Spatium.UI.Formatting.FormattedValue();
            context.Container.Resolve<Spatium.UI.Formatting.IUnitFormatter>().MissionClock(model.MissionElapsed, met);
            telemetry += $" | met='{met.Text}' ascent={model.AscentEngaged} complete={model.AscentCompleted} armed={model.TrajectoryAlertsArmed}"
                         + $" alert={(alerts.HasAlert ? alerts.Current.Level + ":" + alerts.Current.Kind : "none")}";

            telemetry += " | " + AudioTelemetry(context.Container.Resolve<Spatium.Services.Audio.IAudioDiagnostics>());

            Debug.Log($"PlayCapture: captured {name} — {telemetry}");
        }

        static Dictionary<uint, Spatium.Core.Math.Vector3d> s_lastSmoke = new Dictionary<uint, Spatium.Core.Math.Vector3d>();

        /// <summary>
        /// Where the exhaust smoke is over the ground: every live smoke particle in the origin body's body-fixed frame (m),
        /// matched to its last logged place by its random seed, and the largest move since then. Smoke left in the air must
        /// stay put through origin moves (the anchor ceiling): it drifts by metres, it never jumps or follows the vehicle.
        /// </summary>
        static void LogSmoke(Context context)
        {
            var origin = context.Container.Resolve<Spatium.Gameplay.Space.IFloatingOrigin>();
            var frames = context.Container.Resolve<Spatium.Core.Bodies.IBodyFrames>();
            Spatium.Core.Math.QuaternionD bodyFromInertial = frames.BodyFixedToInertial(origin.Body, origin.Time).Inverse;
            var now = new Dictionary<uint, Spatium.Core.Math.Vector3d>();
            var buffer = new ParticleSystem.Particle[2000];
            double largest = 0;
            int matched = 0;
            foreach (var trail in UnityEngine.Object.FindObjectsByType<Spatium.Gameplay.Vehicles.ExhaustTrailView>(FindObjectsSortMode.None))
            {
                var particles = trail.GetComponent<ParticleSystem>();
                int n = particles.GetParticles(buffer);
                for (int i = 0; i < n; i++)
                {
                    Spatium.Core.Math.Vector3d inertial = origin.Position + Spatium.Gameplay.Space.SceneSpace.ToCore(buffer[i].position);
                    Spatium.Core.Math.Vector3d bodyFixed = bodyFromInertial.Rotate(inertial);
                    now[buffer[i].randomSeed] = bodyFixed;
                    if (s_lastSmoke.TryGetValue(buffer[i].randomSeed, out Spatium.Core.Math.Vector3d before))
                    {
                        largest = System.Math.Max(largest, Spatium.Core.Math.Vector3d.Distance(bodyFixed, before));
                        matched++;
                    }
                }
            }

            s_lastSmoke = now;
            context.Universe.TryGetActiveVehicle(out IVehicleReader vehicle);
            double altitude = vehicle != null
                ? vehicle.Position.Magnitude - context.Container.Resolve<Spatium.Core.Bodies.IBodyCatalog>().Get(vehicle.ReferenceBody).Radius
                : double.NaN;
            Debug.Log($"PlayCapture: smoke particles={now.Count} altitude={altitude / 1000:F1}km largest move over the ground since the last log={largest:F1}m ({matched} matched)");
        }

        /// <summary>The audio mix a listener would hear, read from the service (the run itself is silent): <c>audio: engine_booster=0.82 ... worldbus=1.00 muted=True</c>.</summary>
        static string AudioTelemetry(Spatium.Services.Audio.IAudioDiagnostics audio)
        {
            var text = new System.Text.StringBuilder("audio:");
            for (int i = 0; i < audio.ActiveLoopCount; i++)
            {
                Spatium.Services.Audio.AudioLoopInfo loop = audio.GetActiveLoop(i);
                text.Append(' ').Append(loop.CueName.Replace("_loop", string.Empty)).Append('=').Append(loop.Gain.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            }

            text.Append(" worldbus=").Append(audio.GetBusGain(Spatium.Services.Audio.AudioBus.World).ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            return text.Append(" muted=").Append(audio.Muted).ToString();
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

                        At(2.35, c => c.Camera.SetOrbit(250f, 18f, 900f));
                        Shot(2.6, "01c_pad_coast");
                        At(2.65, c => c.Camera.SetOrbit(125f, 6f, 150f));
                        At(2.1, c => c.Autopilot.EngageAscent());
                        Shot(5.0, "02_ignition");
                        Shot(9.0, "03_liftoff");
                        Shot(20.0, "04_climb");
                        Shot(45.0, "05_pitch");
                        break;
                    case "cutoff":
                        At(1.0, c => c.Autopilot.EngageAscent());
                        At(20.0, c => c.Warp.SetRate(4));
                        At(112.0, c => c.Warp.SetRate(1));
                        Shot(150.0, "01_before");
                        Shot(185.0, "02_mid"); Shot(215.0, "03_near"); Shot(240.0, "04_after");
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
                        // Through the surface-anchor ceiling (80 km): the smoke left below must stay put over the ground.
                        At(59.5, c => c.Camera.SetOrbit(140f, 35f, 6000f));
                        for (int i = 0; i < 20; i++)
                        {
                            At(58.0 + i * 0.5, LogSmoke);
                        }

                        Shot(60.0, "01b_t180_smoke_below_ceiling");
                        Shot(64.5, "01c_t198_smoke_above_ceiling");
                        Shot(67.0, "01d_t208_smoke_looking_back");
                        At(67.5, c => c.Camera.SetOrbit(140f, 12f, 140f));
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
                        // On the pad (full HUD, then receded after 6 s idle); the ascent program with the warp refused
                        // (advisory, Active); climbing under thrust (no false impact warning); later in the ascent.
                        Shot(2.0, "01_pad");
                        Shot(9.0, "02_pad_quiet");
                        At(9.1, c => { c.Autopilot.EngageAscent(); c.Warp.SetRate(1000); });
                        Shot(13.0, "03_ascent_active");
                        At(13.1, c => c.Warp.SetRate(4));
                        Shot(30.0, "04_climb");
                        Shot(60.0, "05_ascent_late");
                        break;
                    case "map_overlay":
                        // The map during the ascent (suborbital: apoapsis and impact markers) at two zoom levels.
                        At(0.5, c => c.Autopilot.EngageAscent());
                        At(10.0, c => c.Warp.SetRate(4));
                        At(40.0, c => { c.View.SetMapOpen(true); c.View.SetMapViewDistance(4.0e7); });
                        Shot(42.0, "01_map_orbit");
                        At(42.1, c => c.View.SetMapViewDistance(1.2e9));
                        Shot(43.5, "02_map_moon");
                        break;
                    case "revert":
                        // Launch, revert while climbing, the pad again (situation Prelaunch, clock T+ —), launch again.
                        // Scenario time stands still while the reverted session loads.
                        At(0.2, c => c.Camera.SetOrbit(125f, 6f, 150f));
                        Shot(1.0, "01_pad");
                        At(1.1, c => c.Autopilot.EngageAscent());
                        At(14.0, c => c.Camera.SetOrbit(140f, 10f, 160f));
                        Shot(15.0, "02_climbing");
                        At(15.1, Revert);
                        At(15.3, c => c.Camera.SetOrbit(125f, 6f, 150f));
                        Shot(17.0, "03_pad_after_revert");
                        At(17.1, c => c.Autopilot.EngageAscent());
                        At(28.0, c => c.Camera.SetOrbit(140f, 10f, 160f));
                        Shot(29.0, "04_relaunch_climbing");
                        // Engines off: the vehicle falls back and is destroyed — the sticky warning offers the revert.
                        At(29.1, c => { c.Flight.SetThrottle(0); c.Camera.SetOrbit(125f, 8f, 400f); });
                        Shot(60.0, "05_destroyed");
                        At(60.1, Revert);
                        Shot(62.0, "06_pad_after_second_revert");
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

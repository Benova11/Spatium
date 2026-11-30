using System;
using System.Collections.Generic;
using System.IO;
using Cysharp.Threading.Tasks;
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
    static partial class PlayCapture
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
            string scenario = SessionState.GetString(ScenarioKey, "");
            if (!string.IsNullOrEmpty(scenario))
            {
                InstallStubs(scenario);
                EditorApplication.update += Update;
            }
        }

        /// <summary>The hud_atmosphere scenario's hand-set structural loads (dev only; the structural model is not wired yet).</summary>
        static readonly CaptureStructuralReadout s_structure = new CaptureStructuralReadout();
        static bool s_stubsInstalled;

        /// <summary>
        /// Installs the scenario's dev stubs into every lifetime scope built from now on (VContainer's extra installers run after a
        /// scope's own registrations, so the stub replaces the null structural readout). Static state does not survive the domain
        /// reload of entering play mode, so this runs again from the static constructor.
        /// </summary>
        static void InstallStubs(string scenario)
        {
            if (s_stubsInstalled)
            {
                return;
            }

            s_stubsInstalled = true;
            // Where the game starts: flight scenarios on the pad with the default stock vehicle (LV-1), hall scenarios per AssemblyCapture.
            var start = new Spatium.Services.Runtime.StartupOptions(
                CompanyCapture.Handles(scenario) ? Spatium.Services.Runtime.StartScreen.Entry : AssemblyCapture.StartFor(scenario));
            VContainer.Unity.LifetimeScope.Enqueue(builder => builder.RegisterInstance<Spatium.Services.Runtime.IStartupOptions>(start));
            if ((scenario.StartsWith("plan_", StringComparison.Ordinal) && scenario != "plan_return") || scenario == "exec_tli" || scenario == "cockpit_orbit")
            {
                // The planning captures start the LV-9 upper stack in a parking orbit (dev only): placed before the session opens.
                VContainer.Unity.LifetimeScope.Enqueue(builder =>
                    builder.Register<ParkingOrbitStartCommand>(Lifetime.Scoped).As<ISandboxStartCommand>());
            }

            if (scenario.StartsWith("entry", StringComparison.Ordinal) && scenario != "entry_ui")
            {
                // The entry captures start the LV-9 capsule at the interface (dev only): placed before the session opens.
                EntryStart.FlightPathAngle = EntryFlightPathAngle(scenario);
                EntryStart.LandingSurface = scenario == "entry_land" ? Spatium.Core.Terrain.SurfaceKind.Land : Spatium.Core.Terrain.SurfaceKind.Water;
                EntryStart.Backwards = scenario == "entry_apex";
                VContainer.Unity.LifetimeScope.Enqueue(builder =>
                    builder.Register<EntryStartCommand>(Lifetime.Scoped).As<ISandboxStartCommand>());
            }

            if (scenario.StartsWith("descent", StringComparison.Ordinal) || scenario == "hard_landing" || scenario == "site_target" || scenario == "plan_return"
                || scenario == "map_systems"
                || scenario == "checkpoint_revert" || scenario == "systems_hud" || scenario == "save_load" || scenario == "load_failures")
            {
                // The descent capture starts the LV-9 lander stack in lunar orbit (dev only): placed before the session opens.
                VContainer.Unity.LifetimeScope.Enqueue(builder =>
                    builder.Register<LunarOrbitStartCommand>(Lifetime.Scoped).As<ISandboxStartCommand>());
            }

            if (scenario == "hud_atmosphere")
            {
                VContainer.Unity.LifetimeScope.Enqueue(builder =>
                    builder.RegisterInstance<Spatium.Gameplay.Hud.IStructuralReadout>(s_structure));
            }

        }

        /// <summary>
        /// Leaves the default vehicle's session for a stock flight of <paramref name="stockId"/> (as the entry screen's Fly does)
        /// and holds the scenario until the new session's scope is up; scenario time restarts there.
        /// </summary>
        static void FlyStock(Context context, string stockId)
        {
            IObjectResolver root = context.Container;
            root.Resolve<Spatium.Gameplay.Vehicles.IStockVehicles>().TryGet(stockId, out Spatium.Gameplay.Vehicles.StockVehicle vehicle);
            FlyRequest(context, root.Resolve<Spatium.Gameplay.Flow.IFlowRequests>().StockFlight(vehicle));
            Debug.Log($"PlayCapture: stock flight of '{stockId}' requested.");
        }

        /// <summary>Leaves the session for a flight of <paramref name="request"/> and holds the scenario until the new scope is up.</summary>
        static void FlyRequest(Context context, Spatium.Gameplay.Flow.SessionRequest request)
        {
            s_previousScope = context.Scope;
            s_rebinding = true;
            s_rebindStarted = Time.timeAsDouble;
            s_waitFrames = 0;
            context.Container.Resolve<Spatium.Gameplay.Flow.IGameFlowService>().EnterSandboxAsync(request, System.Threading.CancellationToken.None).Forget();
        }

        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-scenario");
            string scenario = index >= 0 && index + 1 < args.Length ? args[index + 1] : "orbit";
            SessionState.SetString(ScenarioKey, scenario);
            InstallStubs(scenario);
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
                string scenario = SessionState.GetString(ScenarioKey, "orbit");
                if (CompanyCapture.Handles(scenario))
                {
                    // S8 T3: the company's Board (its own driver: title screen, company scene, back).
                    if (CompanyCapture.Drive(scenario, Width, Height))
                    {
                        Finish(0);
                    }

                    return;
                }

                if (AssemblyCapture.Handles(scenario))
                {
                    if (AssemblyCapture.Drive(scenario, Width, Height))
                    {
                        Finish(0);
                    }

                    return;
                }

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
            // A scenario's per-frame dev driver (PlayCapture.Return.cs: the canopy stand-in), every frame whatever the steps do.
            s_everyFrame?.Invoke(s_context);
            if (s_hold != null)
            {
                // A scenario waits on something (PlayCapture.Moon.cs: the Moon's terrain): its time stands still meanwhile.
                if (s_hold(s_context))
                {
                    s_startTime = Time.timeAsDouble - s_holdAt;
                    return;
                }

                s_hold = null;
            }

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
            AssemblyCapture.RestorePanel();
            CompanyCapture.RestorePanel();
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
            // The HUD's panel, not a cockpit display's (those render into their own RenderTextures, which the interior shows).
            var panel = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(Spatium.EditorTools.Content.UiContentBuilder.PanelSettingsPath);
            if (panel == null)
            {
                Debug.Log("PlayCapture: no HUD panel settings; captures show the cameras only.");
                return;
            }

            context.UiTarget = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            context.Panel = panel;
            context.Panel.targetTexture = context.UiTarget;
            context.Panel.clearColor = true;
            context.Panel.colorClearValue = Color.clear;
        }

        internal static Color32[] Read(RenderTexture source)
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
        internal static void Composite(Color32[] scene, Color32[] ui)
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
            s_lastCaptureFrame = Time.frameCount;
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

            var planning = context.Container.Resolve<Spatium.Gameplay.Planning.IPlanningReadModel>();
            if (planning.HasTrajectory && planning.Plan.Patches.Count > 0)
            {
                var patch = planning.Plan.Patches[0];
                telemetry += $" | patches={planning.Plan.Patches.Count} end={patch.End} body={patch.Body} nodes={planning.Nodes.Count} target={planning.TargetName}";
            }

            // What the HUD says: the mission clock as formatted for display, the autopilot, and the current alert.
            var model = context.Container.Resolve<Spatium.Gameplay.Hud.IFlightHudModel>();
            var alerts = context.Container.Resolve<Spatium.Gameplay.Hud.IAlertFeed>();
            var met = new Spatium.UI.Formatting.FormattedValue();
            context.Container.Resolve<Spatium.UI.Formatting.IUnitFormatter>().MissionClock(model.MissionElapsed, met);
            telemetry += $" | met='{met.Text}' ascent={model.AscentEngaged} complete={model.AscentCompleted} armed={model.TrajectoryAlertsArmed}"
                         + $" alert={(alerts.HasAlert ? alerts.Current.Level + ":" + alerts.Current.Kind : "none")}";

            telemetry += " | " + AirTelemetry(context, model, alerts);
            telemetry += " | " + FramingTelemetry(context);
            telemetry += " | " + AudioTelemetry(context.Container.Resolve<Spatium.Services.Audio.IAudioDiagnostics>());
            telemetry += $" | ev={UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<UnityEngine.Rendering.HighDefinition.Exposure>().fixedExposure.value:F2}";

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

        static bool s_orbitLogged;

        /// <summary>Once: the mission time, orbit and propellant left when the ascent program reports the orbit reached.</summary>
        static void LogOrbitReached(Context context)
        {
            var model = context.Container.Resolve<Spatium.Gameplay.Hud.IFlightHudModel>();
            if (s_orbitLogged || !model.AscentCompleted)
            {
                return;
            }

            s_orbitLogged = true;
            Debug.Log($"PlayCapture: orbit reached at T+{model.MissionElapsed:F0}s ap={model.ApoapsisAltitude / 1000:F1}km pe={model.PeriapsisAltitude / 1000:F1}km "
                      + AirTelemetry(context, model, context.Container.Resolve<Spatium.Gameplay.Hud.IAlertFeed>()));
        }

        /// <summary>
        /// The HUD's M2 column as the model holds it, the stage rows' engine state, the propellant left on board and the alert's
        /// words: <c>mach=0.87 q=28.4kPa aoa=1.2deg maxq=30.8kPa passed=False qlimit=True load=0.42 dv=9123 prop=123456kg S1:Running/R3</c>.
        /// </summary>
        static string AirTelemetry(Context context, Spatium.Gameplay.Hud.IFlightHudModel model, Spatium.Gameplay.Hud.IAlertFeed alerts)
        {
            var text = new System.Text.StringBuilder();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            text.Append("air=").Append(model.InAir)
                .Append(" mach=").Append(model.Mach.ToString("F2", inv))
                .Append(" q=").Append((model.DynamicPressure / 1000).ToString("F1", inv)).Append("kPa")
                .Append(" aoa=").Append((model.AngleOfAttack * 180 / Math.PI).ToString("F1", inv)).Append("deg")
                .Append(" qalpha=").Append(model.QAlpha.ToString("F0", inv))
                .Append(" maxq=").Append((model.MaxDynamicPressure / 1000).ToString("F1", inv)).Append("kPa")
                .Append(" passed=").Append(model.MaxQPassed)
                .Append(" qlimit=").Append(model.ThrottleLimitedByDynamicPressure)
                .Append(" thr=").Append(model.ThrottleCommand.ToString("F2", inv))
                .Append(" load=").Append(model.StructuralLoad.ToString("F2", inv))
                .Append(" dv=").Append(model.TotalDeltaV.ToString("F0", inv));

            double propellant = 0;
            if (context.Universe.TryGetActiveVehicle(out IVehicleReader vehicle))
            {
                foreach (IPartReader part in vehicle.Parts)
                {
                    foreach (IPartModuleReader module in part.Modules)
                    {
                        if (module is ITankModuleReader tank)
                        {
                            propellant += tank.Amount;
                        }
                    }
                }
            }

            text.Append(" prop=").Append(propellant.ToString("F0", inv)).Append("kg stages=");
            foreach (Spatium.Gameplay.Hud.HudStage stage in model.Stages)
            {
                text.Append(stage.Label.Split(' ')[0]).Append(':').Append(stage.Engines).Append("/R").Append(stage.RestartsLeft).Append(' ');
            }

            // The power grade's inputs (S6 UX gate B2/B3: why PWR is or is not a caution).
            var systems = context.Container.Resolve<Spatium.Gameplay.Hud.ISystemsReadModel>();
            if (systems.HasPower)
            {
                Spatium.Core.Power.StowedExpectation stowed = systems.Stowed;
                text.Append("pwr=").Append(systems.Levels.Power).Append(" cause=").Append(systems.Power.Shortfall)
                    .Append(" emptyIn=").Append((systems.PowerEmptyIn / 3600).ToString("F2", inv)).Append("h wings=")
                    .Append(systems.HasAppendages ? systems.Appendages.Wings.Deployed + "/" + systems.Appendages.Wings.Count + " lim " + systems.Appendages.Wings.LoadLimit.ToString("F2", inv) : "none")
                    .Append(" stowed=").Append(stowed.Phase).Append(" peak ").Append(stowed.PeakAcceleration.ToString("F2", inv))
                    .Append(" end+").Append((stowed.PhaseEnd - systems.ReadTime).ToString("F0", inv)).Append("s ");
            }

            if (alerts.HasAlert)
            {
                var words = new Spatium.UI.Hud.AlertText(context.Container.Resolve<Spatium.UI.Formatting.IUnitFormatter>());
                words.Update(alerts.Current);
                text.Append("alertText='").Append(alerts.Current.Level).Append(' ').Append(words.Text).Append("' +").Append(alerts.OthersCount);
            }

            return text.ToString();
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
        static partial class Scenarios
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
                        FrameCost(steps, 4.9, "pad at ignition");
                        Shot(5.0, "02_ignition");
                        Shot(9.0, "03_liftoff");
                        Shot(20.0, "04_climb");
                        Shot(45.0, "05_pitch");
                        break;
                    case "lv9_pad":
                        // LV-9 (169.5 m) on the 9 m pad (vehicle plane 19 m, tower roof 198 m); the camera orbits the centre of
                        // mass (≈ 68 m above the base). Wide; the base with its 34 engines from the apron; the spacecraft and the
                        // crew arm from above. The session starts with the default LV-1; the stock flight of LV-9 replaces it.
                        At(0.1, c => FlyStock(c, "lv9"));
                        At(0.2, c => c.Camera.SetOrbit(125f, 6f, 520f));
                        Shot(2.0, "01_wide");
                        At(2.05, c => c.Camera.SetOrbit(100f, -32f, 120f));
                        Shot(2.4, "02_base_engines");
                        At(2.45, c => c.Camera.SetOrbit(205f, 52f, 170f));
                        Shot(2.8, "03_top_spacecraft_crew_arm");
                        At(2.85, c => c.Camera.SetOrbit(30f, 2f, 1400f));
                        Shot(3.2, "04_site_from_afar");
                        At(3.25, c => c.Camera.SetOrbit(125f, 6f, 520f));
                        FrameCost(steps, 3.3, "34 engines unlit");
                        At(4.0, c => c.Autopilot.EngageAscent());
                        FrameCost(steps, 9.0, "34 plumes at full thrust");
                        Shot(9.5, "05_ignition_34_plumes");
                        Shot(14.0, "06_liftoff");
                        break;
                    case "lv9_ascent":
                        // Warp 4 from 20 s: mission time ≈ 4 × (t − 20) + 19. Max-Q ≈ T+65 s, staging ≈ T+172 s, the shroud
                        // at ≈ T+200 s, second-stage cut-off in orbit ≈ T+405 s.
                        At(0.1, c => FlyStock(c, "lv9"));
                        At(0.5, c => c.Camera.SetOrbit(140f, 8f, 480f));
                        At(1.0, c => c.Autopilot.EngageAscent());
                        Shot(4.5, "01_ignition");
                        Shot(12.0, "02_liftoff");
                        At(12.5, c => c.Camera.SetOrbit(160f, 6f, 260f));
                        Shot(18.0, "03_tower_clear");
                        At(20.0, c => c.Warp.SetRate(4));
                        FrameCost(steps, 31.4, "lv9 ascent at max-Q");
                        Shot(31.5, "04_max_q");
                        At(50.0, c => c.Camera.SetOrbit(140f, 12f, 330f));
                        Shot(57.5, "05_before_staging");
                        Shot(59.0, "06_staging");
                        Shot(61.0, "07_second_stage");
                        Shot(66.0, "08_shroud_jettison");
                        Shot(90.0, "09_second_stage_late");
                        for (int i = 0; i < 80; i++)
                        {
                            At(60.0 + i, LogOrbitReached);
                        }

                        Shot(118.0, "10_orbit");
                        break;
                    case "breakup":
                        // A hard pitch-over near max-Q: the structure fails at a joint and the pieces fly on.
                        At(0.5, c => c.Camera.SetOrbit(150f, 8f, 170f));
                        At(1.0, c => c.Autopilot.EngageAscent());
                        At(12.0, c => c.Warp.SetRate(2));
                        Shot(20.0, "01_before");
                        At(20.5, c =>
                        {
                            c.Universe.TryGetActiveVehicle(out IVehicleReader v);
                            c.Autopilot.Disengage();
                            c.Flight.SetThrottle(1);
                            c.Flight.SetHoldDirection(Spatium.Core.Math.Vector3d.Cross(v.Position, v.Velocity).Normalized);
                            c.Warp.SetRate(1);
                        });
                        Shot(21.5, "02_turning");
                        Shot(22.5, "03");
                        Shot(23.5, "04");
                        Shot(24.5, "05");
                        Shot(26.0, "06");
                        Shot(29.0, "07_after");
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
                        // The booster plume just before staging (~70 km): opened wide in the thin air.
                        Shot(50.5, "01a_before_staging");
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
                        // The in-game ascent's result: the first probe that finds the program complete logs it once.
                        for (int i = 0; i < 160; i++)
                        {
                            At(100.0 + i, LogOrbitReached);
                        }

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
                    case "hud_atmosphere":
                        HudAtmosphere(steps);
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
                    case "plan_tli":
                        PlanTli(steps);
                        break;
                    case "plan_soi":
                        PlanSoi(steps);
                        break;
                    case "exec_tli":
                        ExecTli(steps);
                        break;
                    case "descent":
                        Descent(steps);
                        break;
                    case "lunar_liftoff":
                        LunarLiftoff(steps);
                        break;
                    case "checkpoint_revert":
                        CheckpointRevert(steps);
                        break;
                    case "plan_return":
                        PlanReturn(steps);
                        break;
                    case "map_systems":
                        MapSystems(steps);
                        break;
                    case "entry":
                    case "entry_steep":
                    case "entry_shallow":
                    case "entry_guided":
                    case "entry_backup":
                    case "entry_spin":
                    case "entry_apex":
                    case "entry_land":
                        // The way home on screen (S5 T5): PlayCapture.Entry.cs.
                        Entry(steps, name);
                        break;
                    case "hard_landing":
                        HardLanding(steps);
                        break;
                    case "site_target":
                        SiteTarget(steps);
                        break;
                    case "pad_mission":
                        // UX gate, first 30 seconds: the entry screen's mission on the pad — WINDOW, PAD clock, pad hint, ; to the window.
                        PadMission(steps);
                        break;
                    case "mission_moon":
                        // The end-to-end mission, pad to the Moon's surface (Sprint 4 T8): PlayCapture.Mission.cs.
                        MissionMoon(steps);
                        break;
                    case "mission_round_trip":
                        // mission_moon and the way home to a splashdown (S5 T8): PlayCapture.RoundTrip.cs.
                        MissionRoundTrip(steps);
                        break;
                    case "systems_hud":
                        // S6 T6, UX living-vehicle §2-§4, §9: the SYSTEMS block in lunar orbit.
                        SystemsHud(steps);
                        break;
                    case "systems_wings_stowed":
                        // S6 T6, UX living-vehicle §6.1: the wings left stowed after TLI, the coast to the crew lost.
                        SystemsWingsStowed(steps);
                        break;
                    case "systems_early_separation":
                        // §6.2: the return stage dropped at EI - 5 h.
                        SystemsEarlySeparation(steps);
                        break;
                    case "systems_tight_deadband":
                        // §6.3: the dead-band at 0.1 deg on the return coast.
                        SystemsTightDeadBand(steps);
                        break;
                    case "flight_menu":
                        // Esc menu on the pad: open (the flight pauses), shown with Revert to assembly when launched from the hall.
                        At(0.2, c => c.Camera.SetOrbit(125f, 6f, 150f));
                        At(1.0, c =>
                        {
                            var menu = c.Container.Resolve<Spatium.UI.Hud.IFlightMenu>();
                            menu.Open();
                            Debug.Log($"PlayCapture: flight menu open={menu.IsOpen} paused={c.Container.Resolve<Spatium.Gameplay.Hud.IFlightHudModel>().Paused} "
                                      + $"fromAssembly={c.Session.CameFromAssembly}");
                        });
                        Shot(1.5, "01_flight_menu");
                        At(1.6, c => c.Container.Resolve<Spatium.UI.Hud.IFlightMenu>().Close());
                        Shot(2.0, "02_menu_closed");
                        break;
                    default:
                        // The Moon's look captures (Sprint 4 T7) live in PlayCapture.Moon.cs, the cockpit's (Sprint 5 T6) in PlayCapture.Cockpit.cs.
                        if (!BuildCockpit(name, steps) && !BuildMoon(name, steps) && !BuildReturn(name, steps) && !BuildLaunch(name, steps)
                            && !BuildLookPass(name, steps) && !BuildLookPass3(name, steps) && !BuildSaves(name, steps))
                        {
                            throw new ArgumentException("Unknown scenario: " + name);
                        }

                        break;
                }

                steps.Sort((a, b) => a.At.CompareTo(b.At));
                return steps;
            }

            /// <summary>
            /// Logs the editor's wall-clock frame cost over the half second (30 captured frames) before <paramref name="at"/>:
            /// a batch-mode editor rendering at the capture size, so a comparison between moments, not a player budget.
            /// </summary>
            static void FrameCost(List<Step> steps, double at, string what)
            {
                double started = 0;
                int frames = 0;
                steps.Add(new Step { At = at - 0.5, Do = c => { started = Time.realtimeSinceStartupAsDouble; frames = Time.frameCount; } });
                steps.Add(new Step
                {
                    At = at,
                    Do = c => Debug.Log($"PlayCapture: frame cost ({what}): {(Time.realtimeSinceStartupAsDouble - started) * 1000.0 / Math.Max(1, Time.frameCount - frames):F1} ms " +
                                        $"over {Time.frameCount - frames} frames"),
                });
            }

            /// <summary>
            /// The HUD's M2 column through an ascent (spec §2.7): the pad (no air data), the climb (Mach, q rising), the max-Q
            /// bucket (the throttle's "q limit"), max-Q passed (marker and advisory), the load bar with hand-set loads (caution,
            /// warning, a faked structural failure), the upper stage out of the air (air data receded). Warp 4× from 10 s: mission
            /// time ≈ 4 × (t − 10) + 8. Probes log the model every few seconds; shots are named by mission time.
            /// </summary>
            static void HudAtmosphere(List<Step> steps)
            {
                void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
                void Shot(double t, string shot) => At(t, c => Capture(c, shot));

                At(0.2, c => c.Camera.SetOrbit(140f, 10f, 160f));
                Shot(2.0, "01_pad");
                At(2.1, c => c.Autopilot.EngageAscent());
                At(10.0, c => c.Warp.SetRate(4));
                Shot(15.5, "02_t30_climb");
                At(16.0, c => s_structure.Set(0.42, "interstage", "bending"));
                Shot(21.0, "03_t52_bucket");
                Shot(23.0, "04_t60_bucket");
                Shot(25.0, "05_t68");
                Shot(26.5, "06_t74");
                Shot(28.0, "07_t80");
                Shot(29.5, "08_t86");
                Shot(31.0, "09_t92");
                At(31.1, c => s_structure.Set(0.78, "interstage", "bending"));
                Shot(32.0, "10_t96_load_caution");
                At(32.1, c => s_structure.Set(0.93, "interstage", "bending"));
                Shot(33.0, "11_t100_load_warning");
                At(33.1, c =>
                {
                    // A faked break at the interstage (instance 5): the alert line's warning, then the loads back to normal.
                    // Through the simulation's own event sink, as the structural model will publish it.
                    c.Container.Resolve<ISimulationEventSink>().Publish(new PartBroken(c.Universe.Time, c.Universe.ActiveVehicleId, 5, Spatium.Core.Structure.LoadComponent.Bending, 5.2e6, 4.82e6));
                    s_structure.Set(0.35, "interstage", "bending");
                });
                Shot(34.0, "12_t104_structural_failure");
                for (int i = 0; i < 40; i++)
                {
                    At(14.0 + i * 1.0, c => Debug.Log("PlayCapture: probe " + AirTelemetry(c,
                        c.Container.Resolve<Spatium.Gameplay.Hud.IFlightHudModel>(), c.Container.Resolve<Spatium.Gameplay.Hud.IAlertFeed>())));
                }

                Shot(45.0, "13_t148");
                Shot(52.0, "14_t176_upper_stage");
                // A coast below the top of the atmosphere: the upper stage shut down (advisory with its restarts), warp asked for
                // 1000x and held at 4x "in the atmosphere (Earth)", then a relight (advisory, one restart fewer).
                At(52.5, c => { c.Autopilot.Disengage(); c.Flight.SetThrottle(0); });
                At(53.5, c => c.Warp.SetRate(1000));
                Shot(55.0, "15_t188_coast_shutdown_warp_limit");
                At(56.0, c => { c.Warp.SetRate(1); c.Flight.SetThrottle(1); });
                Shot(57.0, "16_t192_relit");
                At(57.5, c => c.Warp.SetRate(4));
                Shot(66.0, "17_t228_upper_stage_vacuum");
            }
        }
    }
}

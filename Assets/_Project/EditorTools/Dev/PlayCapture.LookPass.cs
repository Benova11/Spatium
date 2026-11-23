using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Terrain;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Vehicles;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Look pass 2 (S6 T9) captures:
    /// <list type="bullet">
    /// <item><c>dusk_look</c>: the player's real first launch — the entry screen's mission (pad_mission's flight), warped to its window (near
    /// sunset), the HUD hidden; the pad from the beach and from the mood frame's distance, ignition, lift-off, tower clear, 1 km, 5 km and
    /// the trail climbing into sunlight, with the frame cost at lift-off.</item>
    /// <item><c>lunar_bands</c>: the low-Sun banding isolated — the Sun 1° below the horizon at 15 km (moon_terminator's first frame) and
    /// 2° above it: the whole, the far sky planet's ground alone, and the whole again once the patches have settled; the exposure
    /// logged with every shot and finally held fixed.</item>
    /// </list>
    /// </summary>
    static partial class PlayCapture
    {
        static bool BuildLookPass(string name, List<Step> steps)
        {
            switch (name)
            {
                case "dusk_look":
                    DuskLook(steps);
                    return true;
                case "lunar_bands":
                    LunarBands(steps);
                    return true;
                default:
                    return false;
            }
        }

        static void DuskLook(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            void Shot(double t, string shot) => At(t, c => { LogExposure("dusk " + shot); LogCloud(shot); Capture(c, shot); });
            void Beach(double t, float fieldOfView, float lookHeight) => At(t, c => SiteCamera(c, new Vector3(822f, -3.0f, -620f), new Vector3(0f, lookHeight, 0f), fieldOfView));
            // The mood frame's view: across the lagoon some 3.5 km south-east of the pad, low over the water.
            void Afar(double t, float fieldOfView, float lookHeight) => At(t, c => SiteCamera(c, new Vector3(2400f, -1.0f, -2600f), new Vector3(0f, lookHeight, 0f), fieldOfView));
            void FrameCost(double at, string what)
            {
                double started = 0;
                int frames = 0;
                At(at - 0.5, c => { started = Time.realtimeSinceStartupAsDouble; frames = Time.frameCount; });
                At(at, c => Debug.Log($"PlayCapture: frame cost ({what}): {(Time.realtimeSinceStartupAsDouble - started) * 1000.0 / Math.Max(1, Time.frameCount - frames):F1} ms " +
                                      $"over {Time.frameCount - frames} frames"));
            }

            At(0.1, c =>
            {
                IObjectResolver root = c.Container;
                root.Resolve<IStockVehicles>().TryGet(root.Resolve<GameFlowConfig>().MissionVehicleId, out StockVehicle lv9);
                FlyRequest(c, root.Resolve<IFlowRequests>().MissionFlight(lv9, new BodyId(root.Resolve<GameFlowConfig>().MissionTargetBody)));
            });
            At(0.3, c => c.Camera.SetOrbit(125f, 6f, 520f));
            At(0.5, HideHud);
            At(1.0, c => Debug.Log("PlayCapture: dusk_look ; engaged " + c.Container.Resolve<IWarpToEvent>().Engage()));
            // pad_mission reaches its window 22 s after ';'.
            Beach(22.0, 26f, 95f);
            Shot(23.0, "01_pad_from_beach");
            Afar(23.05, 14f, 120f);
            Shot(23.6, "02_pad_afar");
            At(23.65, EndDevView);
            At(23.7, c => c.Camera.SetOrbit(125f, 6f, 520f));
            Shot(24.2, "03_pad_wide");

            const double E = 24.5;
            At(E, c => c.Autopilot.EngageAscent());
            Shot(E + 1.6, "04_ignition");
            Beach(E + 1.65, 26f, 80f);
            Shot(E + 2.6, "05_ignition_from_beach");
            At(E + 2.65, EndDevView);
            FrameCost(E + 5.0, "dusk lift-off (pad_mission)");
            Shot(E + 5.1, "06_liftoff");
            Afar(E + 5.15, 14f, 140f);
            Shot(E + 6.6, "07_liftoff_afar");
            At(E + 6.65, EndDevView);
            At(E + 6.7, c => c.Camera.SetOrbit(160f, 6f, 260f));
            Shot(E + 11.1, "08_tower_clear");
            Beach(E + 11.15, 34f, 260f);
            Shot(E + 14.0, "09_climb_from_beach");
            At(E + 14.05, EndDevView);
            At(E + 14.1, c => c.Camera.SetOrbit(150f, 14f, 420f));
            Shot(E + 19.1, "10_climb_1km");
            At(E + 21.1, c => c.Warp.SetRate(4));
            At(E + 21.2, c => c.Camera.SetOrbit(150f, 22f, 600f));
            Shot(E + 27.0, "11_climb_5km");
            Afar(E + 27.05, 40f, 3000f);
            Shot(E + 28.0, "12_trail_afar");
            Beach(E + 28.05, 50f, 6000f);
            Shot(E + 31.0, "13_trail_from_beach");
            Afar(E + 31.05, 50f, 9000f);
            Shot(E + 34.0, "14_trail_afar_late");
            At(E + 34.05, EndDevView);
            // S6 T10: the twilight column — the vehicle 40–100 km up in sunlight over a ground already in dusk, from the beach and from a
            // hundred kilometres away (warp 4 from E + 21: mission time ≈ 4 × (t − E − 21) + E + 21).
            At(E + 52.0, c => SiteCamera(c, new Vector3(822f, -3.0f, -620f), new Vector3(25000f, 40000f, 0f), 64f));
            Shot(E + 54.0, "15_twilight_trail_from_beach");
            At(E + 62.0, c => SiteCamera(c, new Vector3(822f, -3.0f, -620f), new Vector3(45000f, 45000f, 0f), 64f));
            Shot(E + 64.0, "16_twilight_trail_from_beach_late");
            At(E + 64.1, c => SiteCamera(c, new Vector3(-95000f, 900f, -35000f), new Vector3(20000f, 45000f, 25000f), 34f));
            Shot(E + 65.0, "17_twilight_trail_from_100km");
            At(E + 65.05, EndDevView);
        }

        static void LunarBands(List<Step> steps)
        {
            const double Lat = MoonStart.SiteLatitudeDegrees, Lon = MoonStart.SiteLongitudeDegrees;
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            double t = 0.0;

            At(0.02, c => Get<Spatium.Gameplay.Bodies.ITerrainLoader>(c).Request(new BodyId("moon")));
            At(0.05, c =>
            {
                double started = Time.realtimeSinceStartupAsDouble;
                s_holdAt = 0.05;
                s_hold = ctx => !Get<IHeightFieldSource>(ctx).TryGet(new BodyId("moon"), out _) && Time.realtimeSinceStartupAsDouble - started < 60.0;
            });
            At(0.1, HideHud);

            void Series(string prefix, double sunElevation, double start, float elevation)
            {
                At(start, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, sunElevation));
                At(start + 0.1, c => HoverPaused(c, Lat, Lon, 15000));
                At(start + 0.15, c => c.Camera.SetOrbit(SunBearing(c) + 180f, elevation, 70f));
                double s = start + 3.5;
                // The shader-term isolations (baked horizon, detail normals, photometry, shadow fill, unresolved relief) were measured with
                // temporary hooks (S6 T9 report); what stays is the near/far split, which needs none.
                (string name, bool patchesOff)[] cases = { ("0_base", false), ("a_far_only", true), ("0_settled", false) };
                foreach ((string label, bool patchesOff) in cases)
                {
                    At(s - 0.6, c => PatchesDrawn(!patchesOff));
                    At(s, c => { LogExposure($"{prefix}_{label}"); Capture(c, $"{prefix}_{label}"); });
                    s += 1.5;
                }

                At(s - 0.6, c => PatchesDrawn(true));
                t = s;
            }

            Series("m1", -1.0, 0.2, 14f);
            Series("p2", 2.0, t + 0.2, 14f);
            Series("p2down", 2.0, t + 0.2, 40f);
            // (e) the exposure held fixed at the 11° landing's value: the bands' shapes do not move with the meter.
            double e = t + 0.2;
            At(e, c => MoonStart.SetSunElevation(c.Container, Lat, Lon, -1.0));
            At(e + 0.1, c => HoverPaused(c, Lat, Lon, 15000));
            At(e + 0.15, c => c.Camera.SetOrbit(SunBearing(c) + 180f, 14f, 70f));
            At(e + 0.2, c => FixExposure(c, 13.0));
            At(e + 3.5, c => { LogExposure("m1_e_fixed_ev13"); Capture(c, "m1_e_fixed_ev13"); });
            At(e + 3.6, c => FixExposure(c, 11.0));
            At(e + 4.5, c => { LogExposure("m1_e_fixed_ev11"); Capture(c, "m1_e_fixed_ev11"); });
            At(e + 4.6, c =>
            {
                UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= HoldExposure;
                s_fixedSky = null;
            });
        }

        /// <summary>Dev diagnosis only: holds the camera's exposure at <paramref name="ev"/> each frame (overrides the operator after it ran).</summary>
        static void FixExposure(Context c, double ev)
        {
            var sky = c.Container.Resolve<Spatium.Services.Rendering.ISkyRenderer>();
            s_fixedExposure = ev;
            s_fixedSky = sky;
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= HoldExposure;
            UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += HoldExposure;
        }

        static double s_fixedExposure;
        static Spatium.Services.Rendering.ISkyRenderer s_fixedSky;

        static void HoldExposure(UnityEngine.Rendering.ScriptableRenderContext context, List<Camera> cameras) => s_fixedSky?.SetExposure((float)s_fixedExposure);

        static void PatchesDrawn(bool on)
        {
            foreach (Spatium.Gameplay.Terrain.TerrainPatchView patch in UnityEngine.Object.FindObjectsByType<Spatium.Gameplay.Terrain.TerrainPatchView>(FindObjectsSortMode.None))
            {
                foreach (Renderer renderer in patch.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.forceRenderingOff = !on;
                }
            }
        }

        static void LogCloud(string what)
        {
            foreach (Spatium.Gameplay.Sites.LaunchCloudView cloud in UnityEngine.Object.FindObjectsByType<Spatium.Gameplay.Sites.LaunchCloudView>(FindObjectsSortMode.None))
            {
                var text = new System.Text.StringBuilder($"PlayCapture: cloud ({what}) lobes {cloud.LobeCount}");
                foreach (ParticleSystem system in cloud.GetComponentsInChildren<ParticleSystem>())
                {
                    var one = new ParticleSystem.Particle[1];
                    int n = system.GetParticles(one);
                    text.Append($"; {system.name} {system.particleCount} rate {system.emission.rateOverTime.constant:F1}");
                    if (n > 0)
                    {
                        text.Append($" first at {one[0].position} size {one[0].GetCurrentSize(system):F0}");
                    }
                }

                Debug.Log(text.ToString());
            }
        }

        static void LogExposure(string what)
        {
            string ev = "?";
            foreach (UnityEngine.Rendering.Volume volume in UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
            {
                if (volume.HasInstantiatedProfile() && volume.profile.TryGet(out UnityEngine.Rendering.HighDefinition.Exposure exposure))
                {
                    ev = exposure.fixedExposure.value.ToString("F2");
                }
            }

            Debug.Log($"PlayCapture: exposure ({what}) EV {ev}");
        }
    }
}

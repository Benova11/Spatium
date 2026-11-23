using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Cockpit;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The cockpit's look captures (Sprint 5 T6; return UX §11.5): <c>cockpit_pad</c> — LV-9 on its pad, the commander's view in
    /// DAY / DIM / NIGHT, the forward windows, then ignition and lift-off (the vibration); <c>cockpit_orbit</c> — the LV-9 upper
    /// stack in its parking orbit (<see cref="ParkingOrbitStartCommand"/>): the panel, Earth through the windows, the zoom;
    /// <c>cockpit_moon</c> — the lander stack in a 100 km lunar orbit (the <c>moon_orbit</c> set-up, <see cref="MoonStart"/>), the
    /// head turned round to find the Moon in the windows. The HUD's minimal overlay is composited as the player sees it.
    /// </summary>
    static partial class PlayCapture
    {
        static void Cockpit(Context c)
        {
            bool selected = c.Container.Resolve<ICameraModeCommands>().Select(CameraMode.Cockpit);
            ICockpitSeat seat = c.Container.Resolve<ICockpitSeat>();
            Debug.Log($"PlayCapture: cockpit selected={selected} seat={seat.Available} part={seat.PartId}");
        }

        static void Head(Context c, float yaw, float pitch, float fieldOfView = 70f) =>
            c.Container.Resolve<ICockpitLookCommands>().SetHead(yaw, pitch, fieldOfView);

        static void Lighting(Context c, PanelLightMode mode) => c.Container.Resolve<IPanelLightingCommands>().Set(mode);

        /// <summary>Dev check: writes the displays' RenderTextures and logs the display quads' emission and the scene exposure.</summary>
        static void DumpDisplays(Context c)
        {
            var interior = c.Container.Resolve<ICockpitInterior>();
            if (!interior.Shown)
            {
                Debug.Log("PlayCapture: displays not shown");
                return;
            }

            var block = new MaterialPropertyBlock();
            foreach (Renderer renderer in interior.View.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.name.StartsWith("Display", StringComparison.Ordinal))
                {
                    continue;
                }

                renderer.GetPropertyBlock(block);
                var texture = renderer.sharedMaterial.GetTexture("_EmissiveColorMap") as RenderTexture;
                Debug.Log($"PlayCapture: {renderer.name}: emissive {block.GetColor("_EmissiveColor")} weight {block.GetFloat("_EmissiveExposureWeight")} " +
                          $"material weight {renderer.sharedMaterial.GetFloat("_EmissiveExposureWeight")} map {(texture != null ? texture.name + " " + texture.width + "x" + texture.height + " srgb " + texture.sRGB : "none")}");
                if (texture == null)
                {
                    continue;
                }

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = texture;
                var read = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                read.Apply();
                RenderTexture.active = previous;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(c.OutDir, "rt_" + texture.name + ".png"), read.EncodeToPNG());
                UnityEngine.Object.Destroy(read);
            }
        }

        /// <summary>
        /// Dev only: moves the active vehicle to the sunlit side of its circular Earth orbit (the sub-vehicle point
        /// <paramref name="fromNoonDegrees"/> from local noon, towards the morning) and turns it so the commander's eye looks
        /// <paramref name="belowHorizonDegrees"/> below the horizon along the track — the forward window then holds the sunlit Earth.
        /// </summary>
        static void SunlitEarthView(Context c, double fromNoonDegrees, double belowHorizonDegrees)
        {
            var universe = c.Container.Resolve<Spatium.Core.Simulation.UniverseState>();
            if (!universe.TryGetVehicle(universe.ActiveVehicleId, out Spatium.Core.Vehicles.VehicleState vehicle))
            {
                throw new InvalidOperationException("PlayCapture: no active vehicle to place for the sunlit Earth view.");
            }

            var catalog = c.Container.Resolve<IBodyCatalog>();
            var ephemeris = c.Container.Resolve<Spatium.Core.Bodies.IEphemeris>();
            Spatium.Core.Math.Vector3d toSun = ephemeris.StateRelativeTo(catalog.Root, ParkingOrbitStart.Earth, universe.Time).Position.Normalized;
            double r = vehicle.Position.Magnitude;
            Spatium.Core.Math.Vector3d normal = Spatium.Core.Math.Vector3d.Cross(vehicle.Position, vehicle.Velocity).Normalized;
            Spatium.Core.Math.Vector3d noon = (toSun - normal * Spatium.Core.Math.Vector3d.Dot(toSun, normal)).Normalized;
            Spatium.Core.Math.Vector3d along = Spatium.Core.Math.Vector3d.Cross(normal, noon);
            double a = -fromNoonDegrees * Spatium.Core.Math.MathD.DegreesToRadians;
            Spatium.Core.Math.Vector3d radial = noon * System.Math.Cos(a) + along * System.Math.Sin(a);
            Spatium.Core.Math.Vector3d track = Spatium.Core.Math.Vector3d.Cross(normal, radial);
            double mu = catalog.Get(ParkingOrbitStart.Earth).GravitationalParameter;
            ParkingOrbitStart.SetState(c.Container, vehicle, ParkingOrbitStart.Earth, radial * r, track * System.Math.Sqrt(mu / r));

            // The eye's forward is the vehicle's top (+Y, the crew side) tipped by the seat; turn the vehicle so it looks down the track.
            double dip = belowHorizonDegrees * Spatium.Core.Math.MathD.DegreesToRadians;
            Spatium.Core.Math.Vector3d look = (track * System.Math.Cos(dip) - radial * System.Math.Sin(dip)).Normalized;
            Spatium.Core.Math.Vector3d nose = radial * System.Math.Cos(dip) + track * System.Math.Sin(dip);
            Spatium.Core.Math.QuaternionD attitude = Spatium.Core.Math.QuaternionD.LookRotation(nose, look);
            vehicle.Attitude = attitude;
            vehicle.PreviousAttitude = attitude;
            Debug.Log($"PlayCapture: sunlit Earth view: {fromNoonDegrees:F0} deg from noon, eye {belowHorizonDegrees:F0} deg below the horizon.");
        }

        /// <summary>Holds three captures (DAY, DIM, NIGHT) and writes them side by side, each at a third of the width.</summary>
        static readonly Color32[][] s_modes = new Color32[3][];

        static void GrabMode(Context c, int index)
        {
            Color32[] pixels = Read(c.Target);
            if (c.UiTarget != null)
            {
                Composite(pixels, Read(c.UiTarget));
            }

            s_modes[index] = pixels;
            Debug.Log($"PlayCapture: lighting mode {(PanelLightMode)index} grabbed.");
        }

        static void WriteModes(Context c, string name)
        {
            int w = Width / 3, h = Height / 3;
            var texture = new Texture2D(w * 3, h, TextureFormat.RGBA32, false);
            var row = new Color32[w * 3 * h];
            for (int m = 0; m < 3; m++)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        row[y * w * 3 + m * w + x] = s_modes[m][(y * 3 + 1) * Width + x * 3 + 1];
                    }
                }
            }

            texture.SetPixels32(row);
            texture.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(c.OutDir, name + ".png"), texture.EncodeToPNG());
            UnityEngine.Object.Destroy(texture);
            Debug.Log($"PlayCapture: wrote {name} (DAY | DIM | NIGHT).");
        }

        /// <summary>DAY, DIM and NIGHT one after the other (each given time for the exposure to settle), written side by side.</summary>
        static void LightingTriptych(List<Step> steps, double at, string name)
        {
            for (int m = 0; m < 3; m++)
            {
                int mode = m;
                steps.Add(new Step { At = at + m * 3.0, Do = c => Lighting(c, (PanelLightMode)mode) });
                steps.Add(new Step { At = at + m * 3.0 + 2.8, Do = c => GrabMode(c, mode) });
            }

            steps.Add(new Step { At = at + 9.0, Do = c => { WriteModes(c, name); Lighting(c, PanelLightMode.Day); } });
        }

        static bool BuildCockpit(string name, List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            void Shot(double t, string shot) => At(t, c => Capture(c, shot));

            switch (name)
            {
                case "cockpit_pad":
                    At(0.1, c => FlyStock(c, "lv9"));
                    At(0.6, Cockpit);
                    Shot(3.0, "01_panel_day");
                    At(3.05, c => Head(c, 4f, 18f));
                    Shot(3.4, "02_commander_window");
                    At(3.45, c => Head(c, 70f, -10f, 85f));
                    Shot(3.8, "03_pilot_side_wide");
                    At(3.85, c => Head(c, 0f, 0f));
                    LightingTriptych(steps, 4.0, "04_day_dim_night");
                    At(14.0, c => c.Autopilot.EngageAscent());
                    Shot(19.0, "05_ignition");
                    Shot(24.0, "06_liftoff");
                    Shot(34.0, "07_climb");
                    return true;
                case "cockpit_orbit":
                    At(0.1, c => FlyRequest(c, ParkingOrbitStart.Request(c.Container)));
                    At(0.5, c => c.Flight.SetHoldMode(AttitudeMode.Free));
                    At(0.55, c => SunlitEarthView(c, 35.0, 38.0));
                    At(0.6, Cockpit);
                    Shot(3.0, "01_sunlit_earth_in_window");
                    At(3.02, DumpDisplays);
                    At(3.05, c => Head(c, 4f, 18f));
                    Shot(3.4, "02_commander_window");
                    At(3.45, c => Head(c, 4f, 18f, 40f));
                    Shot(3.8, "03_window_zoomed");
                    At(3.85, c => Head(c, 0f, 0f));
                    LightingTriptych(steps, 4.0, "04_day_dim_night");
                    At(13.5, c => SunlitEarthView(c, 160.0, 38.0));
                    Shot(16.0, "05_night_side_panel");
                    LightingTriptych(steps, 16.5, "06_day_dim_night_in_shadow");
                    // The Sun through the windows (T10 look pass): three attitudes along the orbit, the head turned to the panel.
                    (double fromNoon, double dip, float yaw, float pitch)[] sunIn = { (-50.0, 25.0, -20f, 5f), (-95.0, 12.0, 20f, 10f), (75.0, 15.0, -35f, 0f) };
                    for (int i = 0; i < sunIn.Length; i++)
                    {
                        (double fromNoon, double dip, float yaw, float pitch) = sunIn[i];
                        double t = 26.0 + 2.6 * i;
                        At(t, c => SunlitEarthView(c, fromNoon, dip));
                        At(t + 0.05, c => Head(c, yaw, pitch));
                        Shot(t + 2.4, $"0{7 + i}_sun_in_{(char)('a' + i)}");
                    }

                    return true;
                case "cockpit_moon":
                    CockpitMoon(steps);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The lander stack in a 100 km lunar orbit at morning (the <c>moon_orbit</c> set-up, its terrain awaited first).</summary>
        static void CockpitMoon(List<Step> steps)
        {
            const double Lat = MoonStart.SiteLatitudeDegrees;
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            void Shot(double t, string shot) => At(t, c => Capture(c, shot));

            At(0.02, c => Get<Spatium.Gameplay.Bodies.ITerrainLoader>(c).Request(new BodyId("moon")));
            At(0.05, c =>
            {
                double started = Time.realtimeSinceStartupAsDouble;
                s_holdAt = 0.05;
                s_hold = ctx => !Get<Spatium.Core.Terrain.IHeightFieldSource>(ctx).TryGet(new BodyId("moon"), out _)
                                && Time.realtimeSinceStartupAsDouble - started < 60.0;
            });
            At(0.3, c => MoonStart.Orbit(c.Container, Lat, MoonStart.MorningLongitude(c.Container, 20.0), 100000));
            At(0.4, c => c.Flight.SetHoldMode(AttitudeMode.Free));
            At(0.6, Cockpit);
            Shot(2.0, "01_panel");
            float[,] looks = { { -12f, 16f }, { 38f, 14f }, { -90f, 0f }, { 90f, 0f }, { 0f, -55f }, { -60f, 60f } };
            for (int i = 0; i < looks.GetLength(0); i++)
            {
                float yaw = looks[i, 0], pitch = looks[i, 1];
                At(2.05 + i * 0.5, c => Head(c, yaw, pitch));
                Shot(2.4 + i * 0.5, $"0{i + 2}_look_{yaw:+0;-0}_{pitch:+0;-0}");
            }
        }
    }
}

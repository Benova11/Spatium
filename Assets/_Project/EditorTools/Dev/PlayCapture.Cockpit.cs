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

        static bool BuildCockpit(string name, List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            void Shot(double t, string shot) => At(t, c => Capture(c, shot));

            switch (name)
            {
                case "cockpit_pad":
                    At(0.1, c => FlyStock(c, "lv9"));
                    At(0.6, Cockpit);
                    Shot(2.0, "01_panel_day");
                    At(2.05, c => Head(c, -12f, 16f));
                    Shot(2.4, "02_commander_window");
                    At(2.45, c => Head(c, 0f, 0f));
                    At(2.5, c => Lighting(c, PanelLightMode.Dim));
                    Shot(2.8, "03_panel_dim");
                    At(2.85, c => Lighting(c, PanelLightMode.Night));
                    Shot(3.2, "04_panel_night");
                    At(3.25, c => Lighting(c, PanelLightMode.Day));
                    At(3.3, c => Head(c, 75f, -10f, 85f));
                    Shot(3.6, "05_pilot_side_wide");
                    At(3.65, c => Head(c, 0f, 0f));
                    At(4.0, c => c.Autopilot.EngageAscent());
                    Shot(9.0, "06_ignition");
                    Shot(14.0, "07_liftoff");
                    Shot(24.0, "08_climb");
                    return true;
                case "cockpit_orbit":
                    At(0.1, c => FlyRequest(c, ParkingOrbitStart.Request(c.Container)));
                    At(0.5, c => c.Flight.SetHoldMode(AttitudeMode.Free));
                    At(0.6, Cockpit);
                    Shot(1.5, "01_panel");
                    At(1.55, c => Head(c, -12f, 16f));
                    Shot(1.9, "02_commander_window");
                    At(1.95, c => Head(c, 38f, 14f));
                    Shot(2.3, "03_pilot_window");
                    At(2.35, c => Head(c, -12f, 16f, 40f));
                    Shot(2.7, "04_window_zoomed");
                    At(2.75, c => { Head(c, 0f, 0f); Lighting(c, PanelLightMode.Night); });
                    Shot(3.1, "05_panel_night");
                    At(3.15, c => Lighting(c, PanelLightMode.Day));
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

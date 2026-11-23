using System;
using System.Collections.Generic;
using Spatium.Core.Planning;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// The opening's look (Sprint 6 T2): LV-9 on the 9 m pad, lift-off and the climb to 20 km. <c>launch_look</c> warps to the stock
    /// Moon mission's launch window first (Core's <see cref="ILunarLaunchPlanner"/>, as <c>mission_round_trip</c> does: lift-off
    /// 2031-03-26 01:15 UTC, after dark at the pad), <c>launch_look_day</c> flies at the session's start (morning). Shots from the
    /// flight camera's orbit and from fixed ground cameras (the beach south-east of the pad, the mood frame's view); the HUD hidden;
    /// frame costs on the floodlit pad, at ignition and at max-Q.
    /// </summary>
    static partial class PlayCapture
    {
        static bool BuildLaunch(string name, List<Step> steps)
        {
            bool night;
            switch (name)
            {
                case "launch_look":
                    night = true;
                    break;
                case "launch_look_day":
                    night = false;
                    break;
                case "title_vista":
                    TitleVista(steps);
                    return true;
                default:
                    return false;
            }

            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            void Shot(double t, string shot) => At(t, c => Capture(c, shot));
            void FrameCost(List<Step> list, double at, string what)
            {
                double started = 0;
                int frames = 0;
                list.Add(new Step { At = at - 0.5, Do = c => { started = Time.realtimeSinceStartupAsDouble; frames = Time.frameCount; } });
                list.Add(new Step
                {
                    At = at,
                    Do = c => Debug.Log($"PlayCapture: frame cost ({what}): {(Time.realtimeSinceStartupAsDouble - started) * 1000.0 / Math.Max(1, Time.frameCount - frames):F1} ms " +
                                        $"over {Time.frameCount - frames} frames"),
                });
            }

            void Beach(double t, float fieldOfView, float lookHeight) => At(t, c => SiteCamera(c, new Vector3(822f, -3.0f, -620f), new Vector3(0f, lookHeight, 0f), fieldOfView));

            At(0.1, c => FlyStock(c, "lv9"));
            At(0.5, HideHud);
            if (night)
            {
                At(0.6, c =>
                {
                    var site = c.Container.Resolve<Spatium.Core.Bodies.ILaunchSite>();
                    var tried = new List<LaunchCandidate>();
                    if (!c.Container.Resolve<ILunarLaunchPlanner>().Plan(site, MoonSite, c.Universe.Time, tried, out s_window, out s_sunAim, out _))
                    {
                        throw new InvalidOperationException("PlayCapture: launch_look found no launch window.");
                    }

                    Debug.Log($"PlayCapture: launch_look window lift-off {s_window.LaunchTime:F0} s ({(s_window.LaunchTime - c.Universe.Time) / 86400:F3} d after the start)");
                    // Hold the scenario's time while the clock warps to 40 s before the window.
                    s_holdAt = 0.6;
                    s_hold = ctx => !WarpToward(ctx, s_window.LaunchTime - 40.0);
                });
            }

            // The pad before ignition.
            At(0.8, c => c.Camera.SetOrbit(125f, 6f, 520f));
            Shot(1.6, "01_pad_wide");
            At(1.65, c => c.Camera.SetOrbit(100f, -32f, 120f));
            Shot(2.2, "02_pad_base");
            Beach(2.25, 26f, 95f);
            Shot(2.8, "03_pad_from_beach");
            At(2.85, EndDevView);
            At(2.9, c => c.Camera.SetOrbit(30f, 2f, 1400f));
            Shot(3.4, "04_site_from_afar");
            At(3.45, c => c.Camera.SetOrbit(215f, 32f, 2600f));
            Shot(3.9, "05_site_aerial");
            At(3.95, c => c.Camera.SetOrbit(125f, 6f, 520f));
            FrameCost(steps, 4.8, night ? "night pad, floodlit" : "day pad");

            // Ignition, lift-off, the tower cleared.
            At(4.9, c => c.Autopilot.EngageAscent());
            Shot(6.5, "06_ignition");
            Beach(6.6, 26f, 80f);
            Shot(7.4, "07_ignition_from_beach");
            At(7.45, EndDevView);
            FrameCost(steps, 9.9, night ? "night ignition, 34 plumes" : "day ignition, 34 plumes");
            Shot(10.0, "08_liftoff");
            Beach(10.05, 26f, 110f);
            Shot(11.5, "09_liftoff_from_beach");
            At(11.55, EndDevView);
            At(11.6, c => c.Camera.SetOrbit(160f, 6f, 260f));
            Shot(16.0, "10_tower_clear");
            Beach(16.05, 34f, 260f);
            Shot(19.0, "11_climb_from_beach");
            At(19.05, EndDevView);
            At(19.1, c => c.Camera.SetOrbit(150f, 14f, 420f));
            Shot(24.0, "12_climb_1km");

            // The climb at 4x: mission time ≈ 4 × (t − 26) + T(26).
            At(26.0, c => c.Warp.SetRate(4));
            At(26.1, c => c.Camera.SetOrbit(150f, 22f, 600f));
            Shot(30.0, "13_climb_3km");
            Shot(34.0, "14_climb_7km");
            FrameCost(steps, 38.9, "ascent max-Q");
            Shot(39.0, "15_max_q");
            At(39.1, c => c.Camera.SetOrbit(150f, 35f, 900f));
            Shot(43.0, "16_climb_18km");
            Beach(43.05, 50f, 9000f);
            Shot(44.0, "17_climb_from_beach_late");
            At(44.05, EndDevView);
            return true;
        }

        /// <summary>
        /// The entry screen's backdrop candidate (S6 T2 item 6): the capsule in a 200 km orbit just past the dawn terminator, the Sun rising
        /// over the Earth's limb, the vehicle small in the frame; a slow drift round it (three moments, the HUD hidden). The framing is the
        /// flight camera's orbit (azimuth from the track, elevation, distance) — the numbers an entry-screen backdrop would replay.
        /// </summary>
        static void TitleVista(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            At(0.1, c => FlyRequest(c, CapsuleRequest(c.Container, true)));
            At(0.5, HideHud);
            At(0.6, c =>
            {
                ParkingOrbitStart.PlaceInOrbit(c.Container, ParkingOrbitStart.ParkingAltitude, 0.0, 0.0);
                c.Flight.SetHoldMode(Spatium.Core.Flight.AttitudeMode.Free);
                SunlitEarthView(c, -86.0, 10.0);
            });
            (float azimuth, float elevation, float distance)[] frames = { (200f, 8f, 70f), (210f, 6f, 85f), (222f, 4f, 100f) };
            for (int i = 0; i < frames.Length; i++)
            {
                (float az, float el, float di) = frames[i];
                int k = i + 1;
                At(1.0 + 2.5 * i, c => c.Camera.SetOrbit(az, el, di));
                At(3.0 + 2.5 * i, c => Capture(c, $"0{k}_title_vista"));
            }
        }

        /// <summary>A fixed ground camera at <paramref name="siteLocal"/> (the launch site's axes: x east, y up, z north; m from the site's
        /// point) looking at <paramref name="lookAt"/> in the same axes.</summary>
        static void SiteCamera(Context context, Vector3 siteLocal, Vector3 lookAt, float fieldOfView)
        {
            Transform site = Get<Spatium.Gameplay.Sites.LaunchSiteView>(context).transform;
            DevView(context, site.TransformPoint(siteLocal), site.TransformPoint(lookAt), fieldOfView);
        }
    }
}

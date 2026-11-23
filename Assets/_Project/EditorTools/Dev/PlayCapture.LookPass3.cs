using System;
using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Sea;
using Spatium.Gameplay.Sites;
using UnityEngine;
using VContainer;

namespace Spatium.EditorTools.Dev
{
    /// <summary>
    /// Look pass 3 (S6 T10) captures:
    /// <list type="bullet">
    /// <item><c>seam_look</c>: the land round the launch site seen from 2–100 km, looking at the site from the south-west 35° down, the
    /// clock held (morning). At 5, 10, 18 and 40 km three isolations: (a) the sky planet alone, (b) with the near ocean surface, (c) with the
    /// site (its ground patch and facilities) — the whole. Probes log the captured colour at known ground points (inland outside the
    /// patch, inland inside it, the sea inside and outside) so the layers can be compared by number.</item>
    /// <item><c>coast_look</c>: three coastlines away from the site (Cádiz, Sydney, San Francisco), the Sun 35° up, from 200 km and 10 km.</item>
    /// </list>
    /// </summary>
    static partial class PlayCapture
    {
        static readonly BodyId Earth3 = new BodyId("earth");
        static readonly BodyId Sun3 = new BodyId("sun");

        static bool BuildLookPass3(string name, List<Step> steps)
        {
            switch (name)
            {
                case "seam_look":
                    SeamLook(steps);
                    return true;
                case "coast_look":
                    CoastLook(steps);
                    return true;
                default:
                    return false;
            }
        }

        // Probe points in the site's axes (x east, z north; m): inland outside the 23 km patch, inland inside it, the sea inside and outside.
        static readonly (string name, Vector3 site)[] SeamProbes =
        {
            ("land_out_30km_w", new Vector3(-30000f, 0f, 0f)),
            ("land_out_14km_w", new Vector3(-14000f, 0f, 0f)),
            ("land_out_14km_n", new Vector3(-2000f, 0f, 14000f)),
            ("land_in_5km_w", new Vector3(-5000f, 0f, 0f)),
            ("land_in_9km_w", new Vector3(-9000f, 0f, 0f)),
            ("sea_in_6km_e", new Vector3(6000f, 0f, 0f)),
            ("sea_out_20km_e", new Vector3(20000f, 0f, 0f)),
        };

        static void SeamLook(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            At(0.5, HideHud);
            double t = 1.0;
            double[] altitudes = { 2000, 5000, 10000, 18000, 40000, 100000 };
            foreach (double altitude in altitudes)
            {
                double a = altitude;
                bool isolate = altitude >= 5000 && altitude <= 40000;
                string label = $"{altitude / 1000:F0}km";
                At(t, c => HoldOverSite(c, a, 35.0, 225.0));
                At(t + 0.1, c => LookAtSite(c, a, 35.0, 225.0, 55f));
                double s = t + 2.5;
                if (isolate)
                {
                    At(s - 0.5, c => { OceanRendering(false); SiteRendering(false); });
                    At(s, c => ProbeShot(c, $"{label}_a_sky_only"));
                    s += 1.2;
                    At(s - 0.5, c => { OceanRendering(true); SiteRendering(false); });
                    At(s, c => ProbeShot(c, $"{label}_b_sky_ocean"));
                    s += 1.2;
                }

                At(s - 0.5, c => { OceanRendering(true); SiteRendering(true); });
                At(s, c => ProbeShot(c, $"{label}_c_all"));
                t = s + 0.5;
            }

            At(t, EndDevView);
        }

        static void CoastLook(List<Step> steps)
        {
            void At(double t, Action<Context> action) => steps.Add(new Step { At = t, Do = action });
            At(0.5, HideHud);
            // A point just inland of each coast and the bearing the camera looks along (from the sea side toward the land is not needed:
            // looking along the coast shows both). Latitude, longitude (degrees), the look's bearing (degrees from north).
            (string name, double lat, double lon, double bearing)[] coasts =
            {
                ("cadiz", 36.45, -6.15, 160.0),
                ("sydney", -33.85, 151.20, 20.0),
                ("sanfrancisco", 37.70, -122.45, 330.0),
            };
            double t = 1.0;
            foreach ((string name, double lat, double lon, double bearing) in coasts)
            {
                string n = name;
                double la = lat, lo = lon, b = bearing;
                At(t, c => SetEarthSunElevation(c, la, lo, 35.0));
                foreach ((double altitude, double down) in new[] { (200000.0, 50.0), (10000.0, 30.0) })
                {
                    double a = altitude, d = down;
                    At(t + 0.05, c => HoldOverEarth(c, la, lo, a, d, b + 180.0));
                    At(t + 0.15, c => LookAtEarthPoint(c, la, lo, 55f));
                    At(t + 2.6, c => { LogExposure($"{n} {a / 1000:F0}km"); Capture(c, $"{n}_{a / 1000:F0}km"); });
                    At(t + 2.7, c => { OceanRendering(false); });
                    At(t + 3.6, c => Capture(c, $"{n}_{a / 1000:F0}km_no_ocean"));
                    At(t + 3.7, c => { OceanRendering(true); });
                    t += 4.0;
                }
            }

            At(t, EndDevView);
        }

        /// <summary>The vehicle held (clock paused) <paramref name="altitude"/> m up, placed so the site lies <paramref name="downDegrees"/>
        /// below its horizon on the bearing <paramref name="fromBearing"/> + 180° (i.e. it stands off toward <paramref name="fromBearing"/>).</summary>
        static void HoldOverSite(Context c, double altitude, double downDegrees, double fromBearing)
        {
            GeodeticCoordinate here = c.Container.Resolve<ILaunchSite>().Location;
            HoldOverEarth(c, here.Latitude * MathD.RadiansToDegrees, here.Longitude * MathD.RadiansToDegrees, altitude, downDegrees, fromBearing);
        }

        /// <summary>The vehicle held (clock paused) <paramref name="altitude"/> m up, standing off from the place toward <paramref name="fromBearing"/>
        /// so that the place is <paramref name="downDegrees"/> below the horizontal (flat-Earth offset: fine for a view).</summary>
        static void HoldOverEarth(Context c, double latDeg, double lonDeg, double altitude, double downDegrees, double fromBearing)
        {
            var universe = c.Container.Resolve<UniverseState>();
            universe.TryGetVehicle(universe.ActiveVehicleId, out VehicleState vehicle);
            var frames = c.Container.Resolve<IBodyFrames>();
            double radius = c.Container.Resolve<IBodyCatalog>().Get(Earth3).Radius;
            double off = altitude / System.Math.Tan(downDegrees * MathD.DegreesToRadians);
            double b = fromBearing * MathD.DegreesToRadians;
            double lat = latDeg * MathD.DegreesToRadians + off * System.Math.Cos(b) / radius;
            double lon = lonDeg * MathD.DegreesToRadians + off * System.Math.Sin(b) / (radius * System.Math.Cos(latDeg * MathD.DegreesToRadians));
            double time = universe.Time;
            var where = new GeodeticCoordinate(lat, MathD.WrapPi(lon), altitude);
            Vector3d position = frames.SurfacePosition(Earth3, where, time);
            if (c.Container.Resolve<ISimulationClockControl>().RequestedWarpRate > 0)
            {
                c.Warp.TogglePause();
            }

            ParkingOrbitStart.SetState(c.Container, vehicle, Earth3, position, frames.RotationVelocityAt(Earth3, position));
            QuaternionD local = frames.LocalFrameToInertial(Earth3, where, time);
            vehicle.Attitude = local;
            vehicle.PreviousAttitude = local;
            Debug.Log($"PlayCapture: held {altitude / 1000:F1} km up at ({lat * MathD.RadiansToDegrees:F3}, {lon * MathD.RadiansToDegrees:F3}), {off / 1000:F1} km off the target.");
        }

        static void LookAtSite(Context c, double altitude, double downDegrees, double fromBearing, float fieldOfView)
        {
            Transform site = Get<LaunchSiteView>(c).transform;
            Vector3 target = site.position;
            var origin = c.Container.Resolve<Spatium.Gameplay.Space.IFloatingOrigin>();
            // A few tens of metres off the vehicle toward the target (the camera must not sit inside it).
            DevView(c, target.normalized * 60f, target, fieldOfView);
            Debug.Log($"PlayCapture: site at scene {target} ({target.magnitude / 1000f:F1} km), origin body {origin.Body}");
        }

        static void LookAtEarthPoint(Context c, double latDeg, double lonDeg, float fieldOfView)
        {
            var frames = c.Container.Resolve<IBodyFrames>();
            var origin = c.Container.Resolve<Spatium.Gameplay.Space.IFloatingOrigin>();
            double time = c.Container.Resolve<UniverseState>().Time;
            Vector3d p = frames.SurfacePosition(Earth3, new GeodeticCoordinate(latDeg * MathD.DegreesToRadians, lonDeg * MathD.DegreesToRadians, 0.0), time);
            Vector3 target = origin.ToScene(Earth3, p);
            DevView(c, target.normalized * 60f, target, fieldOfView);
        }

        /// <summary>Moves the clock to the next time the Sun stands <paramref name="elevationDegrees"/> up at the place, rising.</summary>
        static void SetEarthSunElevation(Context c, double latDeg, double lonDeg, double elevationDegrees)
        {
            var state = c.Container.Resolve<UniverseState>();
            var frames = c.Container.Resolve<IBodyFrames>();
            var ephemeris = c.Container.Resolve<IEphemeris>();
            var where = new GeodeticCoordinate(latDeg * MathD.DegreesToRadians, lonDeg * MathD.DegreesToRadians, 0);
            double Elevation(double time)
            {
                Vector3d place = frames.SurfacePosition(Earth3, where, time);
                Vector3d toSun = (ephemeris.StateRelativeTo(Sun3, Earth3, time).Position - place).Normalized;
                return System.Math.Asin(MathD.Clamp(Vector3d.Dot(toSun, place.Normalized), -1, 1)) * MathD.RadiansToDegrees;
            }

            double from = state.Time, step = 600.0, previous = Elevation(from);
            for (double t = from + step; t < from + 2.0 * 86400.0; t += step)
            {
                double now = Elevation(t);
                if (previous < elevationDegrees && now >= elevationDegrees)
                {
                    state.Restore(t, 0, 0);
                    Debug.Log($"PlayCapture: clock moved to t={t:F0}: Sun {now:F1}° up at ({latDeg:F2}, {lonDeg:F2}).");
                    return;
                }

                previous = now;
            }
        }

        /// <summary>Dev diagnosis only: the launch site (ground patch and facilities) drawn or not.</summary>
        static void SiteRendering(bool on)
        {
            foreach (LaunchSiteView site in UnityEngine.Object.FindObjectsByType<LaunchSiteView>(FindObjectsSortMode.None))
            {
                foreach (Renderer renderer in site.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.forceRenderingOff = !on;
                }
            }
        }

        /// <summary>Captures, then logs the captured colour (sRGB 0–255, a 5×5 mean) at the seam probes' screen positions.</summary>
        static void ProbeShot(Context c, string name)
        {
            LogExposure(name);
            Capture(c, name);
            if (s_devCamera == null)
            {
                return;
            }

            Color32[] pixels = Read(c.Target);
            Transform site = Get<LaunchSiteView>(c).transform;
            var text = new System.Text.StringBuilder($"PlayCapture: probes {name}:");
            foreach ((string probe, Vector3 local) in SeamProbes)
            {
                Vector3 screen = s_devCamera.WorldToViewportPoint(site.TransformPoint(local));
                if (screen.z <= 0f || screen.x < 0.01f || screen.x > 0.99f || screen.y < 0.01f || screen.y > 0.99f)
                {
                    text.Append($" {probe}=off");
                    continue;
                }

                int px = Mathf.RoundToInt(screen.x * (Width - 1)), py = Mathf.RoundToInt(screen.y * (Height - 1));
                float r = 0, g = 0, b = 0;
                int n = 0;
                for (int dy = -2; dy <= 2; dy++)
                {
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int x = Mathf.Clamp(px + dx, 0, Width - 1), y = Mathf.Clamp(py + dy, 0, Height - 1);
                        Color32 p = pixels[y * Width + x];
                        r += p.r; g += p.g; b += p.b; n++;
                    }
                }

                text.Append($" {probe}@({px},{Height - 1 - py})=({r / n:F0},{g / n:F0},{b / n:F0})");
            }

            Debug.Log(text.ToString());
        }
    }
}

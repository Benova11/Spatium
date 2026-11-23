using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The reference <see cref="ILunarLaunchPlanner"/> (Sprint 4 T8's rule, S5 T8: one home): the Sun at its aim over the site fixes the landing;
    /// up to ten launch windows (the Core rule, <see cref="ILaunchWindowCalculator"/>) from 5.5 days before it are each refined three times by
    /// the closest pass of a TLI from the idealised parking orbit they give (circular, the window's plane, inserted as the ascent flies),
    /// then solved for the free return; the window whose landing — the aim clamped to the allowed stay after the arrival — comes nearest the
    /// aim wins. The search stops at the first arrival after the aim. The aim is the Sun's crossing behind the approach (S6 T11,
    /// <see cref="ISitePassPlanner.SunCrossing"/>): morning for the free return's retrograde lunar orbit.
    /// </summary>
    public sealed class LunarLaunchPlanner : ILunarLaunchPlanner
    {
        const double Day = 86400.0, SearchFrom = 3.5 * Day, WindowsBefore = 5.5 * Day;

        /// <summary>The lunar transit a window is first sought for (Earth to the Moon, ~3 d), s; the pad's WINDOW row uses it too.</summary>
        public const double TransitGuess = 72 * 3600.0;
        const int Windows = 10, Refinements = 3;

        readonly ILaunchWindowCalculator _windows;
        readonly IFreeReturnPlanner _freeReturn;
        readonly ISitePassPlanner _sites;
        readonly IBodyFrames _frames;
        readonly IBodyCatalog _bodies;
        readonly OutboundPlanningSettings _settings;

        public LunarLaunchPlanner(ILaunchWindowCalculator windows, IFreeReturnPlanner freeReturn, ISitePassPlanner sites, IBodyFrames frames, IBodyCatalog bodies,
            OutboundPlanningSettings settings)
        {
            _windows = windows;
            _freeReturn = freeReturn;
            _sites = sites;
            _frames = frames;
            _bodies = bodies;
            _settings = settings;
        }

        public bool Plan(ILaunchSite pad, in SurfaceSite site, double from, List<LaunchCandidate> tried, out LaunchWindow chosen, out double sunAim, out double landing)
        {
            // The Sun's aim is the crossing behind the approach, whose sense the free return decides: first guessed retrograde (the circumlunar
            // free return's side, OutboundPlanner), then — if the window chosen arrives the other way round — searched once more the other way.
            Vector3d approach = -_frames.AngularVelocity(site.Body).Normalized;
            int first = tried?.Count ?? 0;
            bool found = Search(pad, site, from, approach, tried, out chosen, out sunAim, out landing, out Vector3d arrived);
            if (found && Vector3d.Dot(arrived, approach) < 0)
            {
                // The other way round: kept only if it finds a window; then the tried list is its search's alone (one aim for every row).
                var again = tried == null ? null : new List<LaunchCandidate>();
                if (Search(pad, site, from, -approach, again, out LaunchWindow window, out double aim, out double when, out _))
                {
                    chosen = window;
                    sunAim = aim;
                    landing = when;
                    if (tried != null)
                    {
                        tried.RemoveRange(first, tried.Count - first);
                        tried.AddRange(again);
                    }
                }
            }

            return found;
        }

        bool Search(ILaunchSite pad, in SurfaceSite site, double from, Vector3d approach, List<LaunchCandidate> tried, out LaunchWindow chosen, out double sunAim,
            out double landing, out Vector3d arrived)
        {
            BodyId target = site.Body;
            chosen = default;
            landing = double.NaN;
            arrived = Vector3d.Zero;
            sunAim = _sites.SunCrossing(site, from + SearchFrom, _settings.SunAim, approach);
            double best = double.PositiveInfinity, after = sunAim - WindowsBefore;
            for (int k = 0; k < Windows; k++)
            {
                if (!_windows.TryFindNext(pad, target, after, TransitGuess, out LaunchWindow window))
                {
                    break;
                }

                after = window.LaunchTime + 60.0;
                for (int i = 0; i < Refinements; i++)
                {
                    // The transit to the closest approach (any side) refines the window: the plane must hold the target when it is met.
                    StateVector parking = IdealParking(window, pad, out double insertion);
                    if (!_freeReturn.ClosestPass(target, parking, insertion, insertion + _settings.MinimumCoast, out double met) ||
                        !_windows.TryFindNext(pad, target, window.LaunchTime - 1800.0, met - window.LaunchTime, out LaunchWindow refined))
                    {
                        break;
                    }

                    window = refined;
                }

                StateVector orbit = IdealParking(window, pad, out double inserted);
                if (!_freeReturn.Solve(target, orbit, inserted, inserted + _settings.MinimumCoast, out _, out _, out EncounterArrival arrival))
                {
                    tried?.Add(new LaunchCandidate(window, false, arrival, double.NaN));
                    continue;
                }

                double allowed = System.Math.Max(arrival.Time + _settings.MinimumStay, System.Math.Min(arrival.Time + _settings.MaximumStay, sunAim));
                tried?.Add(new LaunchCandidate(window, true, arrival, allowed));
                double score = System.Math.Abs(allowed - sunAim);
                if (score < best)
                {
                    best = score;
                    chosen = window;
                    landing = allowed;
                    arrived = arrival.PlaneNormal;
                }

                if (arrival.Time > sunAim)
                {
                    break;
                }
            }

            return !double.IsPositiveInfinity(best);
        }

        /// <summary>The parking orbit the ascent reaches from <paramref name="window"/> (circular, the window's plane), at insertion.</summary>
        StateVector IdealParking(in LaunchWindow window, ILaunchSite pad, out double insertion)
        {
            CelestialBodyDefinition earth = _bodies.Get(pad.Body);
            double r = earth.Radius + _settings.ParkingAltitude;
            insertion = window.LaunchTime + _settings.InsertionDelay;
            Vector3d where = _frames.SurfacePosition(pad.Body, pad.Location, window.LaunchTime).Normalized;
            Vector3d radial = QuaternionD.AxisAngle(window.PlaneNormal, _settings.InsertionArc).Rotate(where);
            return new StateVector(radial * r, Vector3d.Cross(window.PlaneNormal, radial) * System.Math.Sqrt(earth.GravitationalParameter / r));
        }
    }
}

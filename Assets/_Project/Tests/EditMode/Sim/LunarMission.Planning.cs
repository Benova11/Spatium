using System.Collections.Generic;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>
    /// The mission's planning, as a player with the map would do it — through Core's own predictor and encounter analysis, with Core's
    /// outbound planners (S5 T8: <see cref="OutboundPlanner"/>, <see cref="SitePassPlanner"/>, <see cref="LunarLaunchPlanner"/>, the one home
    /// the game's <c>mission_moon</c> uses too) standing in for the node dragging: the launch opportunity, the free-return TLI, the mid-course
    /// correction that also aims the lunar orbit's plane over the site, LOI, the passes over the site in lunar orbit, and the deorbit.
    /// </summary>
    public sealed partial class LunarMission
    {
        /// <summary>The outbound planners' tunables (one home: Core's defaults, as the game's planning asset).</summary>
        static readonly OutboundPlanningSettings Outbound = OutboundPlanningSettings.Default;

        /// <summary>The landing site as Core's planners take it.</summary>
        static SurfaceSite Site => new SurfaceSite(Moon, SiteLatitude, SiteLongitude);

        readonly TrajectoryPrediction _prediction = new TrajectoryPrediction();
        OutboundPlanner _outbound;
        SitePassPlanner _passes;

        OutboundPlanner Outbounds => _outbound ??= new OutboundPlanner(Sim.Predictor, Sim.Encounters, Sim.Ephemeris, Sim.Catalog, SitePasses, Outbound);
        SitePassPlanner SitePasses => _passes ??= new SitePassPlanner(Sim.OrbitMath, Sim.Frames, Sim.SiteReadouts, Sim.Catalog, Outbound);

        /// <summary>The Moon encounter of the coast from <paramref name="state"/> (in <paramref name="body"/>'s frame at <paramref name="time"/>) through <paramref name="nodes"/>.</summary>
        EncounterArrival Encounter(BodyId body, StateVector state, double time, IReadOnlyList<ManoeuvreNode> nodes, PredictionPrecision precision) =>
            Outbounds.Encounter(body, state, time, nodes, Moon, precision);

        /// <summary>The free-return TLI from a circular parking orbit (Core's <see cref="IFreeReturnPlanner"/>).</summary>
        bool SolveFreeReturn(StateVector state, double time, double earliest, out double nodeTime, out double deltaV, out EncounterArrival arrival) =>
            Outbounds.Solve(Moon, state, time, earliest, out nodeTime, out deltaV, out arrival);

        /// <summary>The mid-course correction at <paramref name="at"/> (Core's <see cref="IArrivalCorrectionPlanner"/>): its components.</summary>
        Vector3d SolveCorrection(StateVector state, double time, double at, double arrivalTime, double landing, out EncounterArrival arrival) =>
            Outbounds.Correct(state, time, at, arrivalTime, Site, landing, out arrival);

        /// <summary>The site's distance from a lunar orbit plane (unit normal, Moon-centred inertial) at <paramref name="time"/>, along the surface, m.</summary>
        double Crossrange(Vector3d normal, double time) => SitePasses.Crossrange(Site, normal, time);

        /// <summary>The passes over the site of the lunar orbit through <paramref name="state"/> in the next <paramref name="span"/> seconds.</summary>
        List<SitePass> Passes(StateVector state, double time, double span) => SitePasses.Passes(Site, state, time, span);

        /// <summary>The deorbit for <paramref name="pass"/> (Core's <see cref="ISitePassPlanner"/>): its prograde Δv (negative) and time.</summary>
        double SolveDeorbit(StateVector state, double time, in SitePass pass, out double deorbitTime) => SitePasses.Deorbit(Moon, state, time, pass.Time, out deorbitTime);

        /// <summary>The first time after <paramref name="from"/> the Sun rises through <paramref name="elevation"/> over the site.</summary>
        double SunCrossing(double from, double elevation) => SitePasses.SunCrossing(Site, from, elevation);

        /// <summary>The periapsis radius of the conic through <paramref name="state"/>, m.</summary>
        static double PeriapsisRadius(StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            double e = System.Math.Sqrt(System.Math.Max(0, 1 - h * h / (mu * a)));
            return a * (1 - e);
        }

        /// <summary>The apoapsis radius of the (bound) conic through <paramref name="state"/>, m.</summary>
        static double ApoapsisRadius(StateVector state, double mu)
        {
            double r = state.Position.Magnitude;
            double a = 1.0 / (2.0 / r - state.Velocity.SqrMagnitude / mu);
            double h = Vector3d.Cross(state.Position, state.Velocity).Magnitude;
            double e = System.Math.Sqrt(System.Math.Max(0, 1 - h * h / (mu * a)));
            return a * (1 + e);
        }

        /// <summary>The inclination of the conic through <paramref name="state"/> to the equator of the body whose pole is <paramref name="pole"/>, rad.</summary>
        static double Inclination(StateVector state, Vector3d pole) => Vector3d.Angle(Vector3d.Cross(state.Position, state.Velocity), pole);
    }
}

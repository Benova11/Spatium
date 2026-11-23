using System.Collections.Generic;
using System.Text;
using Spatium.Core.Bodies;
using Spatium.Core.Flight;
using Spatium.Core.Math;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;
using Spatium.Tests.EditMode.Core;
using Spatium.Tests.EditMode.Core.Support;

namespace Spatium.Tests.EditMode.Sim
{
    /// <summary>The mission at the Moon: LOI, the wait for the pass over the site, the deorbit and DESCENT, and the read-outs after landing.</summary>
    public sealed partial class LunarMission
    {
        int _loiNode;
        double _loiPlanned;

        bool FlyLoi()
        {
            LunarMissionLeg leg = Begin("LOI", 929.0);
            leg.Planned = _loiPlanned;
            WarpTo(Sim.BurnTiming.IgnitionTime(Vehicle.Id, 0) - OrientLead);
            ProgramOutcome outcome = RunProgram(FlightProgramId.Execute, _loiNode, out Vector3d sensed, out _, 3 * 3600.0);
            leg.Used = sensed.Magnitude;
            leg.Stage = "D";
            double mu = TestBodies.MoonMu;
            Vector3d pole = Sim.Frames.AngularVelocity(Moon).Normalized;
            leg.Outcome = ExecOutcome(leg, outcome);
            leg.Notes = $"orbit {(ApoapsisRadius(Vehicle.State, mu) - TestBodies.MoonRadius) / 1000:F1} × {(PeriapsisRadius(Vehicle.State, mu) - TestBodies.MoonRadius) / 1000:F1} km, " +
                        $"i {Inclination(Vehicle.State, pole) / Degree:F2}° to the lunar equator";
            return End(leg, outcome == ProgramOutcome.Completed);
        }

        /// <summary>
        /// The wait in lunar orbit: the passes over the site in the next day; the first whose deorbit leaves time to orient, with the
        /// Sun 7–15° up and behind the approach (Core's lighting rule), nearest the aimed landing (where the plane was laid over the site). A plane change when the site lies off the
        /// track by more than the descent's reach (not needed when the MCC aimed the plane: reported).
        /// </summary>
        bool FlyPhasing()
        {
            LunarMissionLeg leg = Begin("phasing", double.NaN);
            Sim.Targets.SetTarget(Vehicle.Id, PlanTarget.ForSite(Moon, SiteLatitude, SiteLongitude));
            double now = Sim.Universe.Time, mu = TestBodies.MoonMu, r = Vehicle.Position.Magnitude;
            double a = 1.0 / (2.0 / r - Vehicle.Velocity.SqrMagnitude / mu), period = MathD.TwoPi * System.Math.Sqrt(a * a * a / mu);
            List<SitePass> passes = Passes(Vehicle.State, now, MaximumStay);
            bool chosen = false;
            double bestScore = double.PositiveInfinity;
            var log = new StringBuilder();
            foreach (SitePass pass in passes)
            {
                double deorbit = pass.Time - Outbound.DeorbitLead / MathD.TwoPi * period;
                log.Append($" {Elapsed(pass.Time)} {pass.Crossrange / 1000:F1} km Sun {pass.Sun / Degree:F1}° {pass.SunOffTail / Degree:F0}° off the tail;");
                if (deorbit < now + OrientLead + 600.0 || !Outbound.AcceptsLighting(pass))
                {
                    continue;
                }

                double score = System.Math.Abs(pass.Crossrange) / 1000.0 + System.Math.Abs(pass.Time - LandingAim) / 3600.0;
                if (score < bestScore)
                {
                    bestScore = score;
                    LandingPass = pass;
                    chosen = true;
                }
            }

            OrbitsWaited = chosen ? (int)System.Math.Floor((LandingPass.Time - now) / period) : -1;
            LandingCrossrange = chosen ? LandingPass.Crossrange : double.NaN;
            leg.Outcome = chosen ? $"pass at {Elapsed(LandingPass.Time)}, {OrbitsWaited} orbits on" : "no pass";
            leg.Notes = $"period {period / 60:F1} min; passes:{log}";
            return End(leg, chosen);
        }

        bool FlyDeorbit()
        {
            LunarMissionLeg leg = Begin("deorbit", BudgetOf("deorbit"));
            double dv = SolveDeorbit(Vehicle.State, Sim.Universe.Time, LandingPass, out double at);
            int node = Sim.PlanEditor.Add(Vehicle.Id, at).NodeId;
            Sim.PlanEditor.SetComponents(Vehicle.Id, node, dv, 0, 0);
            leg.Planned = -dv;
            WarpTo(Sim.BurnTiming.IgnitionTime(Vehicle.Id, 0) - OrientLead);
            ProgramOutcome outcome = RunProgram(FlightProgramId.Execute, node, out Vector3d sensed, out _, 3 * 3600.0);
            leg.Used = sensed.Magnitude;
            leg.Stage = "D";
            leg.Outcome = ExecOutcome(leg, outcome);
            leg.Notes = $"periselene {(PeriapsisRadius(Vehicle.State, TestBodies.MoonMu) - TestBodies.MoonRadius) / 1000:F2} km; terrain field " +
                        $"{(double.IsNaN(TerrainCommitted) ? "not committed" : "committed at " + Elapsed(TerrainCommitted))}";
            return End(leg, outcome == ProgramOutcome.Completed);
        }

        bool FlyDescent()
        {
            LunarMissionLeg leg = Begin("descent", 2100.0);
            leg.Planned = double.NaN;
            Vector3d plane = Vector3d.Zero;
            ProgramOutcome outcome = RunProgram(FlightProgramId.Descent, 0, out _, out _, 2 * 3600.0, () =>
            {
                if (double.IsNaN(PdiTime) && Vehicle.Program.Descent.Phase == ProgramPhase.DescentBraking)
                {
                    // The step BRAKING began on: the Sun over the ground below and against the track there.
                    double now = Sim.Universe.Time;
                    GeodeticCoordinate below = Sim.Frames.ToGeodetic(Moon, Vehicle.Position, now);
                    var ground = new SurfaceSite(Moon, below.Latitude, below.Longitude);
                    PdiTime = now;
                    PdiRange = TestBodies.MoonRadius * Vector3d.Angle(Vehicle.Position, Sim.Frames.SurfacePosition(Moon, Site.Coordinate, now));
                    SunAtPdi = Sim.SiteReadouts.SunElevation(Moon, below.Latitude, below.Longitude, now);
                    SunOffTailAtPdi = SitePasses.SunOffTail(ground, Vehicle.Velocity, now);
                    plane = Vector3d.Cross(Vehicle.Position, Vehicle.Velocity).Normalized;
                }
            });
            FinalOutcome = outcome;
            Sim.Touchdowns.TryGetLastTouchdown(Vehicle.Id, out TouchdownReport report);
            Touchdown = report;
            leg.Used = Vehicle.Program.Report.Value1;
            DistanceFromSite = Vehicle.Program.Report.Value2;
            leg.Stage = "D";
            SunAtTouchdown = Sim.SiteReadouts.SunElevation(Moon, SiteLatitude, SiteLongitude, Sim.Universe.Time);
            // The approach over the site: the track of PDI's orbit plane there (the vehicle moves along n × r̂).
            Vector3d track = Vector3d.Cross(plane, Sim.Frames.SurfacePosition(Moon, Site.Coordinate, Sim.Universe.Time).Normalized);
            SunOffTailAtTouchdown = SitePasses.SunOffTail(Site, track, Sim.Universe.Time);
            ReturnBudget();
            leg.Outcome = outcome.ToString();
            leg.Notes = report == null ? "no touchdown" :
                $"{DistanceFromSite:F1} m from the site; sink {report.SinkRate:F2}, horizontal {report.HorizontalSpeed:F2} m/s, slope {report.Slope / Degree:F1}°, " +
                $"settled tilt {report.SettledTilt / Degree:F2}° ({report.Outcome}); Sun {SunAtTouchdown / Degree:F1}° up, {SunOffTailAtTouchdown / Degree:F1}° off the tail; " +
                $"PDI at {Elapsed(PdiTime)}, {PdiRange / 1000:F0} km up-range, Sun {SunAtPdi / Degree:F1}° up, {SunOffTailAtPdi / Degree:F1}° off the tail; " +
                $"{Sim.Mass.Get(Vehicle).Mass / 1000:F2} t on the surface";
            return End(leg, outcome == ProgramOutcome.Landed);
        }

        /// <summary>The return stage with the capsule as it stands on the Moon: its mass and Δv (the stage list after the lander's separation).</summary>
        void ReturnBudget()
        {
            var stages = new StageSummary[16];
            int count = Sim.Stages.Compute(Vehicle.Id, stages);
            for (int i = 0; i < count; i++)
            {
                if (stages[i].Activation == TestLv9.AscentStageLimit + 4 && stages[i].Thrust > 0)
                {
                    ReturnStageDeltaV = stages[i].DeltaV;
                    ReturnStackMass = stages[i].MassAtIgnition;
                }
            }
        }

        /// <summary>The Moon's LOLA field staged (the game's arrival of the asynchronous load); the commit phase applies it.</summary>
        void StageMoonTerrain()
        {
            if (_moonField != null)
            {
                _fields.Register(Moon, _moonField);
            }
        }
    }
}

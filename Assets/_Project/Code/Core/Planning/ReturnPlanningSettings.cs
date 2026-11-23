using System;

namespace Spatium.Core.Planning
{
    /// <summary>
    /// The return-planning tunables (M5 brief §B; one home per number; the engine side maps them from the flight-control asset): the
    /// planning default return time and entry angle, and the solvers' fixed iteration counts and finite-difference steps (bounded,
    /// deterministic cost).
    /// </summary>
    public sealed class ReturnPlanningSettings
    {
        public ReturnPlanningSettings(double returnTime, double targetFlightPathAngle, double proposalLead, int solverIterations, double timeStep,
            double deltaVStep, int correctionIterations, double perigeeTolerance, double timeTolerance, double departureAltitude)
        {
            if (!(departureAltitude > 0)) throw new ArgumentOutOfRangeException(nameof(departureAltitude));
            DepartureAltitude = departureAltitude;
            if (!(returnTime > 0)) throw new ArgumentOutOfRangeException(nameof(returnTime));
            if (!(targetFlightPathAngle < 0)) throw new ArgumentOutOfRangeException(nameof(targetFlightPathAngle));
            if (!(proposalLead >= 0)) throw new ArgumentOutOfRangeException(nameof(proposalLead));
            if (solverIterations < 1) throw new ArgumentOutOfRangeException(nameof(solverIterations));
            if (!(timeStep > 0)) throw new ArgumentOutOfRangeException(nameof(timeStep));
            if (!(deltaVStep > 0)) throw new ArgumentOutOfRangeException(nameof(deltaVStep));
            if (correctionIterations < 1) throw new ArgumentOutOfRangeException(nameof(correctionIterations));
            ReturnTime = returnTime;
            TargetFlightPathAngle = targetFlightPathAngle;
            ProposalLead = proposalLead;
            SolverIterations = solverIterations;
            TimeStep = timeStep;
            DeltaVStep = deltaVStep;
            CorrectionIterations = correctionIterations;
            PerigeeTolerance = perigeeTolerance;
            TimeTolerance = timeTolerance;
        }

        /// <summary>
        /// Brief §B/§J and the producer's decision: TEI → EI 2.7 d (TEI 950 m/s, the budget line); γ_EI −6.5° (the corridor's middle,
        /// TN D-6725); the TEI proposed no sooner than 20 min ahead (the ORIENT and the warp's arrival); 12 Newton iterations, finite
        /// differences of 1 s and 0.01 m/s (∂h_p/∂Δv ≈ −155 km per m/s, ∂h_p/∂t ≈ 50 km/s); 6 correction iterations; perigee to 100 m
        /// (≈ 0.004°) and the entry time to 60 s; the departure hyperbola's periapsis for the first guess 100 km up (the brief's LLO).
        /// </summary>
        public static ReturnPlanningSettings Default => new ReturnPlanningSettings(2.7 * 86400.0, -6.5 * Math.MathD.DegreesToRadians, 1200.0, 12, 1.0,
            0.01, 6, 100.0, 60.0, 100e3);

        /// <summary>The departure orbit's altitude the first guess assumes (its hyperbola's time to the SOI exit), m.</summary>
        public double DepartureAltitude { get; }

        /// <summary>The planning default time from TEI to the entry interface, s.</summary>
        public double ReturnTime { get; }

        /// <summary>The entry angle the planners aim at, inertial γ at the interface, rad (negative).</summary>
        public double TargetFlightPathAngle { get; }

        /// <summary>A proposed burn is at least this far ahead of now, s.</summary>
        public double ProposalLead { get; }

        /// <summary>The TEI solver's Newton iterations (a fixed bound).</summary>
        public int SolverIterations { get; }

        /// <summary>Finite-difference step of the node time, s.</summary>
        public double TimeStep { get; }

        /// <summary>Finite-difference step of a Δv component, m/s.</summary>
        public double DeltaVStep { get; }

        /// <summary>The correction solver's iterations (a fixed bound).</summary>
        public int CorrectionIterations { get; }

        /// <summary>The solvers stop once the vacuum perigee is within this of the target's, m …</summary>
        public double PerigeeTolerance { get; }

        /// <summary>… and the entry time within this of the asked return time, s (TEI only).</summary>
        public double TimeTolerance { get; }
    }
}

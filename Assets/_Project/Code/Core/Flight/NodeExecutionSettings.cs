using System;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The EXEC program's tunables (one home per number; the engine side maps them from <c>FlightControlSettings</c>; SI, angles
    /// in rad). Sources: flight-dynamics brief §B "Assist versus player" and "Error budget", UX §4.3, §3.5.
    /// </summary>
    public sealed class NodeExecutionSettings
    {
        public NodeExecutionSettings(
            double readyAttitudeError,
            double readyAngularRate,
            double coastAngularRate,
            double reorientError,
            double attitudeLostError,
            double energyCutOffThreshold,
            double energyCutOffAlignment,
            double trimTime,
            double ullageTime,
            double maxAcceleration,
            double ignitionTimeout,
            double doneResidual,
            double coastMargin,
            double steerFreezeTime,
            double engageMargin)
        {
            if (!(steerFreezeTime >= 0)) throw new ArgumentOutOfRangeException(nameof(steerFreezeTime));
            SteerFreezeTime = steerFreezeTime;
            if (!(readyAttitudeError > 0)) throw new ArgumentOutOfRangeException(nameof(readyAttitudeError));
            if (!(readyAngularRate > 0)) throw new ArgumentOutOfRangeException(nameof(readyAngularRate));
            if (!(coastAngularRate > 0) || coastAngularRate > readyAngularRate) throw new ArgumentOutOfRangeException(nameof(coastAngularRate));
            if (!(reorientError > readyAttitudeError)) throw new ArgumentOutOfRangeException(nameof(reorientError));
            if (!(attitudeLostError > 0)) throw new ArgumentOutOfRangeException(nameof(attitudeLostError));
            if (!(energyCutOffThreshold > 0)) throw new ArgumentOutOfRangeException(nameof(energyCutOffThreshold));
            if (!(energyCutOffAlignment > 0) || energyCutOffAlignment > 1) throw new ArgumentOutOfRangeException(nameof(energyCutOffAlignment));
            if (!(trimTime >= 0)) throw new ArgumentOutOfRangeException(nameof(trimTime));
            if (!(ullageTime >= 0)) throw new ArgumentOutOfRangeException(nameof(ullageTime));
            if (!(maxAcceleration > 0)) throw new ArgumentOutOfRangeException(nameof(maxAcceleration));
            if (!(ignitionTimeout > 0)) throw new ArgumentOutOfRangeException(nameof(ignitionTimeout));
            if (!(doneResidual > 0)) throw new ArgumentOutOfRangeException(nameof(doneResidual));
            if (!(coastMargin > 0) || coastMargin > 1) throw new ArgumentOutOfRangeException(nameof(coastMargin));
            if (!(engageMargin >= 0)) throw new ArgumentOutOfRangeException(nameof(engageMargin));
            ReadyAttitudeError = readyAttitudeError;
            ReadyAngularRate = readyAngularRate;
            CoastAngularRate = coastAngularRate;
            ReorientError = reorientError;
            AttitudeLostError = attitudeLostError;
            EnergyCutOffThreshold = energyCutOffThreshold;
            EnergyCutOffAlignment = energyCutOffAlignment;
            TrimTime = trimTime;
            UllageTime = ullageTime;
            MaxAcceleration = maxAcceleration;
            IgnitionTimeout = ignitionTimeout;
            DoneResidual = doneResidual;
            CoastMargin = coastMargin;
            EngageMargin = engageMargin;
        }

        /// <summary>
        /// The design values: ready to burn at 0.1° and 0.005 rad/s (brief §B: 1° of pointing error over 3,160 m/s is 55 m/s
        /// across); WAIT coasts on rails only once turning slower than 2e-5 rad/s (0.07° an hour torque-free); back to ORIENT
        /// past 1°; attitude lost past 10° under thrust; energy cut-off from 100 m/s when the burn is at
        /// least 60° along-track (cos 0.5); the last 2 s at minimum throttle (brief §B step 5, UX §4.3); no ullage yet (0 s:
        /// RCS lands later); the burn's g-limit 4 g (the ascent's); thrust within 5 s of opening the throttle; DONE below 0.5 m/s
        /// (UX §3.5); WAIT coasts only while the spin carried to ignition stays within half the ready gate; the burn steers along the
        /// remaining Δv until 4 s of thrust are left, then holds that direction (M4 brief §A's terminal freeze, 4 s); EXEC is engaged at
        /// least 60 s more than the turn takes before ignition (UX return-and-entry §4: engage by = ignition − orient − 60 s).
        /// </summary>
        public static NodeExecutionSettings Default => new NodeExecutionSettings(
            0.1 * Math.MathD.DegreesToRadians, 0.005, 2e-5, 1.0 * Math.MathD.DegreesToRadians, 10.0 * Math.MathD.DegreesToRadians,
            100.0, 0.5, 2.0, 0.0, 4.0 * Math.PhysicalConstants.StandardGravity, 5.0, 0.5, 0.5, 4.0, 60.0);

        /// <summary>
        /// The burn steers along the remaining Δv (velocity to be gained) until less than this much thrusting time is left, then holds
        /// the last direction to cut-off, s: near zero the remaining vector is all noise and turning to chase it would cost more than it
        /// gains (M5 brief finding 6).
        /// </summary>
        public double SteerFreezeTime { get; }

        /// <summary>ORIENT is done when the nose is within this of the node vector …, rad.</summary>
        public double ReadyAttitudeError { get; }

        /// <summary>… turning slower than this, rad/s.</summary>
        public double ReadyAngularRate { get; }

        /// <summary>
        /// WAIT flies the hold (off rails) until the vehicle turns slower than this and is within half the ready gate, rad/s; then it
        /// may coast on rails, where the attitude is torque-free (rules §11.3).
        /// </summary>
        public double CoastAngularRate { get; }

        /// <summary>In WAIT, an error past this sends the program back to ORIENT, rad (and ignition needs the ready gate again).</summary>
        public double ReorientError { get; }

        /// <summary>Under thrust, an error past this cuts the engine and ends the program (<see cref="ProgramOutcome.AttitudeLost"/>), rad.</summary>
        public double AttitudeLostError { get; }

        /// <summary>
        /// Burns of at least this Δv cut off on the planned post-node orbital energy instead of on Δv_go·û (brief §B "Cut-off,
        /// fixed vector": it recovers the finite-burn gravity loss), m/s …
        /// </summary>
        public double EnergyCutOffThreshold { get; }

        /// <summary>… when |v̂·û| (the burn's along-track share) is at least this, so the energy moves with the burn; else Δv_go·û.</summary>
        public double EnergyCutOffAlignment { get; }

        /// <summary>TRIM: the throttle goes to the engines' minimum when the remaining Δv is under a_min × this, s.</summary>
        public double TrimTime { get; }

        /// <summary>SETTLE: the ullage burn before ignition, s (0 = none: the phase is zero-length until RCS ullage exists).</summary>
        public double UllageTime { get; }

        /// <summary>The burn's acceleration limit: the throttle is held at or under a_max·m/F, m/s².</summary>
        public double MaxAcceleration { get; }

        /// <summary>The engine must give thrust within the spool time plus this after the throttle opens, s (else <see cref="ProgramOutcome.IgnitionFailed"/>).</summary>
        public double IgnitionTimeout { get; }

        /// <summary>A burn ending with |residual| at or under this is DONE and leaves the plan (UX §3.5), m/s; a larger one keeps its node.</summary>
        public double DoneResidual { get; }

        /// <summary>
        /// WAIT may coast on rails (torque-free) only while the error plus the spin carried to ignition stays under this fraction of
        /// <see cref="ReadyAttitudeError"/> (0–1): the rest of the gate is the margin for the hold to settle at ignition.
        /// </summary>
        public double CoastMargin { get; }

        /// <summary>
        /// Engage-by (UX return-and-entry §4): EXEC must be engaged at least the turn time plus this before ignition, s — later it is
        /// refused (<see cref="ProgramRefusalKind.TooLateToTurn"/>).
        /// </summary>
        public double EngageMargin { get; }
    }
}

namespace Spatium.Core.Flight
{
    /// <summary>
    /// A program's phase, a stable id across programs (UX §4.3, §6.1, §7.5: the PROGRAM block's phase row, words from the UI
    /// table). Each program lists its own in order (<see cref="IFlightProgram.Phases"/>).
    /// </summary>
    public enum ProgramPhase
    {
        /// <summary>No program, or a program not yet run.</summary>
        None = 0,

        /// <summary>ASCENT: on the pad, until release.</summary>
        AscentPad = 1,

        /// <summary>ASCENT: vertical rise, kick and gravity turn (open loop).</summary>
        AscentGravityTurn = 2,

        /// <summary>ASCENT: powered explicit guidance to the orbit.</summary>
        AscentGuided = 3,

        /// <summary>ASCENT: engines cut off, tail-off.</summary>
        AscentCutOff = 4,

        /// <summary>EXEC: turning to the node's inertial burn vector.</summary>
        ExecOrient = 10,

        /// <summary>EXEC: holding the vector, waiting for ignition (time to ignition in the status).</summary>
        ExecWait = 11,

        /// <summary>EXEC: propellant settling before ignition (zero-length until RCS ullage exists).</summary>
        ExecSettle = 12,

        /// <summary>EXEC: firing along the held node vector.</summary>
        ExecBurn = 13,

        /// <summary>EXEC: the burning stage ran dry with Δv to go; holding attitude, waiting for the pilot's stage command.</summary>
        ExecStage = 14,

        /// <summary>EXEC: the last part of the burn at reduced throttle.</summary>
        ExecTrim = 15,

        /// <summary>EXEC: commanded cut-off inside the step; the engines spool down, then the residual is read.</summary>
        ExecCutOff = 16,

        /// <summary>DESCENT: waiting for powered-descent ignition (PDI in the status).</summary>
        DescentArmed = 20,

        /// <summary>DESCENT: braking toward the high gate (ZEM/ZEV).</summary>
        DescentBraking = 21,

        /// <summary>DESCENT: high gate to low gate, site in view, redesignation allowed.</summary>
        DescentApproach = 22,

        /// <summary>DESCENT: vertical descent at the commanded rate, horizontal speed nulled.</summary>
        DescentTerminal = 23,

        /// <summary>DESCENT: first pad contact, engine cut.</summary>
        DescentContact = 24,

        /// <summary>DESCENT: settled on the surface (the program then completes).</summary>
        DescentLanded = 25,

        /// <summary>ASCENT from a surface: the departing stage lit with the stage below attached, released at the release T/W (brief §A).</summary>
        SurfaceLiftOff = 30,

        /// <summary>ASCENT from a surface: the vertical rise (clears the stage left below; the guidance converges meanwhile).</summary>
        SurfaceRise = 31,

        /// <summary>ASCENT from a surface: pitch-over to the guidance's thrust direction.</summary>
        SurfacePitch = 32,

        /// <summary>ASCENT from a surface: powered explicit guidance to the insertion state.</summary>
        SurfaceGuided = 33,

        /// <summary>ASCENT from a surface: cut-off; the circularisation is proposed as a node (EXEC flies it).</summary>
        SurfaceCutOff = 34,

        /// <summary>ENTRY: the checklist before the interface — stage separated, heat shield forward, chutes armed (UX §8.1).</summary>
        EntryPrep = 40,

        /// <summary>ENTRY: checklist done; trim attitude, lift up, until the drag reaches the capture level.</summary>
        EntryArmed = 41,

        /// <summary>ENTRY: drag past the capture level; lift up while the aerodynamic estimates settle.</summary>
        EntryCapture = 42,

        /// <summary>ENTRY: bank modulated to the target range (predictor–corrector), reversals on the crossrange dead-band.</summary>
        EntryGuided = 43,

        /// <summary>ENTRY: below the final speed: lift up, rates damped, until the parachutes.</summary>
        EntryFinal = 44,

        /// <summary>ENTRY: the drogues (then the mains) are out, by the capsule's barometric rule; the program watches.</summary>
        EntryChutes = 45,

        /// <summary>ENTRY: splashed down or landed (the program then completes).</summary>
        EntrySplashdown = 46,
    }
}

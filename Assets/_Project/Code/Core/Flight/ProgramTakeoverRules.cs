using System;
using System.Collections.Generic;

namespace Spatium.Core.Flight
{
    /// <summary>
    /// The reference <see cref="IProgramTakeoverRules"/>: every flight input disengages every program, except the listed
    /// (program, phase, input) triples, which pass to the program. <see cref="Default"/> is the UX's table.
    /// </summary>
    public sealed class ProgramTakeoverRules : IProgramTakeoverRules
    {
        readonly ProgramTakeoverRule[] _passes;

        public ProgramTakeoverRules(IReadOnlyList<ProgramTakeoverRule> passes)
        {
            if (passes == null) throw new ArgumentNullException(nameof(passes));
            _passes = new ProgramTakeoverRule[passes.Count];
            for (int i = 0; i < _passes.Length; i++)
            {
                _passes[i] = passes[i];
            }
        }

        /// <summary>
        /// UX §4.3: SPACE in EXEC's STAGE is the expected input (the program continues); UX §7.5/§14.9: in DESCENT's TERMINAL the
        /// throttle keys trim the descent rate; UX return-and-entry §8.1: SPACE in ENTRY's PREP jettisons the stage. Everything else (attitude, throttle, Z, X, SPACE, holds, G) disengages.
        /// </summary>
        public static ProgramTakeoverRules Default => new ProgramTakeoverRules(new[]
        {
            new ProgramTakeoverRule(FlightProgramId.Execute, ProgramPhase.ExecStage, PilotInputKind.Stage),
            new ProgramTakeoverRule(FlightProgramId.Descent, ProgramPhase.DescentTerminal, PilotInputKind.ThrottleRate),
            // UX return-and-entry §8.1 (S5 T8): in ENTRY's PREP the jettison is the pilot's SPACE and the program carries on (it used to let go,
            // and the capsule came in uncontrolled).
            new ProgramTakeoverRule(FlightProgramId.Entry, ProgramPhase.EntryPrep, PilotInputKind.Stage),
        });

        public TakeoverResponse Response(FlightProgramId program, ProgramPhase phase, PilotInputKind input)
        {
            for (int i = 0; i < _passes.Length; i++)
            {
                ProgramTakeoverRule rule = _passes[i];
                if (rule.Program == program && rule.Phase == phase && rule.Input == input)
                {
                    return TakeoverResponse.PassToProgram;
                }
            }

            return TakeoverResponse.Disengage;
        }
    }
}

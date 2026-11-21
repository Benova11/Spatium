using System.Collections.Generic;
using Spatium.Core.Flight;

namespace Spatium.Gameplay.Flight
{
    /// <summary>
    /// The reference <see cref="IProgramSelection"/>: remembers the player's choice and the context default it was made under; the
    /// choice is dropped as soon as the default changes (planning UX §6.1 "the player's manual choice holds until the context
    /// changes"). Plain state, no engine types.
    /// </summary>
    public sealed class ProgramSelection : IProgramSelection
    {
        FlightProgramId _chosen;
        FlightProgramId _chosenUnder;

        public FlightProgramId Current(FlightProgramId contextDefault)
        {
            if (_chosen != FlightProgramId.None && contextDefault != _chosenUnder)
            {
                _chosen = FlightProgramId.None;
            }

            return _chosen != FlightProgramId.None ? _chosen : contextDefault;
        }

        public void Choose(FlightProgramId program, FlightProgramId contextDefault)
        {
            _chosen = program;
            _chosenUnder = contextDefault;
        }

        public void Next(IReadOnlyList<FlightProgramId> programs, FlightProgramId contextDefault)
        {
            if (programs.Count == 0)
            {
                return;
            }

            FlightProgramId current = Current(contextDefault);
            int index = -1;
            for (int i = 0; i < programs.Count; i++)
            {
                if (programs[i] == current)
                {
                    index = i;
                    break;
                }
            }

            Choose(programs[(index + 1) % programs.Count], contextDefault);
        }
    }
}

using System;
using System.Collections.Generic;

namespace Spatium.Core.Flight
{
    /// <summary>The reference <see cref="IFlightProgramTable"/>: the registered programs in registration order.</summary>
    public sealed class FlightProgramTable : IFlightProgramTable
    {
        readonly IFlightProgram[] _programs;

        public FlightProgramTable(IReadOnlyList<IFlightProgram> programs)
        {
            if (programs == null) throw new ArgumentNullException(nameof(programs));
            _programs = new IFlightProgram[programs.Count];
            for (int i = 0; i < _programs.Length; i++)
            {
                _programs[i] = programs[i] ?? throw new ArgumentException("A flight program is null.", nameof(programs));
            }
        }

        public bool TryGetEngaged(in ControlInput input, out IFlightProgram program)
        {
            for (int i = 0; i < _programs.Length; i++)
            {
                if (_programs[i].Engages(in input))
                {
                    program = _programs[i];
                    return true;
                }
            }

            program = null;
            return false;
        }
    }
}

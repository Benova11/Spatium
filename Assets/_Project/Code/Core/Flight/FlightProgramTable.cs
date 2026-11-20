using System;
using System.Collections.Generic;

namespace Spatium.Core.Flight
{
    /// <summary>The reference <see cref="IFlightProgramTable"/>: the registered programs in registration order, one per id.</summary>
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
                if (_programs[i].Id == FlightProgramId.None)
                {
                    throw new ArgumentException("A flight program has no id.", nameof(programs));
                }

                for (int j = 0; j < i; j++)
                {
                    if (_programs[j].Id == _programs[i].Id)
                    {
                        throw new ArgumentException($"Flight program {_programs[i].Id} is registered twice.", nameof(programs));
                    }
                }
            }
        }

        public IReadOnlyList<IFlightProgram> Programs => _programs;

        public bool TryGetEngaged(in ControlInput input, out IFlightProgram program) => TryGet(input.Program, out program);

        public bool TryGet(FlightProgramId id, out IFlightProgram program)
        {
            for (int i = 0; i < _programs.Length && id != FlightProgramId.None; i++)
            {
                if (_programs[i].Id == id)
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

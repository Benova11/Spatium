using System;
using System.Collections.Generic;

namespace Spatium.Core.VehicleSystems
{
    /// <summary>
    /// The table of vehicle-system rules, in the order they advance over a segment (written out in the composition root): power first
    /// (the bus everything else consults), then life support, attitude propellant and comms. A new system is a new rule here.
    /// </summary>
    public sealed class VehicleSystemRules
    {
        readonly IVehicleSystemRule[] _rules;

        public VehicleSystemRules(params IVehicleSystemRule[] rules)
        {
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            for (int i = 0; i < _rules.Length; i++)
            {
                if (_rules[i] == null) throw new ArgumentException("A vehicle-system rule is null.", nameof(rules));
            }
        }

        public IReadOnlyList<IVehicleSystemRule> Rules => _rules;
    }
}

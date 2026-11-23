using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// A part's electrical loads (M6 brief §1 load table; data, ±30 %): each entry draws its watts while its condition and phase hold
    /// (<see cref="Power.LoadConditions"/>, the one table of what each condition means). Nothing draws with the bus dead.
    /// </summary>
    public sealed class ElectricalLoadModuleDefinition : IPartModuleDefinition
    {
        readonly LoadEntry[] _entries;

        public ElectricalLoadModuleDefinition(IReadOnlyList<LoadEntry> entries)
        {
            _entries = new LoadEntry[entries?.Count ?? 0];
            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i] = entries[i];
            }
        }

        public IReadOnlyList<LoadEntry> Entries => _entries;

        public IPartModuleState CreateState() => PassiveModuleState.Instance;
    }

    /// <summary>One line of a part's load table: watts, when.</summary>
    public readonly struct LoadEntry
    {
        public LoadEntry(double watts, LoadCondition condition, LoadPhase phase)
        {
            Watts = watts;
            Condition = condition;
            Phase = phase;
        }

        public double Watts { get; }
        public LoadCondition Condition { get; }
        public LoadPhase Phase { get; }
    }

    /// <summary>What must hold for a load entry to draw (evaluated by <see cref="Power.LoadConditions"/>).</summary>
    public enum LoadCondition
    {
        /// <summary>Whenever the bus is up.</summary>
        Always = 0,

        /// <summary>The part's cabin has a living crew.</summary>
        Crewed = 1,

        /// <summary>The part's deployable appendage is out (deployed or moving).</summary>
        Deployed = 2,

        /// <summary>An engine on the part is firing.</summary>
        Firing = 3,

        /// <summary>The vehicle's DESCENT program is engaged (landing radar).</summary>
        Descent = 4,

        /// <summary>Flying inside a body's atmosphere (entry).</summary>
        Entry = 5,

        /// <summary>Landed on an airless body (surface operations).</summary>
        Surface = 6,
    }

    /// <summary>Which part of the mission a load entry belongs to.</summary>
    public enum LoadPhase
    {
        Any = 0,

        /// <summary>Until recovered.</summary>
        Flight = 1,

        /// <summary>Down on a body with air (splashed or landed there): the recovery wait.</summary>
        Recovered = 2,
    }
}

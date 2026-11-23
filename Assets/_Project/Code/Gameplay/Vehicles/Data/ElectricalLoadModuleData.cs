using System;
using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Vehicles.Data
{
    /// <summary>
    /// A part's electrical load table (authoring form of <see cref="ElectricalLoadModuleDefinition"/>; M6 brief §1): watts, when (the condition) and
    /// in which part of the mission (flight, recovered, any).
    /// </summary>
    [Serializable]
    public sealed class ElectricalLoadModuleData : PartModuleData
    {
        public List<LoadEntryData> loads = new List<LoadEntryData>();

        public override IPartModuleDefinition ToDefinition()
        {
            var entries = new List<LoadEntry>(loads.Count);
            for (int i = 0; i < loads.Count; i++)
            {
                entries.Add(new LoadEntry(loads[i].watts, loads[i].condition, loads[i].phase));
            }

            return new ElectricalLoadModuleDefinition(entries);
        }
    }

    /// <summary>One line of a load table.</summary>
    [Serializable]
    public sealed class LoadEntryData
    {
        public double watts;
        public LoadCondition condition;
        public LoadPhase phase;
    }
}

using Spatium.Core.Vehicles;

namespace Spatium.Core.Recovery
{
    /// <summary>Where one parachute set sits on a vehicle: its part and module indices, its data and state.</summary>
    public readonly struct ParachuteSet
    {
        public ParachuteSet(int partIndex, int moduleIndex, ParachuteModuleDefinition definition, ParachuteModuleState state)
        {
            PartIndex = partIndex;
            ModuleIndex = moduleIndex;
            Definition = definition;
            State = state;
        }

        /// <summary>Index into the vehicle's parts.</summary>
        public int PartIndex { get; }

        /// <summary>Index into that part's modules.</summary>
        public int ModuleIndex { get; }

        public ParachuteModuleDefinition Definition { get; }

        public ParachuteModuleState State { get; }
    }
}

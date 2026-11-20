using System.Collections.Generic;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Vehicles.Data;

namespace Spatium.Gameplay.Vehicles
{
    /// <inheritdoc cref="IEngineReadout"/>
    /// <remarks>Engine classes are read once from the part library, by part id; per-frame calls do not allocate.</remarks>
    public sealed class EngineReadout : IEngineReadout
    {
        readonly IVehicleModuleQuery _modules;
        readonly Dictionary<string, bool> _seaLevel = new Dictionary<string, bool>();

        public EngineReadout(IVehicleModuleQuery modules, PartLibraryAsset library)
        {
            _modules = modules;
            for (int i = 0; i < library.Parts.Count; i++)
            {
                PartAsset part = library.Parts[i];
                IReadOnlyList<PartModuleData> data = part.Modules;
                for (int m = 0; m < data.Count; m++)
                {
                    if (data[m] is EngineModuleData engine)
                    {
                        _seaLevel[part.Id] = engine.IsSeaLevelEngine || (_seaLevel.TryGetValue(part.Id, out bool any) && any);
                    }
                }
            }
        }

        public double Level(IPartReader part) => _modules.EngineLevel(part);

        public bool IsSeaLevelEngine(IPartReader part) => _seaLevel.TryGetValue(part.DefinitionId, out bool seaLevel) && seaLevel;

        public bool HasEngine(IPartReader part) => _seaLevel.ContainsKey(part.DefinitionId);
    }
}

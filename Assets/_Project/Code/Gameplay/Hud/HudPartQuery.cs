using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <inheritdoc cref="IHudPartQuery"/>
    public sealed class HudPartQuery : IHudPartQuery
    {
        /// <summary>Restarts beyond this are not counted (a finite, display-sized bound on the loop over the engine's rule).</summary>
        const int MaxCountedRestarts = 99;

        readonly IPartCatalog _parts;
        readonly IVehicleModuleQuery _modules;
        readonly Dictionary<string, string> _labels = new Dictionary<string, string>();

        public HudPartQuery(IPartCatalog parts, IVehicleModuleQuery modules)
        {
            _parts = parts;
            _modules = modules;
        }

        public EngineStatus Engine(IPartReader part)
        {
            PartDefinition definition = _parts.Get(part.DefinitionId);
            for (int m = 0; m < definition.Modules.Count && m < part.Modules.Count; m++)
            {
                if (definition.Modules[m] is EngineModuleDefinition engine && part.Modules[m] is IEngineModuleReader state)
                {
                    return new EngineStatus(Condition(state), state.Ignitions, RestartsLeft(engine, state.Ignitions));
                }
            }

            return default;
        }

        public string Name(IPartReader part) => _parts.Get(part.DefinitionId).Name;

        public string Label(IPartReader part)
        {
            if (!_labels.TryGetValue(part.DefinitionId, out string label))
            {
                label = (_parts.Get(part.DefinitionId).Name ?? part.DefinitionId).ToLowerInvariant();
                _labels[part.DefinitionId] = label;
            }

            return label;
        }

        EngineCondition Condition(IEngineModuleReader state)
        {
            if (state.FlamedOut)
            {
                return EngineCondition.FlamedOut;
            }

            if (state.HeldOff)
            {
                return EngineCondition.HeldOff;
            }

            if (_modules.IsIgnited(state))
            {
                return EngineCondition.Running;
            }

            return state.Ignitions > 0 ? EngineCondition.ShutDown : EngineCondition.Ready;
        }

        /// <summary>
        /// How many more relights the engine's own rule allows after the ignitions used (before the first light, its full
        /// count): the number of later ignitions <see cref="EngineModuleDefinition.AllowsIgnition"/> still accepts.
        /// </summary>
        static int RestartsLeft(EngineModuleDefinition engine, int ignitions)
        {
            if (engine.Restarts < 0)
            {
                return EngineStatus.Unlimited;
            }

            int left = 0;
            int next = ignitions < 1 ? 1 : ignitions;
            while (left < MaxCountedRestarts && engine.AllowsIgnition(next + left))
            {
                left++;
            }

            return left;
        }
    }
}

using System.Collections.Generic;

namespace Spatium.Core.Vehicles
{
    /// <summary>The reference <see cref="IVehicleModuleQuery"/> (module states read through their reader interfaces).</summary>
    public sealed class VehicleModuleQuery : IVehicleModuleQuery
    {
        readonly IPartCatalog _parts;

        public VehicleModuleQuery(IPartCatalog parts)
        {
            _parts = parts;
        }

        public bool IsIgnited(IEngineModuleReader engine) => engine.Ignited && !engine.FlamedOut;

        public bool HasEngine(PartDefinition part)
        {
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is EngineModuleDefinition)
                {
                    return true;
                }
            }

            return false;
        }

        public bool AnyEngineIgnited(IReadOnlyList<IPartReader> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                IReadOnlyList<IPartModuleReader> modules = parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is IEngineModuleReader engine && IsIgnited(engine))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool AnyEngineProducingThrust(IReadOnlyList<IPartReader> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                IReadOnlyList<IPartModuleReader> modules = parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is IEngineModuleReader engine && engine.CurrentThrust > 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool AnyEngineFiring(IReadOnlyList<IPartReader> parts, double commandedThrottle)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                IReadOnlyList<IPartModuleReader> modules = parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (!(modules[m] is IEngineModuleReader engine))
                    {
                        continue;
                    }

                    if (engine.Throttle > 0 || engine.CurrentThrust > 0)
                    {
                        return true;
                    }

                    if (commandedThrottle > 0 && (IsIgnited(engine) || Restartable(parts[i], m, engine)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool AnyEngineRestartable(IReadOnlyList<IPartReader> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                IReadOnlyList<IPartModuleReader> modules = parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is IEngineModuleReader engine && Restartable(parts[i], m, engine))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool IsClamped(IReadOnlyList<IPartReader> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                if (IsClamping(parts[i]))
                {
                    return true;
                }
            }

            return false;
        }

        public bool IsClamping(IPartReader part)
        {
            IReadOnlyList<IPartModuleReader> modules = part.Modules;
            for (int m = 0; m < modules.Count; m++)
            {
                if (modules[m] is ILaunchClampModuleReader clamp && !clamp.Released)
                {
                    return true;
                }
            }

            return false;
        }

        public double MinimumThrottle(IReadOnlyList<IPartReader> parts)
        {
            double minimum = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                IReadOnlyList<IPartModuleReader> modules = parts[i].Modules;
                for (int m = 0; m < modules.Count; m++)
                {
                    if (modules[m] is IEngineModuleReader engine && IsIgnited(engine) &&
                        _parts.Get(parts[i].DefinitionId).Modules[m] is EngineModuleDefinition definition &&
                        definition.MinThrottle > minimum)
                    {
                        minimum = definition.MinThrottle;
                    }
                }
            }

            return minimum;
        }

        public double EngineLevel(IPartReader part)
        {
            double level = 0;
            IReadOnlyList<IPartModuleReader> modules = part.Modules;
            for (int m = 0; m < modules.Count; m++)
            {
                if (modules[m] is IEngineModuleReader engine && engine.CurrentThrust > 0 && engine.Throttle > level)
                {
                    level = engine.Throttle;
                }
            }

            return level;
        }

        bool Restartable(IPartReader part, int module, IEngineModuleReader engine) =>
            !engine.Ignited && !engine.FlamedOut && engine.Ignitions > 0 &&
            _parts.Get(part.DefinitionId).Modules[module] is EngineModuleDefinition definition &&
            definition.AllowsIgnition(engine.Ignitions);
    }
}

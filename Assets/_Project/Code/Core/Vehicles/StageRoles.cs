using System.Collections.Generic;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// The reference <see cref="IStageRoles"/>. An authored role wins. The default is one table over the section an activation's
    /// engine sits in (the parts it carries until a decoupler cuts it off), first match:
    /// <list type="table">
    /// <item><term>a command module</term><description><c>CAPSULE</c></description></item>
    /// <item><term>landing legs</term><description><c>DESCENT</c></description></item>
    /// <item><term>launch clamps</term><description><c>BOOST</c></description></item>
    /// <item><term>otherwise</term><description>the engine's name, first word (<c>VACUUM</c>): launcher stages keep the engine's name</description></item>
    /// </list>
    /// An activation with no engine is <c>CAPSULE</c> when it holds a command module (its chutes: the capsule's own stage, gate S7's
    /// <c>S13 CAPSULE</c>), else (a separation, a release) named by its first part's name, first word. Words are cached per part
    /// definition (built once).
    /// </summary>
    public sealed class StageRoles : IStageRoles
    {
        public const string Capsule = "CAPSULE", Descent = "DESCENT", Boost = "BOOST";

        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IVehicleTopology _topology;
        readonly Dictionary<string, string> _words = new Dictionary<string, string>();

        public StageRoles(UniverseState universe, IPartCatalog parts, IVehicleTopology topology)
        {
            _universe = universe;
            _parts = parts;
            _topology = topology;
        }

        public string RoleOf(VehicleId vehicle, int activation) =>
            _universe.TryGetVehicle(vehicle, out VehicleState state) ? RoleOf(state, activation) : string.Empty;

        public string RoleOf(VehicleState vehicle, int activation)
        {
            if (vehicle == null || activation < 0 || activation >= vehicle.Stages.Count)
            {
                return string.Empty;
            }

            if (activation < vehicle.StageRoles.Count && !string.IsNullOrEmpty(vehicle.StageRoles[activation]))
            {
                return vehicle.StageRoles[activation];
            }

            int[] group = vehicle.Stages[activation];
            int engine = -1, first = -1;
            for (int i = 0; i < vehicle.Parts.Count && engine < 0; i++)
            {
                if (System.Array.IndexOf(group, vehicle.Parts[i].InstanceId) < 0)
                {
                    continue;
                }

                first = first < 0 ? i : first;
                if (Has<EngineModuleDefinition>(vehicle.Parts[i]))
                {
                    engine = i;
                }
            }

            if (engine < 0)
            {
                for (int i = 0; i < vehicle.Parts.Count; i++)
                {
                    if (System.Array.IndexOf(group, vehicle.Parts[i].InstanceId) >= 0 && Has<CommandModuleDefinition>(vehicle.Parts[i]))
                    {
                        return Capsule;
                    }
                }

                return first >= 0 ? Word(_parts.Get(vehicle.Parts[first].DefinitionId)) : string.Empty;
            }

            int[] section = _topology.Get(vehicle).Section;
            bool legs = false, clamps = false;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (section[i] != section[engine])
                {
                    continue;
                }

                if (Has<CommandModuleDefinition>(vehicle.Parts[i]))
                {
                    return Capsule;
                }

                legs |= Has<LandingLegModuleDefinition>(vehicle.Parts[i]);
                clamps |= Has<LaunchClampModuleDefinition>(vehicle.Parts[i]);
            }

            return legs ? Descent : clamps ? Boost : Word(_parts.Get(vehicle.Parts[engine].DefinitionId));
        }

        bool Has<T>(PartState part) where T : class, IPartModuleDefinition
        {
            PartDefinition definition = _parts.Get(part.DefinitionId);
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is T)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The definition name's first word, upper case ("Vacuum engine" → <c>VACUUM</c>), cached per definition.</summary>
        string Word(PartDefinition definition)
        {
            if (!_words.TryGetValue(definition.Id, out string word))
            {
                string name = definition.Name ?? string.Empty;
                int space = name.IndexOf(' ');
                word = (space > 0 ? name.Substring(0, space) : name).ToUpperInvariant();
                _words[definition.Id] = word;
            }

            return word;
        }
    }
}

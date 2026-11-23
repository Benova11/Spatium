namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Which stage a part flies with (UX living-vehicle §8.1: an RCS host or a thruster named by its stage, <c>S11 RETURN 400</c>): the activation
    /// whose engine sits in the part's section (the parts carried together until a decoupler cuts them off), and whether that section holds a
    /// command module (the capsule, which has no engine of its own).
    /// </summary>
    public readonly struct PartStage
    {
        public PartStage(int engineActivation, bool commandSection)
        {
            EngineActivation = engineActivation;
            CommandSection = commandSection;
        }

        /// <summary>The first activation lighting an engine in the part's section; −1 for none.</summary>
        public int EngineActivation { get; }

        /// <summary>The part's section holds a command module.</summary>
        public bool CommandSection { get; }
    }

    /// <summary>The stage a part flies with (<see cref="PartStage"/>).</summary>
    public interface IPartStages
    {
        /// <summary>The stage of the part <paramref name="partInstanceId"/> of <paramref name="vehicle"/>; (−1, false) for an unknown part.</summary>
        PartStage Of(VehicleState vehicle, int partInstanceId);
    }

    /// <summary>The reference <see cref="IPartStages"/>: the topology's sections against the activations' engines.</summary>
    public sealed class PartStages : IPartStages
    {
        readonly IPartCatalog _parts;
        readonly IVehicleTopology _topology;

        public PartStages(IPartCatalog parts, IVehicleTopology topology)
        {
            _parts = parts;
            _topology = topology;
        }

        public PartStage Of(VehicleState vehicle, int partInstanceId)
        {
            int index = vehicle == null ? -1 : vehicle.IndexOfPart(partInstanceId);
            if (index < 0)
            {
                return new PartStage(-1, false);
            }

            int[] section = _topology.Get(vehicle).Section;
            bool command = false;
            for (int i = 0; i < vehicle.Parts.Count && !command; i++)
            {
                command = section[i] == section[index] && Has<CommandModuleDefinition>(vehicle.Parts[i]);
            }

            for (int a = 0; a < vehicle.Stages.Count; a++)
            {
                int[] group = vehicle.Stages[a];
                for (int g = 0; g < group.Length; g++)
                {
                    int part = vehicle.IndexOfPart(group[g]);
                    if (part >= 0 && section[part] == section[index] && Has<EngineModuleDefinition>(vehicle.Parts[part]))
                    {
                        return new PartStage(a, command);
                    }
                }
            }

            return new PartStage(-1, command);
        }

        bool Has<T>(PartState part) where T : class, IPartModuleDefinition
        {
            var modules = _parts.Get(part.DefinitionId).Modules;
            for (int m = 0; m < modules.Count; m++)
            {
                if (modules[m] is T)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

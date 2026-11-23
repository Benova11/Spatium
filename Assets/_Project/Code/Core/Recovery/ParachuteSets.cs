using System;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Recovery
{
    /// <summary>
    /// Gathers a vehicle's parachute sets in deployment order (ascending <see cref="ParachuteModuleDefinition.Order"/>, then part
    /// order: deterministic) and answers the sequencing questions both the phase and the read-outs ask. Pure.
    /// </summary>
    public static class ParachuteSets
    {
        /// <summary>Fills <paramref name="into"/> (grown when short) with the vehicle's sets in order; returns how many.</summary>
        public static int Collect(VehicleState vehicle, IPartCatalog parts, ref ParachuteSet[] into)
        {
            int count = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (!(definition.Modules[m] is ParachuteModuleDefinition chute) || !(part.Modules[m] is ParachuteModuleState state))
                    {
                        continue;
                    }

                    if (count == into.Length)
                    {
                        Array.Resize(ref into, System.Math.Max(4, into.Length * 2));
                    }

                    // Insertion by order (stable: equal orders keep part order).
                    int k = count++;
                    while (k > 0 && into[k - 1].Definition.Order > chute.Order)
                    {
                        into[k] = into[k - 1];
                        k--;
                    }

                    into[k] = new ParachuteSet(i, m, chute, state);
                }
            }

            return count;
        }

        /// <summary>The first set still packed, or −1: the one the next deploy request (or the automatic rule) acts on.</summary>
        public static int NextPacked(ParachuteSet[] sets, int count)
        {
            for (int k = 0; k < count; k++)
            {
                if (sets[k].State.State == ParachuteCanopyState.Packed)
                {
                    return k;
                }
            }

            return -1;
        }
    }
}

using System.Collections.Generic;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Sheets
{
    /// <summary>One part of a sheet's plan: where it hangs, what it is for, which stage it leaves (or arrives) with, and — once sized — its structure.</summary>
    sealed class SheetSlot
    {
        public int Id, ParentId, Stage;
        public PartDefinition Template;
        public SheetPartRole Role;
        public string Node, ParentNode;
        public Vector3d Position;
        public SheetStructureEntry Sized;
    }

    /// <summary>
    /// A sheet's stack as laid out (<see cref="SheetStackPlanner"/>), top-down: the parts, each stage's engines and separation joint, the
    /// pad's release. The <see cref="SheetLoadSizer"/> fills in each part's structure; the builder assembles the vehicle from it.
    /// </summary>
    sealed class SheetPlan
    {
        public readonly List<SheetSlot> Slots = new List<SheetSlot>();
        public readonly List<List<int>> Engines = new List<List<int>>();
        public readonly List<int> Separators = new List<int>();
        public int BoosterMount = -1, Next = SheetVehicleBuilder.FirstStackInstance;

        public SheetSlot Find(int id)
        {
            for (int i = 0; i < Slots.Count; i++)
            {
                if (Slots[i].Id == id)
                {
                    return Slots[i];
                }
            }

            return null;
        }
    }

    /// <summary>What the sheet's rules read off a catalogue part (its modules).</summary>
    static class SheetParts
    {
        public static EngineModuleDefinition EngineOf(PartDefinition part)
        {
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is EngineModuleDefinition engine)
                {
                    return engine;
                }
            }

            throw new System.ArgumentException($"'{part.Id}' is not an engine.");
        }

        /// <summary>Whether the engine's mixture names a propellant it draws (a positive share of its mass flow).</summary>
        public static bool Burns(EngineModuleDefinition engine)
        {
            for (int p = 0; p < engine.Propellants.Count; p++)
            {
                if (engine.Propellants[p].MassFraction > 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool Has<T>(PartDefinition part)
        {
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is T)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The resources a part holds as loaded (its tanks, full), kg.</summary>
        public static double Contents(PartDefinition part)
        {
            double mass = 0;
            for (int m = 0; m < part.Modules.Count; m++)
            {
                if (part.Modules[m] is TankModuleDefinition tank)
                {
                    mass += tank.Capacity;
                }
            }

            return mass;
        }
    }
}

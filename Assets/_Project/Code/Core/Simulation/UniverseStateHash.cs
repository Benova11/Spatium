using System;
using Spatium.Core.Math;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Simulation
{
    /// <summary>
    /// A bit-exact FNV-1a hash of everything that evolves in a universe (time, step count, vehicle states, module states): the determinism
    /// proof the LongRun and the in-game scripted missions print per leg (moved from the tests, S6 T11, so both print the same hash).
    /// Diagnostic only; allocates.
    /// </summary>
    public static class UniverseStateHash
    {
        public static ulong Of(UniverseState universe)
        {
            ulong h = 14695981039346656037UL;
            h = Mix(h, universe.Time);
            h = Mix(h, universe.StepCount);
            for (int v = 0; v < universe.Vehicles.Count; v++)
            {
                VehicleState vehicle = universe.Vehicles[v];
                h = Mix(h, vehicle.Id.Value);
                h = Mix(h, vehicle.Position);
                h = Mix(h, vehicle.Velocity);
                h = Mix(h, vehicle.AngularVelocity);
                h = Mix(h, vehicle.Attitude.X);
                h = Mix(h, vehicle.Attitude.Y);
                h = Mix(h, vehicle.Attitude.Z);
                h = Mix(h, vehicle.Attitude.W);
                h = Mix(h, (int)vehicle.Situation);
                h = Mix(h, vehicle.CurrentStage);
                for (int p = 0; p < vehicle.Parts.Count; p++)
                {
                    PartState part = vehicle.Parts[p];
                    h = Mix(h, part.InstanceId);
                    for (int m = 0; m < part.Modules.Count; m++)
                    {
                        if (part.Modules[m] is TankModuleState tank)
                        {
                            h = Mix(h, tank.Amount);
                        }
                        else if (part.Modules[m] is EngineModuleState engine)
                        {
                            h = Mix(h, engine.Throttle);
                            h = Mix(h, engine.GimbalX);
                            h = Mix(h, engine.GimbalY);
                            h = Mix(h, engine.Ignited ? 1 : 0);
                        }
                        else if (part.Modules[m] is Spatium.Core.Vehicles.ISystemStateCapture systems)
                        {
                            // M6: batteries, stores, cabins (their numbers as the forecast captures them).
                            var numbers = new double[16];
                            int count = systems.Capture(numbers, 0);
                            for (int k = 0; k < count; k++)
                            {
                                h = Mix(h, numbers[k]);
                            }
                        }
                        else if (part.Modules[m] is Spatium.Core.Vehicles.DeployableModuleState deployable)
                        {
                            h = Mix(h, deployable.Extension);
                            h = Mix(h, deployable.ChangedAt);
                            h = Mix(h, (int)deployable.Target);
                        }
                    }
                }

                var memory = new double[16];
                int used = vehicle.Systems.Capture(memory, 0);
                for (int k = 0; k < used; k++)
                {
                    h = Mix(h, memory[k]);
                }
            }

            return h;
        }

        static ulong Mix(ulong h, Vector3d v) => Mix(Mix(Mix(h, v.X), v.Y), v.Z);

        static ulong Mix(ulong h, double d) => Mix(h, BitConverter.DoubleToInt64Bits(d));

        static ulong Mix(ulong h, long value)
        {
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    h ^= (byte)(value >> (8 * i));
                    h *= 1099511628211UL;
                }

                return h;
            }
        }
    }
}

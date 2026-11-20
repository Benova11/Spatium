using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Plays the vehicle's remaining activations forward on paper: engines burning now form the first stage; each later
    /// activation that ignites engines forms the next. A stage carries every part not yet dropped when it lights (a
    /// section is dropped by the activation that fires the decoupler cutting it off), burns its sections' propellant at
    /// full throttle until the first propellant runs out (as <see cref="VehicleTelemetry"/> does), and leaves the rest
    /// for later stages. Δv is the rocket equation with the engines' combined vacuum exhaust velocity.
    /// </summary>
    public sealed class StageStack : IStageStack
    {
        const int NotDropped = int.MaxValue;
        const int Never = int.MinValue;

        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IVehicleTopology _topology;

        // Scratch buffers, grown on demand and reused (no per-frame garbage once warm).
        int[] _dropAt = new int[16];      // per section: the activation that drops it
        int[] _key = new int[16];         // per part: the stage key of its engine (−1 burning now), Never if none
        int[] _keys = new int[8];         // distinct stage keys, ascending
        double[] _amount = new double[8]; // propellant pools, one per (section, resource)
        double[] _capacity = new double[8];
        int[] _poolSection = new int[8];
        ResourceId[] _poolResource = new ResourceId[8];
        int _pools;

        public StageStack(UniverseState universe, IPartCatalog parts, IVehicleTopology topology)
        {
            _universe = universe;
            _parts = parts;
            _topology = topology;
        }

        public int Compute(VehicleId id, StageSummary[] into)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || into.Length == 0)
            {
                return 0;
            }

            VehicleTopologyCache topology = _topology.Get(vehicle);
            int n = vehicle.Parts.Count;
            Ensure(ref _key, n);
            Ensure(ref _dropAt, n);
            ComputeDrops(vehicle, topology);
            int keyCount = ComputeKeys(vehicle);
            BuildPools(vehicle, topology.Section);

            int written = 0;
            for (int k = 0; k < keyCount && written < into.Length; k++)
            {
                into[written++] = Burn(vehicle, topology.Section, _keys[k]);
            }

            return written;
        }

        public int ActivationOf(VehicleId id, int partInstanceId)
        {
            return _universe.TryGetVehicle(id, out VehicleState vehicle) ? ActivationOf(vehicle, partInstanceId) : -1;
        }

        public StageActivation Next(VehicleId id)
        {
            if (!_universe.TryGetVehicle(id, out VehicleState vehicle) || vehicle.CurrentStage >= vehicle.Stages.Count)
            {
                return new StageActivation(-1, false, false, false);
            }

            int[] group = vehicle.Stages[vehicle.CurrentStage];
            bool ignites = false, separates = false, releases = false;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                if (System.Array.IndexOf(group, part.InstanceId) < 0)
                {
                    continue;
                }

                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    IPartModuleDefinition module = definition.Modules[m];
                    ignites |= module is EngineModuleDefinition;
                    separates |= module is DecouplerModuleDefinition && part.Modules[m] is DecouplerModuleState d && !d.Fired;
                    releases |= module is LaunchClampModuleDefinition && part.Modules[m] is LaunchClampModuleState c && !c.Released;
                }
            }

            return new StageActivation(vehicle.CurrentStage, ignites, separates, releases, separates && DropsRunningEngine(vehicle));
        }

        /// <summary>Does the next activation drop a section holding a lit engine?</summary>
        bool DropsRunningEngine(VehicleState vehicle)
        {
            VehicleTopologyCache topology = _topology.Get(vehicle);
            Ensure(ref _dropAt, vehicle.Parts.Count);
            ComputeDrops(vehicle, topology);
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_dropAt[topology.Section[i]] != vehicle.CurrentStage)
                {
                    continue;
                }

                for (int m = 0; m < vehicle.Parts[i].Modules.Count; m++)
                {
                    if (vehicle.Parts[i].Modules[m] is EngineModuleState engine && engine.Ignited)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        static int ActivationOf(VehicleState vehicle, int partInstanceId)
        {
            for (int s = 0; s < vehicle.Stages.Count; s++)
            {
                if (System.Array.IndexOf(vehicle.Stages[s], partInstanceId) >= 0)
                {
                    return s;
                }
            }

            return -1;
        }

        /// <summary>Per section, the activation that drops it (nested sections drop with their parent's cut).</summary>
        void ComputeDrops(VehicleState vehicle, VehicleTopologyCache topology)
        {
            int[] section = topology.Section;
            int[] parent = topology.ParentIndex;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                _dropAt[section[i]] = NotDropped;
            }

            // Parents come first, so a section's parent section is resolved before it.
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                int p = parent[i];
                if (p < 0 || section[p] == section[i])
                {
                    continue;
                }

                // i opens a section: the cut is a child-side decoupler on i, or a parent-side one on p.
                PartState cut = HasDecoupler(vehicle.Parts[i], DecouplerSide.Child) ? vehicle.Parts[i] : vehicle.Parts[p];
                int activation = ActivationOf(vehicle, cut.InstanceId);
                int own = activation >= vehicle.CurrentStage ? activation : NotDropped;
                int inherited = _dropAt[section[p]];
                _dropAt[section[i]] = own < inherited ? own : inherited;
            }
        }

        /// <summary>Each engine's stage key (−1 = burning now, else the activation that lights it); the distinct keys, sorted.</summary>
        int ComputeKeys(VehicleState vehicle)
        {
            int count = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                _key[i] = Never;
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (!(definition.Modules[m] is EngineModuleDefinition) || !(part.Modules[m] is EngineModuleState engine))
                    {
                        continue;
                    }

                    int activation = ActivationOf(vehicle, part.InstanceId);
                    if (engine.Ignited)
                    {
                        _key[i] = -1;
                    }
                    else if (activation >= vehicle.CurrentStage)
                    {
                        _key[i] = activation;
                    }
                }

                if (_key[i] != Never && System.Array.IndexOf(_keys, _key[i], 0, count) < 0)
                {
                    Ensure(ref _keys, count + 1);
                    int at = count++;
                    while (at > 0 && _keys[at - 1] > _key[i])
                    {
                        _keys[at] = _keys[at - 1];
                        at--;
                    }

                    _keys[at] = _key[i];
                }
            }

            return count;
        }

        void BuildPools(VehicleState vehicle, int[] section)
        {
            _pools = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is TankModuleDefinition tank && part.Modules[m] is TankModuleState state)
                    {
                        int pool = Pool(section[i], tank.Resource);
                        _amount[pool] += state.Amount;
                        _capacity[pool] += tank.Capacity;
                    }
                }
            }
        }

        int Pool(int section, ResourceId resource)
        {
            for (int p = 0; p < _pools; p++)
            {
                if (_poolSection[p] == section && _poolResource[p] == resource)
                {
                    return p;
                }
            }

            Ensure(ref _amount, _pools + 1);
            Ensure(ref _capacity, _pools + 1);
            Ensure(ref _poolSection, _pools + 1);
            Ensure(ref _poolResource, _pools + 1);
            _poolSection[_pools] = section;
            _poolResource[_pools] = resource;
            _amount[_pools] = 0;
            _capacity[_pools] = 0;
            return _pools++;
        }

        int FindPool(int section, ResourceId resource)
        {
            for (int p = 0; p < _pools; p++)
            {
                if (_poolSection[p] == section && _poolResource[p] == resource)
                {
                    return p;
                }
            }

            return -1;
        }

        StageSummary Burn(VehicleState vehicle, int[] section, int key)
        {
            // Mass when the stage lights: every part whose section is still attached, dry plus remaining propellant.
            double mass = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_dropAt[section[i]] > key)
                {
                    mass += _parts.Get(vehicle.Parts[i].DefinitionId).DryMass;
                }
            }

            for (int p = 0; p < _pools; p++)
            {
                if (_dropAt[_poolSection[p]] > key)
                {
                    mass += _amount[p];
                }
            }

            // The stage's engines, their flow and thrust; the first to exhaust a propellant ends the burn.
            double massFlow = 0, thrust = 0, burnTime = double.PositiveInfinity;
            string engineName = null;
            int activation = key;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_key[i] != key || !(_dropAt[section[i]] > key))
                {
                    continue;
                }

                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (!(definition.Modules[m] is EngineModuleDefinition engine))
                    {
                        continue;
                    }

                    engineName ??= definition.Name;
                    if (activation < 0)
                    {
                        activation = ActivationOf(vehicle, part.InstanceId);
                    }

                    massFlow += EnginePerformance.MassFlow(engine, 1);
                    thrust += engine.VacuumThrust;
                    for (int r = 0; r < engine.Propellants.Count; r++)
                    {
                        PropellantRatio propellant = engine.Propellants[r];
                        double demand = Demand(vehicle, section, key, section[i], propellant.Resource);
                        int pool = FindPool(section[i], propellant.Resource);
                        double available = pool >= 0 ? _amount[pool] : 0;
                        double time = demand > 0 ? available / demand : double.PositiveInfinity;
                        if (time < burnTime)
                        {
                            burnTime = time;
                        }
                    }
                }
            }

            if (double.IsPositiveInfinity(burnTime))
            {
                burnTime = 0;
            }

            double fraction = PropellantFraction(vehicle, section, key);
            Consume(vehicle, section, key, burnTime);

            double burned = massFlow * burnTime;
            double deltaV = 0;
            if (burned > 0 && massFlow > 0)
            {
                deltaV = burned < mass ? thrust / massFlow * System.Math.Log(mass / (mass - burned)) : double.PositiveInfinity;
            }

            return new StageSummary(activation, engineName ?? string.Empty, key < 0, fraction, deltaV, burnTime, massFlow > 0 ? thrust / massFlow : 0.0);
        }

        /// <summary>Mass flow of <paramref name="resource"/> drawn from <paramref name="fromSection"/> by the stage's engines, kg/s.</summary>
        double Demand(VehicleState vehicle, int[] section, int key, int fromSection, ResourceId resource)
        {
            double demand = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_key[i] != key || section[i] != fromSection)
                {
                    continue;
                }

                PartDefinition definition = _parts.Get(vehicle.Parts[i].DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine)
                    {
                        for (int r = 0; r < engine.Propellants.Count; r++)
                        {
                            if (engine.Propellants[r].Resource == resource)
                            {
                                demand += EnginePerformance.MassFlow(engine, 1) * engine.Propellants[r].MassFraction;
                            }
                        }
                    }
                }
            }

            return demand;
        }

        void Consume(VehicleState vehicle, int[] section, int key, double burnTime)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_key[i] != key || !(_dropAt[section[i]] > key))
                {
                    continue;
                }

                PartDefinition definition = _parts.Get(vehicle.Parts[i].DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is EngineModuleDefinition engine)
                    {
                        for (int r = 0; r < engine.Propellants.Count; r++)
                        {
                            int pool = FindPool(section[i], engine.Propellants[r].Resource);
                            if (pool >= 0)
                            {
                                double used = EnginePerformance.MassFlow(engine, 1) * engine.Propellants[r].MassFraction * burnTime;
                                _amount[pool] = System.Math.Max(0, _amount[pool] - used);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>Propellant the stage's engines burn, left in their sections over capacity (before this stage burns).</summary>
        double PropellantFraction(VehicleState vehicle, int[] section, int key)
        {
            double amount = 0, capacity = 0;
            for (int p = 0; p < _pools; p++)
            {
                if (StageDraws(vehicle, section, key, _poolSection[p], _poolResource[p]))
                {
                    amount += _amount[p];
                    capacity += _capacity[p];
                }
            }

            return capacity > 0 ? amount / capacity : 0;
        }

        bool StageDraws(VehicleState vehicle, int[] section, int key, int poolSection, ResourceId resource)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_key[i] == key && section[i] == poolSection && _dropAt[section[i]] > key)
                {
                    PartDefinition definition = _parts.Get(vehicle.Parts[i].DefinitionId);
                    for (int m = 0; m < definition.Modules.Count; m++)
                    {
                        if (definition.Modules[m] is EngineModuleDefinition engine)
                        {
                            for (int r = 0; r < engine.Propellants.Count; r++)
                            {
                                if (engine.Propellants[r].Resource == resource)
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
            }

            return false;
        }

        bool HasDecoupler(PartState part, DecouplerSide side)
        {
            PartDefinition definition = _parts.Get(part.DefinitionId);
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is DecouplerModuleDefinition decoupler && decoupler.StaysWith == side)
                {
                    return true;
                }
            }

            return false;
        }

        static void Ensure<T>(ref T[] buffer, int size)
        {
            if (buffer.Length < size)
            {
                System.Array.Resize(ref buffer, System.Math.Max(size, buffer.Length * 2));
            }
        }
    }
}

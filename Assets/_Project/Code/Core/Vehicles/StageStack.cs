using Spatium.Core.Math;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;

namespace Spatium.Core.Vehicles
{
    /// <summary>
    /// Plays the vehicle's remaining activations forward on paper: engines lit before form the first stage — running,
    /// shut down with a restart left (counted as relit at full throttle), or spent (flamed out, or out of restarts: they
    /// contribute nothing and the stage's <see cref="StageSummary.Condition"/> says why); each later activation that
    /// ignites engines forms the next. A stage carries every part not yet dropped when it lights (a
    /// section is dropped by the activation that fires the decoupler cutting it off), burns its sections' propellant at
    /// full throttle until the first propellant runs out (as <see cref="VehicleTelemetry"/> does), and leaves the rest
    /// for later stages. Δv is the rocket equation with the engines' combined effective exhaust velocity ΣF/Σṁ at the
    /// stage's ambient pressure (<see cref="IStageAmbient"/>; vacuum for a vehicle in the universe), each engine at full
    /// throttle capped by its thrust limit. <see cref="Compute(VehicleState, IStageAmbient, StageSummary[])"/> is the
    /// design-time entry point the assembly screen uses on a vehicle it never adds to the universe. Not thread-safe (shared
    /// scratch buffers): one thread — the main thread — per instance.
    /// <para><b>Shells jettisoned inside a burn.</b> An activation that ignites nothing and only drops shells — sections cut
    /// off by a decoupler on a shared plane (a fairing or shroud standing on the plane it encloses; its node faces the same
    /// way as the node it stands on) holding no engine — and that comes after a burning stage's ignition and before the
    /// next ignition, with no separation in between, is taken at that ignition when the burn is not yet lit: in flight the
    /// shell goes early in the burn (the ascent program drops it as soon as the air allows), so the burn does not carry it.
    /// Once the burn is lit, a shell still attached is carried until it actually goes. A separation that drops an
    /// engine, or a stack separation of anything else (a payload), ends the scan: it happens after the burn.</para>
    /// <para><b>A lift-off in progress</b> (<see cref="Flight.StagingState.ReleaseActivation"/> pending, UX gate B5): the departing stage's
    /// figures are those of the vehicle without what the release leaves on the ground — its mass, propellant and held engines are not
    /// carried — and the stage left behind is listed first (below it) with its propellant and no Δv, until the release fires.</para>
    /// </summary>
    public sealed class StageStack : IStageStack, IStageActivations
    {
        const int NotDropped = int.MaxValue;
        const int Never = int.MinValue;
        const int LeftBehind = int.MinValue + 1; // a section a pending lift-off's release leaves on the ground

        readonly UniverseState _universe;
        readonly IPartCatalog _parts;
        readonly IVehicleTopology _topology;

        // Scratch buffers, grown on demand and reused (no per-frame garbage once warm).
        int[] _dropAt = new int[16];      // per section: the activation that drops it
        int[] _cutBy = new int[16];       // per section: the activation of its own cut (NotDropped when it only inherits)
        bool[] _shell = new bool[16];     // per section: its cut is a shared-plane decoupler (a fairing or shroud)
        bool[] _engines = new bool[16];   // per section: it holds an engine
        int[] _key = new int[16];         // per part: the stage key of its engine (−1 lit before), Never if none
        bool[] _thrusts = new bool[16];   // per part: its engine counts at full throttle (running, restartable or not lit yet)
        StageEngineCondition[] _condition = new StageEngineCondition[16];
        int[] _restarts = new int[16];    // per part: relights left after the next shutdown, −1 unlimited
        readonly StageSummary[] _total = new StageSummary[16];
        int[] _keys = new int[8];         // distinct stage keys, ascending
        double[] _amount = new double[8]; // propellant pools, one per (section, resource)
        double[] _capacity = new double[8];
        double[] _initial = new double[8]; // pool amounts before a drain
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
            return _universe.TryGetVehicle(id, out VehicleState vehicle) ? Compute(vehicle, VacuumStageAmbient.Instance, into) : 0;
        }

        public int Compute(VehicleState vehicle, IStageAmbient ambient, StageSummary[] into)
        {
            if (vehicle == null || into.Length == 0)
            {
                return 0;
            }

            int keyCount = Prepare(vehicle, out int[] section);
            int written = 0;
            if (LeaveBehind(vehicle, section, out StageSummary behind))
            {
                into[written++] = behind;
            }

            for (int k = 0; k < keyCount && written < into.Length; k++)
            {
                into[written++] = Burn(vehicle, section, _keys[k], ambient.PressureFor(_keys[k]));
            }

            return written;
        }

        public void DrainThrough(VehicleState vehicle, int lastActivation)
        {
            int keyCount = Prepare(vehicle, out int[] section);
            Ensure(ref _initial, _pools);
            System.Array.Copy(_amount, _initial, _pools);
            for (int k = 0; k < keyCount && _keys[k] <= lastActivation; k++)
            {
                // Burn time and flow do not depend on the ambient pressure: only thrust does.
                Burn(vehicle, section, _keys[k], 0);
            }

            // Each pool's remainder back into its tanks, in proportion to their content (as IPropellantSource draws).
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is TankModuleDefinition tank && part.Modules[m] is TankModuleState state)
                    {
                        int pool = FindPool(section[i], tank.Resource);
                        state.Amount = _initial[pool] > 0 ? state.Amount * (_amount[pool] / _initial[pool]) : state.Amount;
                    }
                }
            }

            vehicle.InvalidateMass();
        }

        /// <summary>
        /// A lift-off waiting on its release: marks the sections the release drops as left behind (not carried by any stage) and gives the
        /// stage left on the ground as a row — its first engine's activation and name, its propellant over capacity, no Δv; false otherwise.
        /// </summary>
        bool LeaveBehind(VehicleState vehicle, int[] section, out StageSummary behind)
        {
            behind = default;
            int release = vehicle.Staging.ReleaseActivation;
            if (release < 0 || release != vehicle.CurrentStage)
            {
                return false;
            }

            // The released sections' engine first: only a release that leaves an engine behind is read as a lift-off view (a release of
            // engineless sections changes nothing here — their mass stays in the figures).
            int activation = -1;
            string name = null;
            for (int i = 0; i < vehicle.Parts.Count && activation < 0; i++)
            {
                if (_dropAt[section[i]] == release && HasEngine(vehicle.Parts[i]))
                {
                    activation = ActivationOf(vehicle, vehicle.Parts[i].InstanceId);
                    name = _parts.Get(vehicle.Parts[i].DefinitionId).Name;
                }
            }

            if (activation < 0)
            {
                return false;
            }

            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_dropAt[section[i]] == release)
                {
                    _dropAt[section[i]] = LeftBehind;
                }
            }

            double amount = 0, capacity = 0;
            for (int p = 0; p < _pools; p++)
            {
                if (_dropAt[_poolSection[p]] == LeftBehind)
                {
                    amount += _amount[p];
                    capacity += _capacity[p];
                }
            }

            behind = new StageSummary(activation, name ?? string.Empty, false, capacity > 0 ? amount / capacity : 0, 0, 0, 0,
                StageEngineCondition.OutOfRestarts, 0);
            return true;
        }

        /// <summary>Sizes the scratch buffers and runs the drops, keys and pools for <paramref name="vehicle"/>; returns the key count.</summary>
        int Prepare(VehicleState vehicle, out int[] section)
        {
            VehicleTopologyCache topology = _topology.Get(vehicle);
            int n = vehicle.Parts.Count;
            Ensure(ref _key, n);
            Ensure(ref _thrusts, n);
            Ensure(ref _condition, n);
            Ensure(ref _restarts, n);
            Ensure(ref _dropAt, n);
            ComputeDrops(vehicle, topology);
            int keyCount = ComputeKeys(vehicle);
            MoveShellsIntoBurns(vehicle, topology.Section, keyCount);
            BuildPools(vehicle, topology.Section);
            section = topology.Section;
            return keyCount;
        }

        public void DropActivations(VehicleState vehicle, int[] into)
        {
            Prepare(vehicle, out _);
            VehicleTopologyCache topology = _topology.Get(vehicle);
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                int drop = _dropAt[topology.Section[i]];
                into[i] = drop == NotDropped ? int.MaxValue : drop;
            }
        }

        public double TotalDeltaV(VehicleId id)
        {
            int count = Compute(id, _total);
            double total = 0;
            for (int k = 0; k < count; k++)
            {
                if (_total[k].CanFire && !double.IsInfinity(_total[k].DeltaV))
                {
                    total += _total[k].DeltaV;
                }
            }

            return total;
        }

        public int ActivationOf(VehicleId id, int partInstanceId)
        {
            return _universe.TryGetVehicle(id, out VehicleState vehicle) ? ActivationOf(vehicle, partInstanceId) : -1;
        }

        public StageActivation Next(VehicleId id)
        {
            return _universe.TryGetVehicle(id, out VehicleState vehicle) ? Describe(vehicle, vehicle.CurrentStage) : new StageActivation(-1, false, false, false);
        }

        public StageActivation Describe(VehicleState vehicle, int activation)
        {
            if (vehicle == null || activation < vehicle.CurrentStage || activation >= vehicle.Stages.Count)
            {
                return new StageActivation(-1, false, false, false);
            }

            int[] group = vehicle.Stages[activation];
            bool ignites = false, separates = false, releases = false, chutes = false;
            double spool = 0;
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
                    if (module is EngineModuleDefinition engine)
                    {
                        ignites = true;
                        spool = System.Math.Max(spool, engine.SpoolTime);
                    }

                    separates |= module is DecouplerModuleDefinition && part.Modules[m] is DecouplerModuleState d && !d.Fired;
                    releases |= module is LaunchClampModuleDefinition && part.Modules[m] is LaunchClampModuleState c && !c.Released;
                    chutes |= module is ParachuteModuleDefinition;
                }
            }

            int dropped = -1;
            double droppedMass = 0;
            bool running = separates && Dropped(vehicle, activation, out dropped, out droppedMass);
            return new StageActivation(activation, ignites, separates, releases, running, dropped, spool, chutes, droppedMass);
        }

        /// <summary>
        /// The propulsive stage <paramref name="activation"/> drops (<paramref name="stage"/>: the activation of an engine in a
        /// section it cuts off; −1 for none), the mass it cuts off (<paramref name="mass"/>: dry plus tank contents, kg) and whether an
        /// engine it drops is lit now.
        /// </summary>
        bool Dropped(VehicleState vehicle, int activation, out int stage, out double mass)
        {
            VehicleTopologyCache topology = _topology.Get(vehicle);
            Ensure(ref _dropAt, vehicle.Parts.Count);
            ComputeDrops(vehicle, topology);
            stage = -1;
            mass = 0;
            bool lit = false;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_dropAt[topology.Section[i]] != activation)
                {
                    continue;
                }

                mass += _parts.Get(vehicle.Parts[i].DefinitionId).DryMass;
                for (int m = 0; m < vehicle.Parts[i].Modules.Count; m++)
                {
                    if (vehicle.Parts[i].Modules[m] is TankModuleState tank)
                    {
                        mass += tank.Amount;
                    }

                    if (vehicle.Parts[i].Modules[m] is EngineModuleState engine)
                    {
                        lit |= engine.Ignited;
                        if (stage < 0)
                        {
                            stage = ActivationOf(vehicle, vehicle.Parts[i].InstanceId);
                        }
                    }
                }
            }

            return lit;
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
            int n = vehicle.Parts.Count;
            Ensure(ref _cutBy, n);
            Ensure(ref _shell, n);
            for (int i = 0; i < n; i++)
            {
                _dropAt[section[i]] = NotDropped;
                _cutBy[section[i]] = NotDropped;
                _shell[section[i]] = false;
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
                _cutBy[section[i]] = own;
                _shell[section[i]] = OnSharedPlane(vehicle.Parts[i], vehicle.Parts[p]);
            }
        }

        /// <summary>
        /// Moves the drops of shells jettisoned inside a burn (the rule in the class summary) to the burn's ignition key;
        /// runs after <see cref="ComputeDrops"/> and <see cref="ComputeKeys"/>.
        /// </summary>
        void MoveShellsIntoBurns(VehicleState vehicle, int[] section, int keyCount)
        {
            int n = vehicle.Parts.Count;
            Ensure(ref _engines, n);
            for (int i = 0; i < n; i++)
            {
                _engines[section[i]] = false;
            }

            for (int i = 0; i < n; i++)
            {
                _engines[section[i]] |= HasEngine(vehicle.Parts[i]);
            }

            for (int k = 0; k < keyCount; k++)
            {
                int key = _keys[k];
                // Only burns not yet lit: once a burn is lit, a shell still attached is carried (an honest Δv for a pilot who has
                // not jettisoned it; the figure steps up when it goes).
                if (key < 0 || !Burns(vehicle, key))
                {
                    continue;
                }

                int next = k + 1 < keyCount ? _keys[k + 1] : int.MaxValue;
                for (int a = key < 0 ? vehicle.CurrentStage : key + 1; a < next && a < vehicle.Stages.Count; a++)
                {
                    bool drops = false, shellsOnly = true;
                    for (int i = 0; i < n && shellsOnly; i++)
                    {
                        int s = section[i];
                        if (_dropAt[s] != a)
                        {
                            continue;
                        }

                        drops = true;
                        shellsOnly = !_engines[s] && (_cutBy[s] != a || _shell[s]);
                    }

                    if (!shellsOnly)
                    {
                        break;
                    }

                    if (!drops)
                    {
                        continue;
                    }

                    for (int i = 0; i < n; i++)
                    {
                        if (_dropAt[section[i]] == a)
                        {
                            _dropAt[section[i]] = key;
                        }
                    }
                }
            }
        }

        /// <summary>Does the stage of <paramref name="key"/> have an engine that thrusts?</summary>
        bool Burns(VehicleState vehicle, int key)
        {
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_key[i] == key && _thrusts[i])
                {
                    return true;
                }
            }

            return false;
        }

        bool HasEngine(PartState part)
        {
            PartDefinition definition = _parts.Get(part.DefinitionId);
            for (int m = 0; m < definition.Modules.Count; m++)
            {
                if (definition.Modules[m] is EngineModuleDefinition)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Is <paramref name="child"/> attached on a shared plane: its node facing the same way as the parent's node it stands on?</summary>
        bool OnSharedPlane(PartState child, PartState parent) =>
            _parts.Get(child.DefinitionId).TryGetAttachNode(child.AttachNodeId, out AttachNodeDefinition own)
            && _parts.Get(parent.DefinitionId).TryGetAttachNode(child.ParentAttachNodeId, out AttachNodeDefinition node)
            && Vector3d.Dot(own.Direction, node.Direction) > 0.5;

        /// <summary>
        /// Each engine's stage key (−1 = lit before, else the activation that lights it), whether it counts and its condition;
        /// the distinct keys, sorted.
        /// </summary>
        int ComputeKeys(VehicleState vehicle)
        {
            int count = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                _key[i] = Never;
                _thrusts[i] = false;
                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (!(definition.Modules[m] is EngineModuleDefinition engineDefinition) || !(part.Modules[m] is EngineModuleState engine))
                    {
                        continue;
                    }

                    int activation = ActivationOf(vehicle, part.InstanceId);
                    _restarts[i] = RestartsLeft(engineDefinition, engine.Ignitions);
                    if (engine.Ignited)
                    {
                        Set(i, -1, true, StageEngineCondition.Running);
                    }
                    else if (engine.Ignitions > 0)
                    {
                        // Lit before: a shutdown with a restart left still belongs to its stage; a spent engine is listed, inert.
                        if (engine.FlamedOut)
                        {
                            Set(i, -1, false, StageEngineCondition.FlamedOut);
                        }
                        else if (engineDefinition.AllowsIgnition(engine.Ignitions))
                        {
                            Set(i, -1, true, StageEngineCondition.ShutDown);
                        }
                        else
                        {
                            Set(i, -1, false, StageEngineCondition.OutOfRestarts);
                        }
                    }
                    else if (activation >= vehicle.CurrentStage)
                    {
                        Set(i, activation, true, StageEngineCondition.Ready);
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

        void Set(int part, int key, bool thrusts, StageEngineCondition condition)
        {
            _key[part] = key;
            _thrusts[part] = thrusts;
            _condition[part] = condition;
        }

        /// <summary>Relights the engine's rule still allows after its next shutdown (before the first light, its full count); −1 unlimited.</summary>
        static int RestartsLeft(EngineModuleDefinition engine, int ignitions) =>
            engine.Restarts < 0 ? -1 : System.Math.Max(0, engine.Restarts - System.Math.Max(1, ignitions) + 1);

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

        StageSummary Burn(VehicleState vehicle, int[] section, int key, double pressure)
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

            double dryMass = mass;

            for (int p = 0; p < _pools; p++)
            {
                if (_dropAt[_poolSection[p]] > key)
                {
                    mass += _amount[p];
                }
            }

            // The stage's engines, their flow and thrust; the first to exhaust a propellant ends the burn.
            double massFlow = 0, thrust = 0, burnTime = double.PositiveInfinity, spool = 0;
            string engineName = null;
            int activation = key;
            bool burning = false;
            StageEngineCondition condition = StageEngineCondition.FlamedOut;
            int restarts = int.MaxValue;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_key[i] != key || !(_dropAt[section[i]] > key))
                {
                    continue;
                }

                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                engineName ??= definition.Name;
                if (activation < 0)
                {
                    activation = ActivationOf(vehicle, part.InstanceId);
                }

                burning |= _condition[i] == StageEngineCondition.Running;
                condition = _condition[i] < condition ? _condition[i] : condition;
                if (!_thrusts[i])
                {
                    continue;
                }

                if (_restarts[i] >= 0 && _restarts[i] < restarts)
                {
                    restarts = _restarts[i];
                }

                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (!(definition.Modules[m] is EngineModuleDefinition engine))
                    {
                        continue;
                    }

                    double throttle = Throttle(part, m, engine);
                    spool = System.Math.Max(spool, engine.SpoolTime);
                    massFlow += EnginePerformance.MassFlow(engine, throttle);
                    thrust += EnginePerformance.Thrust(engine, throttle, pressure);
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

            return new StageSummary(activation, engineName ?? string.Empty, burning, fraction, deltaV, burnTime, massFlow > 0 ? thrust / massFlow : 0.0,
                condition, restarts == int.MaxValue ? (condition == StageEngineCondition.OutOfRestarts ? 0 : -1) : restarts,
                thrust, massFlow, mass, burned < mass ? mass - burned : 0, dryMass, spool);
        }

        /// <summary>Mass flow of <paramref name="resource"/> drawn from <paramref name="fromSection"/> by the stage's engines, kg/s.</summary>
        double Demand(VehicleState vehicle, int[] section, int key, int fromSection, ResourceId resource)
        {
            double demand = 0;
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (_key[i] != key || !_thrusts[i] || section[i] != fromSection)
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
                                demand += EnginePerformance.MassFlow(engine, Throttle(vehicle.Parts[i], m, engine)) * engine.Propellants[r].MassFraction;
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
                if (_key[i] != key || !_thrusts[i] || !(_dropAt[section[i]] > key))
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
                                double used = EnginePerformance.MassFlow(engine, Throttle(vehicle.Parts[i], m, engine)) * engine.Propellants[r].MassFraction * burnTime;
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
                if (_key[i] == key && _thrusts[i] && section[i] == poolSection && _dropAt[section[i]] > key)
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

        /// <summary>The full throttle the engine runs at: 1, capped by its thrust limit (the limiter rule's one home).</summary>
        static double Throttle(PartState part, int module, EngineModuleDefinition engine) =>
            EnginePerformance.LimitedThrottle(engine, 1, part.Modules[module] is EngineModuleState state ? state.ThrustLimit : 1);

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

using System.Collections.Generic;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignStagePerformance"/>: the design's vehicle through the flight's <see cref="IStageStack"/>
    /// three times — under each stage's condition, in vacuum, at the launch surface. Stages up to and including the clamp
    /// release (without clamps: the first ignition) fire on the pad; the others in flight. A stage under
    /// <see cref="StageConditionKind.Ascent"/> takes its vacuum Δv less <see cref="IStageConditionResolver.BackPressureLoss"/>
    /// along the reference ascent, with its engines' exit area from the vacuum and surface runs (thrust is linear in the
    /// ambient pressure, F = F_vac − p·A); its burnout TWR is at the ascent's pressure at burnout. Masses come from the
    /// flight's mass model (<see cref="IMassProperties"/>; dry = the same vehicle with its tanks emptied). Main thread only:
    /// it holds scratch buffers.
    /// </summary>
    public sealed class DesignStagePerformance : IDesignStagePerformance
    {
        readonly IDesignVehicleBuilder _builder;
        readonly IStageStack _stack;
        readonly IMassProperties _mass;
        readonly IEnginePropellantCheck _propellant;
        readonly IStageConditionResolver _conditions;
        readonly IStageActionTable _actions;
        readonly IPartCatalog _parts;

        StageSummary[] _configured = new StageSummary[8], _vacuum = new StageSummary[8], _seaLevel = new StageSummary[8];

        public DesignStagePerformance(IDesignVehicleBuilder builder, IStageStack stack, IMassProperties mass, IEnginePropellantCheck propellant,
            IStageConditionResolver conditions, IStageActionTable actions, IPartCatalog parts)
        {
            _builder = builder;
            _stack = stack;
            _mass = mass;
            _propellant = propellant;
            _conditions = conditions;
            _actions = actions;
            _parts = parts;
        }

        public StagePerformance Evaluate(VehicleDesign design) => Evaluate(_builder.Build(design));

        public StagePerformance Evaluate(DesignVehicle designVehicle)
        {
            if (!designVehicle.HasVehicle)
            {
                return StagePerformance.Empty;
            }

            VehicleDesign design = designVehicle.Design;
            VehicleState vehicle = _builder.Instantiate(designVehicle);
            int stageCount = design.Stages.Count;
            int liftOff = LiftOffActivation(design);
            var resolved = new ResolvedCondition[stageCount];
            for (int s = 0; s < stageCount; s++)
            {
                StageCondition spec = design.Stages[s].Condition;
                resolved[s] = s <= liftOff ? _conditions.ResolveOnPad(spec) : _conditions.ResolveInFlight(spec);
            }

            ResolvedCondition launch = _conditions.ResolveOnPad(StageCondition.Auto);
            Grow(stageCount + 1);
            int configured = _stack.Compute(vehicle, StageAmbientTable.Of(resolved), _configured);
            int vacuum = _stack.Compute(vehicle, VacuumStageAmbient.Instance, _vacuum);
            int seaLevel = _stack.Compute(vehicle, StageAmbientTable.Uniform(stageCount, launch.AmbientPressure), _seaLevel);
            var drops = new int[vehicle.Parts.Count];
            _stack.DropActivations(vehicle, drops);

            var stages = new List<StageReadout>(stageCount);
            double asConfigured = 0, inVacuum = 0;
            int firstPropulsive = -1;
            for (int s = 0; s < stageCount; s++)
            {
                IReadOnlyList<StageItem> items = Items(design, s);
                int k = Find(_configured, configured, s);
                if (k < 0)
                {
                    stages.Add(new StageReadout(s, items, false, resolved[s], 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, 0));
                    continue;
                }

                firstPropulsive = firstPropulsive < 0 ? s : firstPropulsive;
                StageSummary summary = _configured[k];
                bool hasNext = k + 1 < configured;
                StageSummary next = hasNext ? _configured[k + 1] : default;
                double g = resolved[s].SurfaceGravity;
                double deltaV = summary.DeltaV;
                double deltaVVacuum = Value(_vacuum, vacuum, s);
                double deltaVSeaLevel = Value(_seaLevel, seaLevel, s);
                double burnoutPressure = _conditions.PressureAfter(resolved[s], summary.BurnTime);
                double burnoutThrust = summary.Thrust;
                if (resolved[s].EffectiveKind == StageConditionKind.Ascent)
                {
                    int kv = Find(_vacuum, vacuum, s), ks = Find(_seaLevel, seaLevel, s);
                    double vacuumThrust = kv >= 0 ? _vacuum[kv].Thrust : summary.Thrust;
                    double exitArea = ks >= 0 && launch.AmbientPressure > 0 ? (vacuumThrust - _seaLevel[ks].Thrust) / launch.AmbientPressure : 0;
                    if (!double.IsInfinity(deltaVVacuum))
                    {
                        deltaV = deltaVVacuum - _conditions.BackPressureLoss(resolved[s], exitArea, summary.MassAtIgnition, summary.MassFlow, summary.BurnTime);
                    }

                    burnoutThrust = System.Math.Max(0, vacuumThrust - burnoutPressure * exitArea);
                }

                if (summary.CanFire && !double.IsInfinity(deltaV))
                {
                    asConfigured += deltaV;
                }

                if (summary.CanFire && !double.IsInfinity(deltaVVacuum))
                {
                    inVacuum += deltaVVacuum;
                }

                stages.Add(new StageReadout(s, items, true, resolved[s], deltaV, deltaVVacuum, deltaVSeaLevel, summary.Thrust,
                    summary.Thrust / (summary.MassAtIgnition * g), summary.MassAtBurnout > 0 ? burnoutThrust / (summary.MassAtBurnout * g) : 0,
                    summary.BurnTime, summary.MassAtIgnition, summary.MassAtBurnout,
                    summary.MassAtIgnition - (hasNext ? next.MassAtIgnition : 0), summary.DryMassAtIgnition - (hasNext ? next.DryMassAtIgnition : 0),
                    OwnPropellant(vehicle, drops, s, hasNext ? next.Activation : int.MaxValue), burnoutPressure));
            }

            double liftOffTwr = 0;
            if (firstPropulsive >= 0)
            {
                int k = Find(_seaLevel, seaLevel, firstPropulsive);
                liftOffTwr = k >= 0 ? _seaLevel[k].Thrust / (_seaLevel[k].MassAtIgnition * launch.SurfaceGravity) : 0;
            }

            double wet = _mass.Get(vehicle).Mass;
            List<int> unfed = _propellant.EnginesWithoutPropellant(vehicle);
            // Last: emptying the tanks spends the vehicle.
            return new StagePerformance(stages, Unstaged(design), wet, _mass.Get(VehicleTanks.Emptied(vehicle)).Mass, asConfigured, inVacuum,
                liftOffTwr, firstPropulsive, unfed);
        }

        /// <summary>The activation that lets go of the pad: the clamps' release, else the first ignition; −1 when neither is staged.</summary>
        int LiftOffActivation(VehicleDesign design)
        {
            int ignition = -1;
            for (int s = 0; s < design.Stages.Count; s++)
            {
                IReadOnlyList<int> ids = design.Stages[s].PartInstanceIds;
                for (int k = 0; k < ids.Count; k++)
                {
                    if (!design.IsConnected(ids[k]))
                    {
                        continue;
                    }

                    StageAction action = _actions.ActionOf(design, ids[k]);
                    if (action == StageAction.Release)
                    {
                        return s;
                    }

                    if (action == StageAction.Ignite && ignition < 0)
                    {
                        ignition = s;
                    }
                }
            }

            return ignition;
        }

        IReadOnlyList<StageItem> Items(VehicleDesign design, int stage)
        {
            var items = new List<StageItem>();
            var keys = new List<KeyValuePair<StageAction, string>>();
            var lists = new List<List<int>>();
            IReadOnlyList<int> ids = design.Stages[stage].PartInstanceIds;
            for (int k = 0; k < ids.Count; k++)
            {
                if (!design.TryGetPart(ids[k], out DesignPart part) || !design.IsConnected(ids[k]))
                {
                    continue;
                }

                var key = new KeyValuePair<StageAction, string>(_actions.ActionOf(design, ids[k]), part.PartId);
                int at = keys.IndexOf(key);
                if (at < 0)
                {
                    keys.Add(key);
                    lists.Add(new List<int>());
                    at = keys.Count - 1;
                }

                lists[at].Add(ids[k]);
            }

            for (int i = 0; i < keys.Count; i++)
            {
                items.Add(new StageItem(keys[i].Key, keys[i].Value, lists[i]));
            }

            return items;
        }

        List<int> Unstaged(VehicleDesign design)
        {
            var unstaged = new List<int>();
            for (int i = 0; i < design.Parts.Count; i++)
            {
                int id = design.Parts[i].InstanceId;
                if (design.IsConnected(id) && design.StageOf(id) < 0 && _actions.ActionOf(design, id) != StageAction.None)
                {
                    unstaged.Add(id);
                }
            }

            return unstaged;
        }

        /// <summary>Resources in the parts the stage carries until the next propulsive stage lights (attached at <paramref name="key"/>, gone by <paramref name="nextKey"/>).</summary>
        IReadOnlyList<ResourceAmount> OwnPropellant(VehicleState vehicle, int[] drops, int key, int nextKey)
        {
            var amounts = new List<ResourceAmount>();
            for (int i = 0; i < vehicle.Parts.Count; i++)
            {
                if (!(drops[i] > key) || drops[i] > nextKey)
                {
                    continue;
                }

                PartState part = vehicle.Parts[i];
                PartDefinition definition = _parts.Get(part.DefinitionId);
                for (int m = 0; m < definition.Modules.Count; m++)
                {
                    if (definition.Modules[m] is TankModuleDefinition tank && part.Modules[m] is TankModuleState state)
                    {
                        int at = amounts.FindIndex(a => a.Resource == tank.Resource);
                        if (at < 0)
                        {
                            amounts.Add(new ResourceAmount(tank.Resource, state.Amount));
                        }
                        else
                        {
                            amounts[at] = new ResourceAmount(tank.Resource, amounts[at].Mass + state.Amount);
                        }
                    }
                }
            }

            return amounts;
        }

        static int Find(StageSummary[] summaries, int count, int activation)
        {
            for (int k = 0; k < count; k++)
            {
                if (summaries[k].Activation == activation)
                {
                    return k;
                }
            }

            return -1;
        }

        static double Value(StageSummary[] summaries, int count, int activation)
        {
            int k = Find(summaries, count, activation);
            return k >= 0 ? summaries[k].DeltaV : 0;
        }

        void Grow(int size)
        {
            if (_configured.Length < size)
            {
                _configured = new StageSummary[size];
                _vacuum = new StageSummary[size];
                _seaLevel = new StageSummary[size];
            }
        }
    }
}

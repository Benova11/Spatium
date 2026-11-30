using System.Collections.Generic;
using Spatium.Core.Aerodynamics;
using Spatium.Core.Headless;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Proving
{
    /// <summary>
    /// The runner's step probe for one flight: the Δv budget (<see cref="AscentBudget"/>), the peak connection utilisation and its joint, and
    /// the dynamic pressure each step (so a break can say at what q it came). Single-threaded, one per flight.
    /// </summary>
    sealed class AscentRecorder : IStepProbe
    {
        readonly AscentBudget _budget;
        readonly IFlightConditions _conditions;
        readonly Dictionary<int, string> _parents = new Dictionary<int, string>();
        readonly Dictionary<int, string> _children = new Dictionary<int, string>();
        VehicleId _vehicle;

        public AscentRecorder(AscentBudget budget, IFlightConditions conditions, VehicleId vehicle)
        {
            _budget = budget;
            _conditions = conditions;
            _vehicle = vehicle;
        }

        public AscentBudget Budget => _budget;
        public double MaxUtilisation { get; private set; }
        public string WorstJoint { get; private set; } = "";

        /// <summary>The dynamic pressure of the last step observed, Pa.</summary>
        public double DynamicPressure { get; private set; }

        public void Observe(UniverseState universe, in StepContext context)
        {
            if (!universe.TryGetVehicle(_vehicle, out VehicleState vehicle))
            {
                return;
            }

            StructuralLoads loads = vehicle.Structure;
            if (loads.IsLoaded)
            {
                for (int i = 0; i < loads.Count; i++)
                {
                    ConnectionLoad load = loads[i];
                    if (!_children.ContainsKey(load.ChildPartInstanceId))
                    {
                        _children[load.ChildPartInstanceId] = load.ChildName;
                        _parents[load.ChildPartInstanceId] = load.ParentName;
                    }

                    if (load.Utilisation > MaxUtilisation)
                    {
                        MaxUtilisation = load.Utilisation;
                        WorstJoint = load.ParentName + " → " + load.ChildName;
                    }
                }
            }

            if (vehicle.Situation != Situation.Destroyed)
            {
                DynamicPressure = _conditions.For(vehicle.ReferenceBody, vehicle.Position, vehicle.Velocity, vehicle.Attitude).DynamicPressure;
            }

            _budget.Fold(vehicle, in context);
        }

        /// <summary>The names of the connection whose child is <paramref name="childPart"/> (as the structure reported it), or the id.</summary>
        public void Joint(int childPart, out string parent, out string child)
        {
            parent = _parents.TryGetValue(childPart, out string p) ? p : "?";
            child = _children.TryGetValue(childPart, out string c) ? c : "part " + childPart;
        }
    }

    /// <summary>A headless flight's event sink: keeps the first structural failure; the rest is not needed by a proof.</summary>
    sealed class FlightEventLog : ISimulationEventSink
    {
        public bool Broke { get; private set; }
        public PartBroken FirstBreak { get; private set; }

        public void Publish(in VehicleCreated e) { }
        public void Publish(in VehicleDestroyed e) { }
        /// <summary>Every separation, in order (simulation time, the part that let go).</summary>
        public System.Collections.Generic.List<StageSeparated> Separations { get; } = new System.Collections.Generic.List<StageSeparated>();

        public void Publish(in StageSeparated e) => Separations.Add(e);
        public void Publish(in EngineStateChanged e) { }
        public void Publish(in SituationChanged e) { }
        public void Publish(in WarpRateChanged e) { }
        public void Publish(in ReferenceBodyChanged e) { }
        public void Publish(in TouchedDown e) { }
        public void Publish(in TouchdownAssessed e) { }
        public void Publish(in VehicleSystems.VehicleSystemEvent e) { }

        public void Publish(in PartBroken e)
        {
            if (!Broke)
            {
                Broke = true;
                FirstBreak = e;
            }
        }
    }

    /// <summary>A step probe that forwards to another set once the world it watches exists (the world is built around its probe).</summary>
    sealed class ProbeRelay : IStepProbe
    {
        IStepProbe _target = NullStepProbe.Instance;

        public void Forward(IStepProbe target) => _target = target;

        public void Observe(UniverseState universe, in StepContext context) => _target.Observe(universe, in context);
    }
}

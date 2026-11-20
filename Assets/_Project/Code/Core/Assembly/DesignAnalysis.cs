namespace Spatium.Core.Assembly
{
    /// <summary>
    /// The reference <see cref="IDesignAnalysis"/>: the design built once (<see cref="IDesignVehicleBuilder"/>), then stages,
    /// centres, loads and the budget. What depends on placements only (geometry, the reference flows' aerodynamic forces)
    /// is cached by the services that compute it, keyed on the geometry version. <b>Main thread only</b>, like the whole
    /// analysis graph (builder, stage performance, stage stack, geometry, reference aerodynamics): they hold scratch buffers
    /// and caches and are not thread-safe.
    /// </summary>
    public sealed class DesignAnalysis : IDesignAnalysis
    {
        readonly IDesignVehicleBuilder _builder;
        readonly IDesignStagePerformance _performance;
        readonly IDesignCentres _centres;
        readonly IDesignLoads _loads;
        readonly IDeltaVBudget _budget;
        readonly AssemblySettings _settings;

        public DesignAnalysis(IDesignVehicleBuilder builder, IDesignStagePerformance performance, IDesignCentres centres, IDesignLoads loads,
            IDeltaVBudget budget, AssemblySettings settings)
        {
            _builder = builder;
            _performance = performance;
            _centres = centres;
            _loads = loads;
            _budget = budget;
            _settings = settings;
        }

        public DesignReadout Analyse(VehicleDesign design, MissionTargetDefinition target)
        {
            DesignVehicle vehicle = _builder.Build(design);
            StagePerformance performance = _performance.Evaluate(vehicle);
            CentresReadout centres = _centres.Evaluate(vehicle, performance);
            LoadPrediction loads = _loads.Predict(vehicle, performance);
            DeltaVBudget budget = _budget.Assign(performance, target);
            return new DesignReadout(design, design.ConnectedPartCount, _settings.PartLimit, vehicle.Geometry, performance, centres,
                loads.Cases, loads.Connections, budget);
        }
    }
}

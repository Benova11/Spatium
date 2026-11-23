using System;
using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Orbits;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Tests.EditMode.Core.Support
{
    /// <summary>
    /// The planning tests' composition root: prediction and planning services over one catalog and terrain (spherical at 0 m
    /// by default), with a bare universe holding one coasting vehicle (no parts: planning reads only its state and plan).
    /// </summary>
    public sealed class PlanningRig
    {
        public PlanningRig(BodyCatalog catalog, Func<BodyCatalog, ITerrainModel> terrain = null)
        {
            Catalog = catalog;
            OrbitMath = new KeplerOrbitMath();
            Ephemeris = new KeplerEphemeris(catalog, OrbitMath);
            Frames = new BodyFrames(catalog);
            Gravity = new PatchedConicsGravityModel(catalog, Ephemeris, OrbitMath);
            Terrain = terrain != null ? terrain(catalog) : new SphericalTerrain(catalog, null, null, 0.0);
            Settings = PredictionSettings.Default;
            Planning = PlanningSettings.Default;
            Impacts = new ImpactSearch(catalog, Frames, Terrain, OrbitMath, Settings);
            Approaches = new ClosestApproachSearch(catalog, Ephemeris, OrbitMath, Settings);
            Predictor = new TrajectoryPredictor(Gravity, OrbitMath, catalog, Ephemeris, Impacts, Approaches, Settings);
            Sampler = new TrajectorySampler(catalog, OrbitMath, Ephemeris);
            Universe = new UniverseState();
            UniverseReader = new UniverseReader(Universe, new MassPropertiesCalculator(new PartCatalog(new PartDefinition[0])));
            Anchoring = new ManoeuvreAnchoring(Universe, Predictor, OrbitMath, catalog, Settings);
            Editor = new FlightPlanEditor(Universe, Anchoring, Planning);
            Reader = new FlightPlanReader(Universe);
            Targets = new TargetEditor(Universe, catalog);
            Encounters = new EncounterAnalysis(catalog, Ephemeris, OrbitMath, Frames, Terrain, new EntryFitRule());
            TargetReadouts = new TargetReadoutCalculator(catalog, Ephemeris, OrbitMath);
        }

        public BodyCatalog Catalog { get; }
        public KeplerOrbitMath OrbitMath { get; }
        public KeplerEphemeris Ephemeris { get; }
        public BodyFrames Frames { get; }
        public PatchedConicsGravityModel Gravity { get; }
        public ITerrainModel Terrain { get; }
        public PredictionSettings Settings { get; }
        public PlanningSettings Planning { get; }
        public ImpactSearch Impacts { get; }
        public ClosestApproachSearch Approaches { get; }
        public TrajectoryPredictor Predictor { get; }
        public TrajectorySampler Sampler { get; }
        public UniverseState Universe { get; }
        public UniverseReader UniverseReader { get; }
        public ManoeuvreAnchoring Anchoring { get; }
        public FlightPlanEditor Editor { get; }
        public FlightPlanReader Reader { get; }
        public TargetEditor Targets { get; }
        public EncounterAnalysis Encounters { get; }
        public TargetReadoutCalculator TargetReadouts { get; }

        public double Mu(BodyId body) => Catalog.Get(body).GravitationalParameter;

        /// <summary>Sets the clock to <paramref name="time"/> and places one coasting vehicle (the active one) at <paramref name="state"/>.</summary>
        public VehicleState Place(BodyId body, StateVector state, double time)
        {
            Universe.Restore(time, 0, 0.02);
            Universe.Vehicles.Clear();
            var vehicle = new VehicleState
            {
                Id = Universe.AllocateVehicleId(),
                Name = "Test",
                ReferenceBody = body,
                Position = state.Position,
                Velocity = state.Velocity,
                Situation = Situation.Coasting,
            };
            Universe.Vehicles.Add(vehicle);
            Universe.ActiveVehicleId = vehicle.Id;
            return vehicle;
        }

        /// <summary>A prediction of <paramref name="vehicle"/> through its plan (fine precision) into a new buffer.</summary>
        public TrajectoryPrediction PredictPlan(VehicleState vehicle, BodyId target, int maxPatches = 4, double horizon = 30 * 86400.0)
        {
            var prediction = new TrajectoryPrediction();
            Predictor.Predict(new PredictionRequest(vehicle.ReferenceBody, vehicle.State, Universe.Time, maxPatches, horizon, target, PredictionPrecision.Fine),
                vehicle.FlightPlan.Nodes, prediction);
            return prediction;
        }
    }
}

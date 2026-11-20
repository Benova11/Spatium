using Spatium.Core.Bodies;
using Spatium.Core.Planning;
using Spatium.Core.Prediction;

namespace Spatium.Gameplay.Planning
{
    /// <summary>The Core services the planning read model predicts and reads paths with, as one dependency (rules §1 facade).</summary>
    public sealed class PlanningPredictionServices
    {
        public PlanningPredictionServices(ITrajectoryPredictor predictor, IFlightPlanReader plans, IManoeuvreAnchoring anchoring,
            IEncounterAnalysis encounters, INextEventQuery nextEvents, IBodyCatalog bodies, IEphemeris ephemeris)
        {
            Predictor = predictor;
            Plans = plans;
            Anchoring = anchoring;
            Encounters = encounters;
            NextEvents = nextEvents;
            Bodies = bodies;
            Ephemeris = ephemeris;
        }

        public ITrajectoryPredictor Predictor { get; }
        public IFlightPlanReader Plans { get; }
        public IManoeuvreAnchoring Anchoring { get; }
        public IEncounterAnalysis Encounters { get; }
        public INextEventQuery NextEvents { get; }
        public IBodyCatalog Bodies { get; }
        public IEphemeris Ephemeris { get; }
    }
}

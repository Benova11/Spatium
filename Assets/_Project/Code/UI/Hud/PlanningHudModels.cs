using Spatium.Gameplay.Hud;

namespace Spatium.UI.Hud
{
    /// <summary>The HUD read models the planning HUD reads beside the planning one (rules §1 facade): the flight HUD and the landing column.</summary>
    public sealed class PlanningHudModels
    {
        public PlanningHudModels(IFlightHudModel hud, ILandingHudModel landing, INextEventLine nextEvent)
        {
            Hud = hud;
            Landing = landing;
            NextEvent = nextEvent;
        }

        /// <summary>The <c>next:</c> line's choice (UX gate B3; Core's rule).</summary>
        public INextEventLine NextEvent { get; }

        /// <summary>The flight HUD's read model (program, thrust).</summary>
        public IFlightHudModel Hud { get; }

        /// <summary>The landing column's read model (STOP against RDR).</summary>
        public ILandingHudModel Landing { get; }
    }
}

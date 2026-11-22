using Spatium.Gameplay.Hud;

namespace Spatium.UI.Hud
{
    /// <summary>The HUD read models the planning HUD reads beside the planning one (rules §1 facade): the flight HUD and the landing column.</summary>
    public sealed class PlanningHudModels
    {
        public PlanningHudModels(IFlightHudModel hud, ILandingHudModel landing)
        {
            Hud = hud;
            Landing = landing;
        }

        public IFlightHudModel Hud { get; }

        public ILandingHudModel Landing { get; }
    }
}

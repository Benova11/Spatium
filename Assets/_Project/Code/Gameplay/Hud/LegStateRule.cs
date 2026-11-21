using Spatium.Core.Vehicles;

namespace Spatium.Gameplay.Hud
{
    /// <summary>
    /// A leg's HUD state from Core's gear model and the last step's contact (planning UX §7.2): bottomed when its stroke rode the
    /// bump stop, loaded when its pad carries load, down when fully deployed, otherwise travelling (deploying / stowing) or stowed. Pure.
    /// </summary>
    public static class LegStateRule
    {
        /// <summary>The state of a leg at <paramref name="extension"/> moving to <paramref name="target"/>, with its contact this step.</summary>
        public static LegState Of(GearTarget target, double extension, bool down, bool loaded, bool bottomed)
        {
            if (bottomed)
            {
                return LegState.Bottomed;
            }

            if (loaded)
            {
                return LegState.Loaded;
            }

            if (down)
            {
                return LegState.Down;
            }

            if (target == GearTarget.Deployed)
            {
                return LegState.Deploying;
            }

            return extension > 0 ? LegState.Stowing : LegState.Stowed;
        }
    }
}

namespace Spatium.UI.Hud
{
    /// <summary>The HUD's presence states (UX spec §2.4).</summary>
    public enum HudPresence
    {
        /// <summary>No input for a while, throttle 0, no caution or warning: secondary blocks recede.</summary>
        Quiet,

        /// <summary>Flight input, throttle up, warp change or cursor on the HUD.</summary>
        Active,

        /// <summary>A caution or warning is up: everything at full strength.</summary>
        Alert,
    }

    /// <summary>
    /// The recede state machine (spec §2.4): Alert while a caution or warning is up; otherwise Active until
    /// <c>quietAfter</c> seconds pass without activity, then Quiet. An engine firing or the throttle up counts as
    /// activity, so the HUD never recedes during a burn. Pure; ticked by the HUD presenter.
    /// </summary>
    public sealed class HudRecede
    {
        float _idle;

        public HudPresence State { get; private set; } = HudPresence.Active;

        public HudPresence Update(float frameSeconds, bool activity, bool cautionOrWarning, float quietAfter)
        {
            _idle = activity ? 0f : _idle + frameSeconds;
            if (cautionOrWarning)
            {
                State = HudPresence.Alert;
            }
            else
            {
                State = _idle >= quietAfter ? HudPresence.Quiet : HudPresence.Active;
            }

            return State;
        }
    }

    /// <summary>Whether the player has hidden the HUD (F2). Shared by the HUD and the map overlay.</summary>
    public interface IHudVisibility
    {
        bool Hidden { get; }

        void Toggle();
    }

    /// <inheritdoc />
    public sealed class HudVisibility : IHudVisibility
    {
        public bool Hidden { get; private set; }

        public void Toggle() => Hidden = !Hidden;
    }
}

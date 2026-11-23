namespace Spatium.Gameplay.Sites
{
    /// <summary>The pad's floodlights this frame, read-only (<see cref="PadLightsPresenter"/>): how far on, and how far the focus is from them.</summary>
    public interface IPadFloodlights
    {
        /// <summary>0 off (daylight) … 1 full (night).</summary>
        float Level { get; }

        /// <summary>Distance from the scene origin (the focus's surroundings) to the launch site, m.</summary>
        double FocusDistance { get; }
    }
}

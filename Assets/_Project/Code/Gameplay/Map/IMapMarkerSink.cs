namespace Spatium.Gameplay.Map
{
    /// <summary>
    /// Where the map's presenters put this frame's markers (bodies and vehicle first, then the plan's path markers); the overlay
    /// reads them through <see cref="IMapReadModel.Markers"/>.
    /// </summary>
    public interface IMapMarkerSink
    {
        /// <summary>Starts the frame's list (the first map presenter of the frame).</summary>
        void Clear();

        void Add(in MapMarker marker);
    }
}

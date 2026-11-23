using System.Globalization;
using Spatium.Services.Runtime;
using Spatium.Services.Time;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// Which flight this session is flying (S6 T5): the id every save of it carries, so autosave rings, <c>F9</c> and the list's "This
    /// flight" filter group by it. A new session starts a new flight; a load adopts the save's flight (a loaded flight keeps its rings).
    /// </summary>
    public interface IFlightIdentity
    {
        string FlightId { get; }

        /// <summary>Continues the flight <paramref name="flightId"/> (after loading one of its saves).</summary>
        void Adopt(string flightId);
    }

    /// <inheritdoc cref="IFlightIdentity"/>
    /// <remarks>The new flight's id is <c>f</c> + the session's start in UTC to the millisecond (wall time: file metadata, never simulation input).</remarks>
    public sealed class FlightIdentity : IFlightIdentity
    {
        public FlightIdentity(Spatium.Services.Time.IWallClock clock)
        {
            FlightId = "f" + clock.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
        }

        public string FlightId { get; private set; }

        public void Adopt(string flightId)
        {
            if (!string.IsNullOrEmpty(flightId))
            {
                FlightId = flightId;
            }
        }
    }

    /// <summary>The facts a save's header records about where and when it was made (one facade: wall clock, build, flight).</summary>
    public sealed class SaveEnvironment
    {
        public SaveEnvironment(IWallClock clock, IBuildIdentity build, IFlightIdentity flight)
        {
            Clock = clock;
            Build = build;
            Flight = flight;
        }

        public IWallClock Clock { get; }
        public IBuildIdentity Build { get; }
        public IFlightIdentity Flight { get; }
    }
}

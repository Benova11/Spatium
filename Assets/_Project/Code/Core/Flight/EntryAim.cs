using Spatium.Core.Bodies;

namespace Spatium.Core.Flight
{
    /// <summary>Where an ENTRY run aims (body-fixed; S5 T9): kept on <see cref="FlightProgramState.LastEntryAim"/> across a take-over. <c>default</c> is none.</summary>
    public readonly struct EntryAim
    {
        public EntryAim(BodyId body, double latitude, double longitude)
        {
            Body = body;
            Latitude = latitude;
            Longitude = longitude;
            IsSet = true;
        }

        public BodyId Body { get; }

        /// <summary>Geodetic latitude, rad.</summary>
        public double Latitude { get; }

        /// <summary>Longitude, rad.</summary>
        public double Longitude { get; }

        /// <summary>False for <c>default</c> (no aim).</summary>
        public bool IsSet { get; }
    }
}

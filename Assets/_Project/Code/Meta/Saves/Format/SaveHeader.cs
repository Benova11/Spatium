using System;
using Spatium.Core.Bodies;
using Spatium.Core.Vehicles;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// A save file's self-description (S6 T5): what wrote it (format version, build, platform, the state schema's fingerprint), what it
    /// is (kind, name, flight, moment) and when (UTC wall time: file metadata only, never an input to the simulation).
    /// </summary>
    public sealed class SaveHeader
    {
        public SaveHeader(int formatVersion, string build, string platform, string schema, SaveSlotKind kind, string name, string flightId,
            AutosaveMoment moment, DateTime savedUtc)
        {
            FormatVersion = formatVersion;
            Build = build ?? string.Empty;
            Platform = platform ?? string.Empty;
            Schema = schema ?? string.Empty;
            Kind = kind;
            Name = name ?? string.Empty;
            FlightId = flightId ?? string.Empty;
            Moment = moment;
            SavedUtc = DateTime.SpecifyKind(savedUtc, DateTimeKind.Utc);
        }

        /// <summary>The header of a file that could not be read.</summary>
        public static SaveHeader Unknown { get; } = new SaveHeader(-1, string.Empty, string.Empty, string.Empty, SaveSlotKind.Named, string.Empty, string.Empty,
            AutosaveMoment.None, DateTime.MinValue);

        /// <summary>The file format's version (<see cref="SaveFormat.Version"/> when written by this build).</summary>
        public int FormatVersion { get; }

        /// <summary>The build that wrote it (version and build id).</summary>
        public string Build { get; }

        /// <summary>The platform and process architecture that wrote it.</summary>
        public string Platform { get; }

        /// <summary>The fingerprint of the state's shape (every type and field the save walks) when written.</summary>
        public string Schema { get; }

        public SaveSlotKind Kind { get; }

        public string Name { get; }

        /// <summary>The flight it belongs to (one launch, kept across loads).</summary>
        public string FlightId { get; }

        public AutosaveMoment Moment { get; }

        public DateTime SavedUtc { get; }
    }

    /// <summary>
    /// The facts the save list shows (UX §11.3, §15), taken from the state at save time so the list never loads a state: the active
    /// vehicle's name, body and situation, its orbit's periapsis and apoapsis altitudes (NaN off an orbit), crew, the mission elapsed time
    /// (NaN before lift-off) and the simulation time. SI.
    /// </summary>
    public sealed class SaveSummary
    {
        public SaveSummary(string vehicleName, BodyId body, Situation situation, double periapsisAltitude, double apoapsisAltitude, int crew,
            double missionElapsed, double simulationTime)
        {
            VehicleName = vehicleName ?? string.Empty;
            Body = body;
            Situation = situation;
            PeriapsisAltitude = periapsisAltitude;
            ApoapsisAltitude = apoapsisAltitude;
            Crew = crew;
            MissionElapsed = missionElapsed;
            SimulationTime = simulationTime;
        }

        public static SaveSummary Empty { get; } = new SaveSummary(string.Empty, BodyId.None, Situation.Prelaunch, double.NaN, double.NaN, 0, double.NaN, double.NaN);

        public string VehicleName { get; }

        public BodyId Body { get; }

        public Situation Situation { get; }

        /// <summary>Above the body's datum, m; NaN when not on an orbit (landed, prelaunch).</summary>
        public double PeriapsisAltitude { get; }

        public double ApoapsisAltitude { get; }

        public int Crew { get; }

        /// <summary>Time since lift-off, s; NaN before lift-off.</summary>
        public double MissionElapsed { get; }

        /// <summary>Simulation time, s since J2000 (TT).</summary>
        public double SimulationTime { get; }
    }
}

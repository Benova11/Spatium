using System;
using System.Collections.Generic;
using Spatium.Company.Definitions;
using Spatium.Company.Reading;
using Spatium.Company.State;
using Spatium.Core.Bodies;
using Spatium.Core.Math;
using Spatium.Core.OrbitalAssets;
using Spatium.Core.Orbits;
using Spatium.Gameplay.Company.Watch;

namespace Spatium.Gameplay.Company.Board
{
    /// <summary>What an orbital record on the map is.</summary>
    public enum MapAssetKind
    {
        Satellite = 0,
        UpperStage = 1,
    }

    /// <summary>
    /// Something the company left in orbit, as the Board's map draws it (UX §2.2–2.3): what it is, in the company's terms, and where —
    /// in the home body's <b>equatorial axes</b> (Z the north pole, X the vernal equinox), in <b>body radii</b>, as <c>float</c>: the map
    /// is a float window onto the double world (rules §11.1), the doubles stay here.
    /// </summary>
    public sealed class MapAsset
    {
        /// <summary>The orbital record's own tag ("satellite:relay-1"): stable for as long as the record is, the map's key for it.</summary>
        public string Key { get; internal set; }

        public MapAssetKind Kind { get; internal set; }

        /// <summary>The company flight that left it (0 when the year has no such flight).</summary>
        public int FlightNumber { get; internal set; }

        public string DesignName { get; internal set; }
        public int Block { get; internal set; }
        public string DestinationId { get; internal set; }

        /// <summary>The company's own satellite's name ("Relay-1"); empty for a customer's payload or a stage.</summary>
        public string OwnName { get; internal set; }

        /// <summary>The jobs the flight carried (their names): what a customer's payload is.</summary>
        public IReadOnlyList<string> JobNames { get; internal set; }

        /// <summary>What it earns the company a month, M (a satellite of its own; 0 otherwise).</summary>
        public double IncomeMPerMonth { get; internal set; }

        /// <summary>Low point and high point over the body's reference radius, m, and the tilt to its equator, rad.</summary>
        public double PeriapsisAltitude { get; internal set; }

        public double ApoapsisAltitude { get; internal set; }
        public double Inclination { get; internal set; }

        /// <summary>Where it is on the map's day.</summary>
        public float X { get; internal set; }

        public float Y { get; internal set; }
        public float Z { get; internal set; }

        /// <summary>Its orbit, one turn from where it is: x, y, z per point.</summary>
        public float[] Path { get; internal set; }
    }

    /// <summary>
    /// The rival's payloads to one destination. The company's model has their count and names and no orbit for them (nothing of the
    /// rival's is in the orbital registry), so the map lists them and draws none.
    /// </summary>
    public sealed class MapRivalGroup
    {
        public string DestinationId { get; internal set; }
        public int Count { get; internal set; }
    }

    /// <summary>The Board's map on one day.</summary>
    public sealed class BoardMapView
    {
        public IReadOnlyList<MapAsset> Assets { get; internal set; }
        public IReadOnlyList<MapRivalGroup> Rival { get; internal set; }

        /// <summary>The direction of the Sun from the body (unit, equatorial axes).</summary>
        public float SunX { get; internal set; }

        public float SunY { get; internal set; }
        public float SunZ { get; internal set; }

        /// <summary>The launch site on that day (body radii, equatorial axes): it turns with the body.</summary>
        public float SiteX { get; internal set; }

        public float SiteY { get; internal set; }
        public float SiteZ { get; internal set; }

        /// <summary>The furthest any drawn orbit reaches from the body's centre, body radii (1 when nothing is in orbit).</summary>
        public float Reach { get; internal set; }
    }

    /// <summary>
    /// The Board's map (UX §2.2): the home body and what the company has in orbit about it on a day of its year, positions from
    /// <see cref="IAssetEphemeris"/>. Read when the company or the day moved, never per frame.
    /// </summary>
    public interface IBoardMapReader
    {
        BoardMapView Read(int dayOfYear);
    }

    /// <summary>The flight side of the map: the records, where they are, the bodies and their frames.</summary>
    public sealed class BoardMapSky
    {
        public BoardMapSky(IOrbitalAssetReader assets, IAssetEphemeris ephemeris, IBodyCatalog bodies, IBodyFrames frames, IOrbitMath orbits, ILaunchSite site)
        {
            Assets = assets ?? throw new ArgumentNullException(nameof(assets));
            Ephemeris = ephemeris ?? throw new ArgumentNullException(nameof(ephemeris));
            Bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
            Frames = frames ?? throw new ArgumentNullException(nameof(frames));
            Orbits = orbits ?? throw new ArgumentNullException(nameof(orbits));
            Site = site ?? throw new ArgumentNullException(nameof(site));
        }

        public IOrbitalAssetReader Assets { get; }
        public IAssetEphemeris Ephemeris { get; }
        public IBodyCatalog Bodies { get; }
        public IBodyFrames Frames { get; }
        public IOrbitMath Orbits { get; }
        public ILaunchSite Site { get; }
    }

    /// <summary>The company's side of the map: the flights that left the records, its own satellites and the rival's, the names.</summary>
    public sealed class BoardMapCompany
    {
        public BoardMapCompany(IRecordReader record, INetworkReader network, ScenarioDefinition scenario)
        {
            Record = record ?? throw new ArgumentNullException(nameof(record));
            Network = network ?? throw new ArgumentNullException(nameof(network));
            Scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
        }

        public IRecordReader Record { get; }
        public INetworkReader Network { get; }
        public ScenarioDefinition Scenario { get; }
    }

    /// <summary>
    /// <see cref="IBoardMapReader"/> over the orbital registry and the company's read models. A record is the company's by the key its
    /// kind carries (<see cref="WatchAssetLog"/>: "satellite:relay-1" — the flight that left it). An orbit's path is drawn once a day a
    /// record (it does not change faster); positions are asked for at each read.
    /// </summary>
    public sealed class BoardMap : IBoardMapReader
    {
        /// <summary>The one table from a record's tag to what the map draws; a tag that is not here is not drawn.</summary>
        static readonly Dictionary<string, MapAssetKind> Kinds = new Dictionary<string, MapAssetKind>(StringComparer.Ordinal)
        {
            { WatchAssetLog.SatelliteKind, MapAssetKind.Satellite },
            { WatchAssetLog.UpperStageKind, MapAssetKind.UpperStage },
        };

        sealed class DrawnPath
        {
            public int Day;
            public float[] Points;
        }

        readonly BoardMapSky _sky;
        readonly BoardMapCompany _company;
        readonly IWatchCalendar _calendar;
        readonly BoardSettings _settings;
        readonly Dictionary<int, DrawnPath> _paths = new Dictionary<int, DrawnPath>();

        public BoardMap(BoardMapSky sky, BoardMapCompany company, IWatchCalendar calendar, BoardSettings settings)
        {
            _sky = sky ?? throw new ArgumentNullException(nameof(sky));
            _company = company ?? throw new ArgumentNullException(nameof(company));
            _calendar = calendar ?? throw new ArgumentNullException(nameof(calendar));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public BoardMapView Read(int dayOfYear)
        {
            double time = _calendar.SceneTime(dayOfYear);
            CelestialBodyDefinition body = _sky.Bodies.Get(_sky.Site.Body);
            QuaternionD toEquator = _sky.Frames.EquatorToInertial(body.Id).Inverse;
            IReadOnlyList<FlightRecord> flights = _company.Record.Flights();
            IReadOnlyList<AssetView> owned = _company.Network.Assets();

            var assets = new List<MapAsset>();
            double reach = 1.0;
            IReadOnlyList<OrbitalAssetRecord> records = _sky.Assets.Records;
            for (int i = 0; i < records.Count; i++)
            {
                OrbitalAssetRecord record = records[i];
                int colon = record.Kind.IndexOf(':');
                if (record.Body != body.Id || colon <= 0 || !Kinds.TryGetValue(record.Kind.Substring(0, colon), out MapAssetKind kind))
                {
                    continue;
                }

                MapAsset asset = Draw(record, kind, body, toEquator, time, dayOfYear);
                Name(asset, kind, record.Kind.Substring(colon + 1), flights, owned);
                assets.Add(asset);
                reach = Math.Max(reach, (asset.ApoapsisAltitude + body.Radius) / body.Radius);
            }

            Vector3d sun = Sun(body, toEquator, time);
            Vector3d site = toEquator.Rotate(_sky.Frames.SurfacePosition(body.Id, _sky.Site.Location, time)) / body.Radius;
            return new BoardMapView
            {
                Assets = assets, Rival = Rival(owned), SunX = (float)sun.X, SunY = (float)sun.Y, SunZ = (float)sun.Z, SiteX = (float)site.X, SiteY = (float)site.Y,
                SiteZ = (float)site.Z, Reach = (float)reach,
            };
        }

        MapAsset Draw(OrbitalAssetRecord record, MapAssetKind kind, CelestialBodyDefinition body, QuaternionD toEquator, double time, int day)
        {
            OrbitalElements elements = record.Elements;
            StateVector state = _sky.Ephemeris.StateOf(record, time);
            Vector3d position = toEquator.Rotate(state.Position) / body.Radius;
            if (!_paths.TryGetValue(record.Id.Value, out DrawnPath path))
            {
                path = new DrawnPath { Day = -1, Points = new float[3 * _settings.OrbitPathPoints] };
                _paths[record.Id.Value] = path;
            }

            if (path.Day != day)
            {
                path.Day = day;
                double period = _sky.Orbits.Period(elements, body.GravitationalParameter);
                int points = path.Points.Length / 3;
                for (int p = 0; p < points; p++)
                {
                    Vector3d at = toEquator.Rotate(_sky.Ephemeris.StateOf(record, time + period * p / points).Position) / body.Radius;
                    path.Points[3 * p] = (float)at.X;
                    path.Points[3 * p + 1] = (float)at.Y;
                    path.Points[3 * p + 2] = (float)at.Z;
                }
            }

            return new MapAsset
            {
                Key = record.Kind, Kind = kind, DesignName = string.Empty, DestinationId = string.Empty, OwnName = string.Empty, JobNames = Array.Empty<string>(),
                PeriapsisAltitude = elements.SemiMajorAxis * (1 - elements.Eccentricity) - body.Radius,
                ApoapsisAltitude = elements.SemiMajorAxis * (1 + elements.Eccentricity) - body.Radius,
                // To the body's equator, not the ecliptic the elements are in: the angle between the orbit's normal and the pole.
                Inclination = Vector3d.Angle(Vector3d.Cross(state.Position, state.Velocity), body.RotationAxis),
                X = (float)position.X, Y = (float)position.Y, Z = (float)position.Z, Path = path.Points,
            };
        }

        /// <summary>What the record is to the company: the flight whose key it carries, and that flight's load.</summary>
        void Name(MapAsset asset, MapAssetKind kind, string key, IReadOnlyList<FlightRecord> flights, IReadOnlyList<AssetView> owned)
        {
            FlightRecord flight = null;
            for (int f = 0; f < flights.Count && flight == null; f++)
            {
                flight = string.Equals(WatchAssetLog.KeyOf(flights[f]), key, StringComparison.Ordinal) ? flights[f] : null;
            }

            if (flight == null)
            {
                return;
            }

            asset.FlightNumber = flight.Number;
            asset.DesignName = flight.DesignName;
            asset.Block = flight.Block;
            asset.DestinationId = flight.DestinationId;
            if (kind != MapAssetKind.Satellite)
            {
                return;
            }

            var jobs = new List<string>(flight.JobIds.Count);
            foreach (string job in flight.JobIds)
            {
                jobs.Add(_company.Scenario.Job(job).Name);
            }

            asset.JobNames = jobs;
            for (int a = 0; a < owned.Count; a++)
            {
                if (owned[a].Owner == Party.You && flight.OwnAssetId.Length > 0 && owned[a].Id == flight.OwnAssetId)
                {
                    asset.OwnName = owned[a].Name;
                    asset.IncomeMPerMonth = owned[a].IncomeMPerMonth;
                }
            }
        }

        /// <summary>The rival's payloads counted by destination, in the scenario's order of destinations.</summary>
        IReadOnlyList<MapRivalGroup> Rival(IReadOnlyList<AssetView> owned)
        {
            var groups = new List<MapRivalGroup>();
            foreach (DestinationDefinition destination in _company.Scenario.Destinations)
            {
                int count = 0;
                for (int a = 0; a < owned.Count; a++)
                {
                    count += owned[a].Owner == Party.Rival && owned[a].DestinationId == destination.Id ? 1 : 0;
                }

                if (count > 0)
                {
                    groups.Add(new MapRivalGroup { DestinationId = destination.Id, Count = count });
                }
            }

            return groups;
        }

        /// <summary>The Sun from the body: the way back along the body's own orbit about it (a moon's light would come from its planet's star; year one has no map of one).</summary>
        Vector3d Sun(CelestialBodyDefinition body, QuaternionD toEquator, double time)
        {
            if (body.IsRoot)
            {
                return Vector3d.UnitX;
            }

            CelestialBodyDefinition parent = _sky.Bodies.Get(body.Parent);
            Vector3d fromParent = _sky.Orbits.StateFromElements(body.Orbit, parent.GravitationalParameter, time).Position;
            return toEquator.Rotate(-fromParent).Normalized;
        }
    }
}

using System;
using System.Collections.Generic;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Orbits;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Headless
{
    /// <summary>
    /// The real launch world without the engine: patched conics over the body catalogue, the layered (1976 standard) atmosphere of each
    /// body that has one, the ground a sphere at each body's reference radius with the launch sites' pads (a pad
    /// <see cref="HeadlessWorldSettings.PadRadius"/> m across each site, at the site's altitude), no land/sea masks and no height fields. The world the tests'
    /// Earth missions fly (<c>TestSimulation.Earth</c>) and the one a proof flies. The catalogues are read-only and shared by the worlds made.
    /// </summary>
    public sealed class HeadlessEarthFactory : IHeadlessWorldFactory
    {
        /// <summary>A site's pad reaches this far from its centre (great-circle), m: the flat ground the clamps stand on (Core's default).</summary>
        public const double PadRadius = 200.0;

        readonly BodyCatalog _bodies;
        readonly BodyId _home;
        readonly ILaunchSite _homeSite;
        readonly ILaunchSite[] _sites;
        readonly HeadlessWorldSettings _settings;

        /// <param name="sites">Every pad on the ground (the home site among them).</param>
        /// <param name="settings">Every tunable the worlds fly on (the game's values when the game builds the factory); Core's defaults when null.</param>
        public HeadlessEarthFactory(BodyCatalog bodies, ILaunchSite homeSite, IReadOnlyList<ILaunchSite> sites, HeadlessWorldSettings settings)
        {
            _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
            _homeSite = homeSite ?? throw new ArgumentNullException(nameof(homeSite));
            _home = homeSite.Body;
            _sites = sites == null ? new[] { homeSite } : Copy(sites);
            _settings = settings ?? HeadlessWorldSettings.Default;
        }

        public IFlightWorld Create(PartCatalog parts, IStepProbe probe, ISimulationEventSink events) => new HeadlessWorld(Inputs(parts, probe, events));

        /// <summary>The inputs of the world <see cref="Create"/> builds (for a world type that extends <see cref="HeadlessWorld"/>).</summary>
        public HeadlessWorldInputs Inputs(PartCatalog parts, IStepProbe probe, ISimulationEventSink events)
        {
            var orbitMath = new KeplerOrbitMath();
            var gravity = new PatchedConicsGravityModel(_bodies, new KeplerEphemeris(_bodies, orbitMath), orbitMath);
            var landSea = new LandSeaMaskRegistry();
            var terrain = new LandSeaTerrain(new SphericalTerrain(_bodies, Array.Empty<BodySurfaceHeight>(), _sites, _settings.PadRadius), landSea);
            var atmosphere = new LayeredAtmosphereModel(_bodies);
            return new HeadlessWorldInputs(gravity, atmosphere, new AtmosphericAmbient(_bodies, atmosphere), terrain, parts, _bodies, _home, _homeSite,
                landSea: landSea, settings: _settings, events: events, probe: probe);
        }

        static ILaunchSite[] Copy(IReadOnlyList<ILaunchSite> sites)
        {
            var copy = new ILaunchSite[sites.Count];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = sites[i];
            }

            return copy;
        }
    }
}

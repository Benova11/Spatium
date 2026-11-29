using System;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Gravity;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Headless
{
    /// <summary>
    /// What a <see cref="HeadlessWorld"/> is built around (immutable): the world's models (gravity, air, ambient pressure, ground), the
    /// part and body catalogues, the home body and site (the return read-outs' mission lines), the one settings bundle
    /// (<see cref="HeadlessWorldSettings"/>: every tunable the step flies on), the event sink and the step probe. Optional pieces:
    /// <see cref="HeadlessWorldSettings.Default"/> (Core's defaults), an empty land/sea registry, no height fields staged
    /// (<see cref="NoHeightFields"/>: fields committed by hand), no events kept and no probe.
    /// </summary>
    public sealed class HeadlessWorldInputs
    {
        /// <param name="heightFields">
        /// The height-field registry behind <paramref name="terrain"/> when its staged fields are to be applied as the game applies them
        /// (<see cref="HeightFieldCommitPhase"/> in the step); <see cref="NoHeightFields"/> when null: the phase runs and finds nothing staged.
        /// </param>
        /// <param name="landSea">The land/sea masks behind <paramref name="terrain"/> (when it is a <see cref="LandSeaTerrain"/>); a fresh empty registry when null.</param>
        public HeadlessWorldInputs(IGravityModel gravity, IAtmosphereModel atmosphere, IAmbientConditions ambient, ITerrainModel terrain, PartCatalog parts,
            BodyCatalog catalog, BodyId homeBody, ILaunchSite homeSite, HeadlessWorldSettings settings = null, IHeightFieldRegistry heightFields = null,
            LandSeaMaskRegistry landSea = null, ISimulationEventSink events = null, IStepProbe probe = null)
        {
            Gravity = gravity ?? throw new ArgumentNullException(nameof(gravity));
            Atmosphere = atmosphere ?? throw new ArgumentNullException(nameof(atmosphere));
            Ambient = ambient ?? throw new ArgumentNullException(nameof(ambient));
            Terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
            Parts = parts ?? throw new ArgumentNullException(nameof(parts));
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            HomeSite = homeSite ?? throw new ArgumentNullException(nameof(homeSite));
            HomeBody = homeBody;
            HeightFields = heightFields ?? NoHeightFields.Instance;
            LandSea = landSea ?? new LandSeaMaskRegistry();
            Settings = settings ?? HeadlessWorldSettings.Default;
            Events = events ?? new NullSimulationEventSink();
            Probe = probe ?? NullStepProbe.Instance;
        }

        public IGravityModel Gravity { get; }
        public IAtmosphereModel Atmosphere { get; }
        public IAmbientConditions Ambient { get; }
        public ITerrainModel Terrain { get; }
        public PartCatalog Parts { get; }
        public BodyCatalog Catalog { get; }
        public BodyId HomeBody { get; }
        public ILaunchSite HomeSite { get; }

        /// <summary>The height fields the step commits when staged (<see cref="NoHeightFields"/> when the world stages none).</summary>
        public IHeightFieldRegistry HeightFields { get; }

        public LandSeaMaskRegistry LandSea { get; }
        /// <summary>Every tunable the world flies on.</summary>
        public HeadlessWorldSettings Settings { get; }
        public ISimulationEventSink Events { get; }
        public IStepProbe Probe { get; }
    }
}

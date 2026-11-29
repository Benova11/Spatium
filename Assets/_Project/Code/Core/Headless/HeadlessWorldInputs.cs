using System;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Gravity;
using Spatium.Core.Propulsion;
using Spatium.Core.Simulation;
using Spatium.Core.Terrain;
using Spatium.Core.Vehicles;

namespace Spatium.Core.Headless
{
    /// <summary>
    /// What a <see cref="HeadlessWorld"/> is built around (immutable): the world's models (gravity, air, ambient pressure, ground), the
    /// part and body catalogues, the home body and site (the return read-outs' mission lines), the step settings, the event sink and
    /// the step probe. Optional pieces default as the game's own composition does: <see cref="ContactSettings.Default"/>,
    /// <see cref="SimulationSettings.Default"/>, an empty land/sea registry, no height-field commit (fields committed by hand), no
    /// events kept and no probe.
    /// </summary>
    public sealed class HeadlessWorldInputs
    {
        /// <param name="heightFields">
        /// The height-field registry behind <paramref name="terrain"/> when its staged fields are to be applied as the game applies them
        /// (<see cref="HeightFieldCommitPhase"/> in the step, the default clearance); none when null.
        /// </param>
        /// <param name="landSea">The land/sea masks behind <paramref name="terrain"/> (when it is a <see cref="LandSeaTerrain"/>); a fresh empty registry when null.</param>
        public HeadlessWorldInputs(IGravityModel gravity, IAtmosphereModel atmosphere, IAmbientConditions ambient, ITerrainModel terrain, PartCatalog parts,
            BodyCatalog catalog, BodyId homeBody, ILaunchSite homeSite, ContactSettings contact = null, IHeightFieldRegistry heightFields = null,
            LandSeaMaskRegistry landSea = null, SimulationSettings settings = null, ISimulationEventSink events = null, IStepProbe probe = null)
        {
            Gravity = gravity ?? throw new ArgumentNullException(nameof(gravity));
            Atmosphere = atmosphere ?? throw new ArgumentNullException(nameof(atmosphere));
            Ambient = ambient ?? throw new ArgumentNullException(nameof(ambient));
            Terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
            Parts = parts ?? throw new ArgumentNullException(nameof(parts));
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            HomeSite = homeSite ?? throw new ArgumentNullException(nameof(homeSite));
            HomeBody = homeBody;
            Contact = contact ?? ContactSettings.Default;
            HeightFields = heightFields;
            LandSea = landSea ?? new LandSeaMaskRegistry();
            Settings = settings ?? SimulationSettings.Default;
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
        public ContactSettings Contact { get; }

        /// <summary>The height fields committed in the step; null when none are (the only optional phase).</summary>
        public IHeightFieldRegistry HeightFields { get; }

        public LandSeaMaskRegistry LandSea { get; }
        public SimulationSettings Settings { get; }
        public ISimulationEventSink Events { get; }
        public IStepProbe Probe { get; }
    }
}

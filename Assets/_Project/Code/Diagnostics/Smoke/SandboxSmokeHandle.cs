using System;
using Spatium.Core.Simulation;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Hud;
using Spatium.Gameplay.Planning;
using Spatium.Gameplay.Session;
using Spatium.Meta.Saves;
using Spatium.UI.Hud;
using Spatium.UI.Saves;
using VContainer.Unity;

namespace Spatium.Diagnostics.Smoke
{
    /// <summary>The flight's controls a player drives with keys and the menu: the ascent program (<c>G</c>), warp (<c>;</c> and the rate), F5/F9, EXIT.</summary>
    public sealed class SmokeFlightControls
    {
        public SmokeFlightControls(IAutopilot autopilot, IWarpCommands warp, IWarpToEvent warpToEvent, IQuickSaveKeys saveKeys, IFlightMenu menu)
        {
            Autopilot = autopilot;
            Warp = warp;
            WarpToEvent = warpToEvent;
            SaveKeys = saveKeys;
            Menu = menu;
        }

        public IAutopilot Autopilot { get; }
        public IWarpCommands Warp { get; }
        public IWarpToEvent WarpToEvent { get; }
        public IQuickSaveKeys SaveKeys { get; }
        public IFlightMenu Menu { get; }
    }

    /// <summary>What the smoke flight reads: the session gate, the universe (its reader, and the state for its hash), the pad, the HUD, the orbit.</summary>
    public sealed class SmokeFlightReadouts
    {
        readonly UniverseState _state;
        readonly IStateHasher _hasher;

        public SmokeFlightReadouts(ISessionGate gate, IUniverseReader universe, UniverseState state, IStateHasher hasher, IPadWindowModel pad, IFlightHudModel hud,
            IOrbitReader orbits)
        {
            _hasher = hasher;
            Gate = gate;
            Universe = universe;
            _state = state;
            Pad = pad;
            Hud = hud;
            Orbits = orbits;
        }

        public ISessionGate Gate { get; }
        public IUniverseReader Universe { get; }
        public IPadWindowModel Pad { get; }
        public IFlightHudModel Hud { get; }
        public IOrbitReader Orbits { get; }

        /// <summary>The universe's state hash, through Core's injected hasher (the one the scripted missions print).</summary>
        public ulong StateHash() => _hasher.Hash(_state);
    }

    /// <summary>The flight's saves as the save keys see them: the catalogue, the loader's count, this flight's id.</summary>
    public sealed class SmokeFlightSaves
    {
        public SmokeFlightSaves(ISaveCatalogue catalogue, IFlightLoader loader, IFlightIdentity flight)
        {
            Catalogue = catalogue;
            Loader = loader;
            Flight = flight;
        }

        public ISaveCatalogue Catalogue { get; }
        public IFlightLoader Loader { get; }
        public IFlightIdentity Flight { get; }
    }

    /// <summary>A sandbox session's handle for the smoke flight; attaches when the session's scope starts, detaches when it ends.</summary>
    public sealed class SandboxSmokeHandle : IStartable, IDisposable
    {
        readonly ISmokeSceneSink _sink;

        public SandboxSmokeHandle(SmokeFlightControls controls, SmokeFlightReadouts readouts, SmokeFlightSaves saves, ISmokeSceneSink sink)
        {
            Controls = controls;
            Readouts = readouts;
            Saves = saves;
            _sink = sink;
        }

        public SmokeFlightControls Controls { get; }
        public SmokeFlightReadouts Readouts { get; }
        public SmokeFlightSaves Saves { get; }

        public void Start() => _sink.Attach(this);

        public void Dispose() => _sink.Detach(this);
    }
}

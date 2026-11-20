using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Spatium.Core.Assembly;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Assets;
using Spatium.Services.Runtime;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Spatium.Tests.EditMode.Gameplay.Flow
{
    /// <summary>
    /// The game flow (rules §4): Entry → Assembly → Sandbox → revert to launch → revert to assembly, each move loading its
    /// state's scene and entering its state, with the requests the next scene's scope reads carried through unchanged — the
    /// launched design comes back as the "as launched" snapshot.
    /// </summary>
    public sealed class GameFlowServiceTests
    {
        sealed class RecordingAssets : IAssetService
        {
            public readonly List<string> Scenes = new List<string>();

            public UniTask<T> LoadAsync<T>(string address, CancellationToken cancellationToken = default) where T : Object =>
                throw new NotSupportedException("The flow loads scenes only.");

            public void Release(string address)
            {
            }

            public UniTask LoadSceneAsync(string address, CancellationToken cancellationToken = default)
            {
                Scenes.Add(address);
                return UniTask.CompletedTask;
            }
        }

        sealed class OneStockVehicle : IStockVehicles
        {
            public OneStockVehicle(StockVehicle vehicle) => All = new[] { vehicle };

            public IReadOnlyList<StockVehicle> All { get; }

            public StockVehicle Default => All[0];

            public bool TryGet(string id, out StockVehicle vehicle)
            {
                vehicle = All[0].Id == id ? All[0] : null;
                return vehicle != null;
            }
        }

        GameFlowConfig _config;
        GameFlowStateMachine _machine;
        RecordingAssets _assets;
        GameFlowService _flow;
        StockVehicle _lv1;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameFlowConfig>();
            _machine = new GameFlowStateMachine();
            _machine.Register(new BootFlowState());
            _machine.Register(new EntryFlowState());
            _machine.Register(new AssemblyFlowState());
            _machine.Register(new SandboxFlowState());
            _machine.ChangeTo<BootFlowState>();
            _assets = new RecordingAssets();
            _lv1 = new StockVehicle("lv1", "LV-1", Blueprint("LV-1"), VehicleAscentProgram.Defaults);
            _flow = new GameFlowService(_machine, _assets, _config, new StartupOptions(StartScreen.Entry), new OneStockVehicle(_lv1),
                new FlowRequests(new DesignWorkspace(), _config));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        static VehicleBlueprint Blueprint(string name) => new VehicleBlueprint(name, Array.Empty<PartPlacement>(), Array.Empty<BlueprintStage>());

        static void Run(UniTask move) => move.GetAwaiter().GetResult();

        [Test]
        public void Entry_to_assembly_to_sandbox_and_back_carries_the_requests_and_enters_each_state()
        {
            Run(_flow.EnterStartScreenAsync(CancellationToken.None));
            Assert.That(_machine.Current, Is.TypeOf<EntryFlowState>());

            Run(_flow.EnterAssemblyAsync(AssemblyRequest.NewDesign("Untitled vehicle"), CancellationToken.None));
            Assert.That(_machine.Current, Is.TypeOf<AssemblyFlowState>());
            Assert.That(_flow.CurrentAssembly.Kind, Is.EqualTo(AssemblyOpenKind.NewDesign));

            // Launch from the hall: the blueprint flies, the immutable design value is the "as launched" snapshot.
            VehicleDesign launched = VehicleDesign.Empty("My vehicle");
            VehicleBlueprint flown = Blueprint("My vehicle");
            var session = new SessionRequest(flown, VehicleAscentProgram.Derived(1.3), AssemblyRequest.Open(launched), string.Empty);
            Run(_flow.EnterSandboxAsync(session, CancellationToken.None));
            Assert.That(_machine.Current, Is.TypeOf<SandboxFlowState>());
            Assert.That(_flow.CurrentSession.Vehicle, Is.SameAs(flown));

            // Revert to launch: the sandbox reloads with the same request.
            Run(_flow.RestartSandboxAsync(CancellationToken.None));
            Assert.That(_machine.Current, Is.TypeOf<SandboxFlowState>());
            Assert.That(_flow.CurrentSession, Is.SameAs(session));

            // Revert to assembly: the hall reopens the launched design.
            Run(_flow.RevertToAssemblyAsync(CancellationToken.None));
            Assert.That(_machine.Current, Is.TypeOf<AssemblyFlowState>());
            Assert.That(_flow.CurrentAssembly.Kind, Is.EqualTo(AssemblyOpenKind.Design));
            Assert.That(_flow.CurrentAssembly.Design, Is.SameAs(launched));

            Assert.That(_assets.Scenes, Is.EqualTo(new[]
            {
                _config.EntrySceneAddress, _config.AssemblySceneAddress, _config.SandboxSceneAddress, _config.SandboxSceneAddress,
                _config.AssemblySceneAddress,
            }));
        }

        [Test]
        public void A_stock_flight_flies_the_stock_blueprint_and_reverts_to_a_copy_of_it()
        {
            _flow = new GameFlowService(_machine, _assets, _config, new StartupOptions(StartScreen.Sandbox), new OneStockVehicle(_lv1),
                new FlowRequests(new DesignWorkspace(), _config));

            Run(_flow.EnterStartScreenAsync(CancellationToken.None));
            Assert.That(_machine.Current, Is.TypeOf<SandboxFlowState>());
            Assert.That(_flow.CurrentSession.Vehicle, Is.SameAs(_lv1.Blueprint));

            Run(_flow.RevertToAssemblyAsync(CancellationToken.None));
            Assert.That(_machine.Current, Is.TypeOf<AssemblyFlowState>());
            Assert.That(_flow.CurrentAssembly.Kind, Is.EqualTo(AssemblyOpenKind.BlueprintCopy));
            Assert.That(_flow.CurrentAssembly.Blueprint, Is.SameAs(_lv1.Blueprint));
            Assert.That(_flow.CurrentAssembly.Name, Is.EqualTo("LV-1" + _config.CopySuffix));
        }
    }
}

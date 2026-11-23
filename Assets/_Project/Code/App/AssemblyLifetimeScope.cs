using System;
using Spatium.App.Installers;
using Spatium.App.Storage;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Cameras;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Session;
using Spatium.Gameplay.Vehicles;
using Spatium.Gameplay.Vehicles.Data;
using Spatium.Meta.Crafts;
using Spatium.Services.Input;
using Spatium.Services.Runtime;
using Spatium.Services.Storage;
using Spatium.UI.Assembly;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Spatium.App
{
    /// <summary>
    /// The assembly hall's composition root: the Core assembly model (through <see cref="AssemblyModelInstaller"/>), craft
    /// storage, the hall's input, camera, views and presenters, the screen's UI (<see cref="AssemblyScreenInstaller"/>), and its
    /// startup list. Parented to
    /// <see cref="RootLifetimeScope"/>; the scene and these references are written by <c>AssemblySceneBuilder</c>.
    /// </summary>
    public sealed class AssemblyLifetimeScope : LifetimeScope
    {
        [Header("Data")]
        [SerializeField] PartLibraryAsset _partLibrary;
        [SerializeField] UniverseAsset _universe;
        [SerializeField] AssemblyHallSettings _hallSettings;
        [SerializeField] AssemblyCameraSettings _cameraSettings;
        [SerializeField] AssemblyPresentationSettings _presentation;
        [SerializeField] AssemblyInteractionSettings _interaction;
        [Tooltip("The ascent program's defaults a design from the hall flies: its acceleration limit, target orbit and azimuth feed the read-outs.")]
        [SerializeField] FlightControlSettings _flightControl;

        [Header("Scene")]
        [SerializeField] CameraView _camera;
        [SerializeField] AssemblyHallView _hall;
        [SerializeField] VehicleRoot _designRoot;
        [SerializeField] AssemblyScreenView _screen;

        protected override void Configure(IContainerBuilder builder)
        {
            RequireReferences();

            builder.RegisterInstance(_partLibrary);
            builder.RegisterInstance(_hallSettings);
            builder.RegisterInstance(_cameraSettings);
            builder.RegisterInstance(_presentation);
            builder.RegisterInstance(_interaction);
            AssemblyModelInstaller.Register(builder, _partLibrary, _universe, _hallSettings, _flightControl);
            builder.Register<ICraftStorage>(
                resolver => new FileCraftStorage(new FileTextStore(resolver.Resolve<IStoragePaths>().CraftDirectory, FileCraftStorage.Extension)),
                Lifetime.Scoped);
            builder.Register<StockCrafts>(Lifetime.Scoped).As<IStockCrafts>();

            RegisterPresentation(builder);
            RegisterStartup(builder);

            builder.RegisterEntryPoint<AssemblyLoop>();
            builder.RegisterEntryPoint<AssemblySessionController>();
        }

        void RequireReferences()
        {
            if (_partLibrary == null || _universe == null || _hallSettings == null || _cameraSettings == null || _presentation == null || _interaction == null
                || _flightControl == null || _camera == null || _hall == null || _designRoot == null || _screen == null)
            {
                throw new InvalidOperationException($"{nameof(AssemblyLifetimeScope)} is missing references. Run Spatium/Setup/Set up project.");
            }
        }

        void RegisterPresentation(IContainerBuilder builder)
        {
            builder.RegisterComponent(_camera);
            builder.RegisterComponent(_hall);
            builder.RegisterComponent(_designRoot);

            builder.Register<InputSystemAssemblyControls>(Lifetime.Scoped).As<IAssemblyInput, ICameraInput>();
            builder.Register<SessionGate>(Lifetime.Scoped).As<ISessionGate, ISessionGateControl>();
            builder.Register<PartVisualLibrary>(Lifetime.Scoped).AsSelf().As<IPartVisualLibrary>();
            builder.Register<AssemblyViewFactory>(Lifetime.Scoped).As<IAssemblyViewFactory, IPartPickIndex>();
            builder.Register<AssemblySelection>(Lifetime.Scoped).As<IAssemblySelection, IAssemblySelectionControl>();
            builder.Register<DesignPresenter>(Lifetime.Scoped).AsSelf().As<IDesignLayout, IDesignBounds>();
            builder.Register<PhysicsPartPicker>(Lifetime.Scoped).As<IPartPicker>();
            builder.Register<NodeTargets>(Lifetime.Scoped).As<INodeTargets>();
            builder.Register<AssemblyInteraction>(Lifetime.Scoped).AsSelf().As<IAssemblyInteraction, IAssemblyCommands, IAssemblyPointerControl>();
            builder.Register<AssemblyInputPresenter>(Lifetime.Scoped);
            builder.Register<GhostPresenter>(Lifetime.Scoped);
            builder.Register<NodeMarkerPresenter>(Lifetime.Scoped);
            builder.Register<AssemblyCameraPresenter>(Lifetime.Scoped).AsSelf().As<IAssemblyCameraCommands, IAssemblyCameraPose>();
            builder.Register<HallPresenter>(Lifetime.Scoped);
            builder.Register<AssemblySessionCommands>(Lifetime.Scoped).AsSelf().As<IAssemblySessionCommands>();
            AssemblyScreenInstaller.Register(builder, _screen);

            // The frame order, written out: the design (rebuilt on edits) → pointer and keys (left to the UI over its panels) → placement
            // (node fits, the ghost's pose) → the ghost → node markers → camera → the hall's cut-away (reads the camera) → the screen: its
            // read models (analysis on a design change), the file session, the flows and keys (launch, files), then the panels.
            builder.Register(
                resolver => new FramePresenterOrder(
                    resolver.Resolve<DesignPresenter>(),
                    resolver.Resolve<AssemblyInputPresenter>(),
                    resolver.Resolve<AssemblyInteraction>(),
                    resolver.Resolve<GhostPresenter>(),
                    resolver.Resolve<NodeMarkerPresenter>(),
                    resolver.Resolve<AssemblyCameraPresenter>(),
                    resolver.Resolve<HallPresenter>(),
                    resolver.Resolve<AssemblyScreenModel>(),
                    resolver.Resolve<SystemsHallModel>(),
                    resolver.Resolve<CatalogueModel>(),
                    resolver.Resolve<CraftFileSession>(),
                    resolver.Resolve<AssemblyFlows>(),
                    resolver.Resolve<AssemblyKeysPresenter>(),
                    resolver.Resolve<ToolbarPresenter>(),
                    resolver.Resolve<CataloguePresenter>(),
                    resolver.Resolve<EngineeringPresenter>(),
                    resolver.Resolve<SystemsHallPresenter>(),
                    resolver.Resolve<StageStackPresenter>(),
                    resolver.Resolve<ChecklistPresenter>(),
                    resolver.Resolve<PartPanelPresenter>(),
                    resolver.Resolve<OverlayPresenter>(),
                    resolver.Resolve<CraftBrowserPresenter>()),
                Lifetime.Scoped);
        }

        /// <summary>The hall's startup sequence, written out (rules §3): part art → the requested design.</summary>
        static void RegisterStartup(IContainerBuilder builder)
        {
            builder.Register<OpenRequestedDesignCommand>(Lifetime.Scoped);
            builder.Register<WarmAssemblyViewsCommand>(Lifetime.Scoped);
            builder.Register(
                resolver => new AssemblyStartOrder(
                    resolver.Resolve<PartVisualLibrary>(),
                    resolver.Resolve<OpenRequestedDesignCommand>(),
                    resolver.Resolve<WarmAssemblyViewsCommand>()),
                Lifetime.Scoped);
            builder.Register<AssemblyStartCommand>(Lifetime.Scoped).As<IAssemblyStartCommand>();
        }
    }
}

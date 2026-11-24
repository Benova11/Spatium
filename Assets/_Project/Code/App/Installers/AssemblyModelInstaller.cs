using Spatium.Core.Aerodynamics;
using Spatium.Core.Assembly;
using Spatium.Core.Atmosphere;
using Spatium.Core.Bodies;
using Spatium.Core.Contact;
using Spatium.Core.Simulation;
using Spatium.Core.Structure;
using Spatium.Core.Vehicles;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Bodies;
using Spatium.Gameplay.Flight;
using Spatium.Gameplay.Vehicles.Data;
using VContainer;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The Core assembly model for the hall's scope (Sprint 3 T1, wired as its test rig wires it): a placeholder-aware part
    /// catalogue; the flight's own services the read-outs run on (mass, topology, stage stack over a detached universe, the
    /// aerodynamics phase on reference conditions, the rigid structural model with the surface hold); the rules, geometry,
    /// staging, editor, analysis, preview and checklist; and the facade the hall's presenters take. Core's tunables are its
    /// defaults with the hall's clear height from <see cref="AssemblyHallSettings"/>; the ascent program a design flies —
    /// <see cref="FlightControlSettings"/>' defaults — gives the burnout cases their acceleration limit and the mission
    /// targets their orbit and azimuth, with the launch site from the universe (each number has one home).
    /// </summary>
    public static class AssemblyModelInstaller
    {
        public static void Register(IContainerBuilder builder, PartLibraryAsset parts, UniverseAsset universe, AssemblyHallSettings hall,
            FlightControlSettings flight)
        {
            AssemblySettings defaults = AssemblySettings.Default;
            builder.RegisterInstance(new AssemblySettings(defaults.PartLimit, defaults.RollStep, defaults.DiameterTolerance, defaults.NodeMatchTolerance,
                hall.ClearHeight, defaults.UndoMemoryBudgetBytes, defaults.LaunchBody, defaults.WeakStageThrustToWeight));
            builder.RegisterInstance(NodeKindTable.Default);
            builder.RegisterInstance(NodePairingTable.Default);
            Spatium.Core.Flight.AscentParameters program = flight.AscentProgram;
            builder.RegisterInstance(ReferenceLoadCases.Default.WithAscentAccelerationLimit(program.MaxAcceleration));
            builder.RegisterInstance(ReferenceAscent.Default);
            Spatium.Core.Bodies.LaunchSite site = BodyDefinitionMapper.ToLaunchSite(universe);
            builder.Register(resolver => MissionTargetCatalog.For(resolver.Resolve<IBodyCatalog>().Get(site.Body), site, program.LaunchAzimuth,
                program.TargetAltitude), Lifetime.Scoped);

            // Definitions cross into Core as plain records (rules §9); a part a craft file names but the catalogue lacks loads as a placeholder.
            builder.Register(_ => new PlaceholderPartCatalog(VehicleDefinitionMapper.ToCatalog(parts)), Lifetime.Scoped).As<IPartCatalog, IMissingParts>();
            builder.Register<IBodyCatalog>(_ => BodyDefinitionMapper.ToCatalog(universe), Lifetime.Scoped);

            RegisterFlightServices(builder);
            RegisterModel(builder);
            // The SYSTEMS section (S6 T4, UX living-vehicle §8). The hall's scope does not hold the simulation settings asset: Core's design values
            // until a scene rebuild gives it the asset (they are the asset's seeds; the producer's setup wires it).
            builder.RegisterInstance(Spatium.Core.Power.PowerSettings.Default);
            builder.Register<IVehicleSystemsAnalysis>(resolver => new VehicleSystemsAnalysis(resolver.Resolve<IPartCatalog>(), resolver.Resolve<IBodyCatalog>(),
                resolver.Resolve<Spatium.Core.Power.PowerSettings>(), Spatium.Core.Comms.CommsSettings.Default), Lifetime.Scoped);
            // The stage a part flies with and the stages' roles, for the section's names (S6 T6: S11 RETURN 400 · capsule 60 kg).
            builder.Register<PartStages>(Lifetime.Scoped).As<IPartStages>();
            builder.Register(resolver => new StageRoles(new UniverseState(), resolver.Resolve<IPartCatalog>(), resolver.Resolve<IVehicleTopology>()),
                Lifetime.Scoped).As<IStageRoles>();
            builder.Register<AssemblyModel>(Lifetime.Scoped).As<IAssemblyModel>();
        }

        /// <summary>The flight's services the read-outs reuse, so the hall's numbers are the ones that fly.</summary>
        static void RegisterFlightServices(IContainerBuilder builder)
        {
            builder.Register<MassPropertiesCalculator>(Lifetime.Scoped).As<IMassProperties, IMassPropertiesRecorder, IPartMassDistribution>();
            builder.Register<VehicleTopology>(Lifetime.Scoped).As<IVehicleTopology>();
            builder.Register<VehicleExtents>(Lifetime.Scoped).As<IVehicleExtents>();
            builder.Register<VehicleModuleQuery>(Lifetime.Scoped).As<IVehicleModuleQuery>();
            builder.Register<VehicleSupport>(Lifetime.Scoped).As<IVehicleSupport>();
            builder.Register<PropellantSource>(Lifetime.Scoped).As<IPropellantSource>();
            // The stage stack's design-time entry never adds to a universe: a detached, empty one.
            builder.Register(resolver => new StageStack(new UniverseState(), resolver.Resolve<IPartCatalog>(), resolver.Resolve<IVehicleTopology>()),
                Lifetime.Scoped).As<IStageStack>();
            builder.Register<BodyFrames>(Lifetime.Scoped).As<IBodyFrames>();
            builder.Register<SurfaceHold>(Lifetime.Scoped).As<IVehicleHold>();
            builder.Register<RigidStructuralModel>(Lifetime.Scoped).As<IStructuralModel>();
            builder.Register<LayeredAtmosphereModel>(Lifetime.Scoped).As<IAtmosphereModel>();
            builder.Register<StackShadowing>(Lifetime.Scoped).As<IStackShadowing>();
            builder.Register<HeatShieldWake>(Lifetime.Scoped).As<IHeatShieldWake>();
            builder.Register<ReferenceFlightConditions>(Lifetime.Scoped).As<IReferenceFlightConditions>();
            // The aerodynamics phase on the reference conditions (its own instance; flight's runs in the sandbox scope).
            builder.Register(resolver => new ReferenceAerodynamics(
                    new AerodynamicsPhase(resolver.Resolve<IPartCatalog>(), resolver.Resolve<IMassProperties>(), resolver.Resolve<IStackShadowing>(),
                        resolver.Resolve<IReferenceFlightConditions>(), resolver.Resolve<IHeatShieldWake>()),
                    resolver.Resolve<IReferenceFlightConditions>(), resolver.Resolve<ReferenceLoadCases>()),
                Lifetime.Scoped).As<IReferenceAerodynamics>();
        }

        static void RegisterModel(IContainerBuilder builder)
        {
            builder.Register<AttachmentRules>(Lifetime.Scoped).As<IAttachmentRules>();
            builder.Register<AdapterQuery>(Lifetime.Scoped).As<IAdapterQuery>();
            builder.Register<DesignGeometryService>(Lifetime.Scoped).As<IDesignGeometry>();
            builder.Register<StageActionTable>(Lifetime.Scoped).As<IStageActionTable>();
            builder.Register<StagingTopologyBuilder>(Lifetime.Scoped).As<IStagingTopologyBuilder>();
            builder.Register<PayloadHardware>(Lifetime.Scoped).As<IPayloadHardware>();
            builder.Register<AutoStaging>(Lifetime.Scoped).As<IAutoStaging>();
            builder.Register<DesignBlueprintConverter>(Lifetime.Scoped).As<IDesignBlueprintConverter>();
            builder.Register<StagingOperations>(Lifetime.Scoped).As<IStagingOperations>();
            builder.Register<SymmetryPlanner>(Lifetime.Scoped).As<ISymmetryPlanner>();
            builder.Register<DesignRerooting>(Lifetime.Scoped).As<IDesignRerooting>();
            builder.Register<TweakableRules>(Lifetime.Scoped).As<ITweakableRules>();
            builder.Register<DesignOperations>(Lifetime.Scoped).As<IDesignOperations>();
            builder.Register<DesignHistory>(Lifetime.Scoped).As<IDesignHistory>();
            builder.Register<VehicleDesignEditor>(Lifetime.Scoped).As<IVehicleDesignEditor, IStagingEditor, IDesignUndo, IVehicleDesignSource>();
            builder.Register<StagingChecks>(Lifetime.Scoped).As<IStagingChecks>();
            builder.Register<StageConditionResolver>(Lifetime.Scoped).As<IStageConditionResolver>();
            builder.Register<DesignVehicleBuilder>(Lifetime.Scoped).As<IDesignVehicleBuilder>();
            builder.Register<EnginePropellantCheck>(Lifetime.Scoped).As<IEnginePropellantCheck>();
            builder.Register<DesignStagePerformance>(Lifetime.Scoped).As<IDesignStagePerformance>();
            builder.Register<StageBurnouts>(Lifetime.Scoped).As<IStageBurnouts>();
            builder.Register<ReferenceThrust>(Lifetime.Scoped).As<IReferenceThrust>();
            builder.Register<MaxQTrim>(Lifetime.Scoped).As<IMaxQTrim>();
            builder.Register<DesignCentres>(Lifetime.Scoped).As<IDesignCentres>();
            builder.Register<DesignLoads>(Lifetime.Scoped).As<IDesignLoads>();
            builder.Register<DeltaVBudgetCalculator>(Lifetime.Scoped).As<IDeltaVBudget>();
            builder.Register<DesignAnalysis>(Lifetime.Scoped).As<IDesignAnalysis>();
            builder.Register<PlacementPreviewService>(Lifetime.Scoped).As<IPlacementPreview>();
            builder.Register<DesignChecklistService>(Lifetime.Scoped).As<IDesignChecklist>();
            builder.Register<LaunchReadiness>(Lifetime.Scoped).As<ILaunchReadiness>();
        }
    }
}

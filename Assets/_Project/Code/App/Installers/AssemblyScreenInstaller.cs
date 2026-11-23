using Spatium.Gameplay.Assembly;
using Spatium.Meta.Crafts;
using Spatium.UI.Assembly;
using Spatium.UI.Formatting;
using VContainer;
using VContainer.Unity;
using Spatium.Gameplay.Ui;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The assembly screen (vehicle-assembly UX spec): its read models (Spatium.Gameplay), the craft library and the file
    /// session behind the top bar (Spatium.Meta, Spatium.UI), the view, the pointer gate the hall's input reads, and the
    /// presenters. Their place in the hall's frame order is written out in <see cref="AssemblyLifetimeScope"/>.
    /// </summary>
    static class AssemblyScreenInstaller
    {
        public static void Register(IContainerBuilder builder, AssemblyScreenView view)
        {
            builder.RegisterComponent(view);
            builder.Register<AssemblyUiGate>(Lifetime.Scoped).As<IUiGate>();

            // Read models (Spatium.Gameplay.Assembly).
            builder.Register<AssemblyScreenModel>(Lifetime.Scoped).AsSelf().As<IAssemblyScreenModel, IAssemblyScreenModelControl>();
            builder.Register<StageConditionChoices>(Lifetime.Scoped).As<IStageConditionChoices>();
            builder.Register<SystemsHallSources>(Lifetime.Scoped);
            builder.Register<SystemsHallModel>(Lifetime.Scoped).AsSelf().As<ISystemsHallModel>();
            builder.Register<AssemblyScreenCommands>(Lifetime.Scoped).As<IAssemblyScreenCommands>();
            builder.Register<CatalogueEntryFactory>(Lifetime.Scoped).As<ICatalogueEntryFactory>();
            builder.Register<CatalogueModel>(Lifetime.Scoped).AsSelf().As<ICatalogueModel, ICatalogueCommands>();
            builder.Register<PartDetailsQuery>(Lifetime.Scoped).As<IPartDetailsQuery>();

            // Craft files (Spatium.Meta) and the session over them.
            builder.RegisterInstance(CraftMigrationTable.Default);
            builder.Register<CraftFileSerializer>(Lifetime.Scoped).As<ICraftFileSerializer>();
            builder.Register<CraftLibrary>(Lifetime.Scoped).As<ICraftLibrary>();
            builder.Register<CraftFileContext>(Lifetime.Scoped);
            builder.Register<CraftFileSession>(Lifetime.Scoped).AsSelf().As<ICraftFileSession>();

            // Presentation (Spatium.UI).
            builder.Register<UnitFormatter>(Lifetime.Scoped).As<IUnitFormatter>();
            builder.Register<AssemblyText>(Lifetime.Scoped).As<IAssemblyText>();
            builder.Register<PartPanelFiller>(Lifetime.Scoped).As<IPartPanelFiller>();
            builder.Register<AssemblyUiState>(Lifetime.Scoped).As<IAssemblyUiState, IAssemblyUiCommands>();
            builder.Register<AssemblyReadouts>(Lifetime.Scoped);
            builder.Register<AssemblyHall>(Lifetime.Scoped);
            builder.Register<AssemblyPanelContext>(Lifetime.Scoped);
            builder.Register<AssemblyFlows>(Lifetime.Scoped).AsSelf().As<IAssemblyFlows>();
            builder.Register<AssemblyKeysPresenter>(Lifetime.Scoped);
            builder.Register<ToolbarPresenter>(Lifetime.Scoped);
            builder.Register<CataloguePresenter>(Lifetime.Scoped);
            builder.Register<EngineeringPresenter>(Lifetime.Scoped);
            builder.Register<SystemsHallPresenter>(Lifetime.Scoped);
            builder.Register<StageStackPresenter>(Lifetime.Scoped);
            builder.Register<ChecklistPresenter>(Lifetime.Scoped);
            builder.Register<PartPanelPresenter>(Lifetime.Scoped);
            builder.Register<OverlayPresenter>(Lifetime.Scoped);
            builder.Register<CraftBrowserPresenter>(Lifetime.Scoped);
        }
    }
}

using Spatium.Gameplay.Company.Desk;
using Spatium.UI.Company;
using VContainer;
using VContainer.Unity;

namespace Spatium.App.Installers
{
    /// <summary>
    /// The design desk (S8 T5): its working state and what it asks of the read models off the frame (Spatium.Gameplay), and its passive
    /// view and presenter (Spatium.UI). It issues the company's commands like every screen (<c>ICompanyCommands</c>) and has the proof
    /// service fly a draft; nothing here is a rule.
    /// </summary>
    static class CompanyDeskInstaller
    {
        public static void Register(IContainerBuilder builder, DesignDeskView desk)
        {
            // The desk's own thread for the read models' slow answers: results come back on the main thread at its tick.
            builder.RegisterEntryPoint<ThreadedDeskWorker>().As<IDeskWorker>();
            builder.Register<DeskReadings>(Lifetime.Scoped).As<IDeskReadings>();
            builder.Register<DeskProving>(Lifetime.Scoped).As<IDeskProving>();
            builder.Register<DeskSources>(Lifetime.Scoped);
            builder.Register<DesignDesk>(Lifetime.Scoped).As<IDesignDesk>();

            builder.RegisterComponent(desk).As<IDesignDeskView>();
            builder.Register<DeskScreen>(Lifetime.Scoped);
            builder.Register<DeskPanels>(Lifetime.Scoped).As<IDeskPanels>();
            builder.RegisterEntryPoint<DesignDeskPresenter>().AsSelf().As<IDesignDeskCommands>();
        }
    }
}

using System;
using Spatium.App.Installers;
using Spatium.Gameplay.Flow;
using Spatium.Services.Settings;
using Spatium.UI.Entry;
using Spatium.UI.Saves;
using Spatium.UI.Settings;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Spatium.App
{
    /// <summary>
    /// The entry screen's composition root: its view, the commands behind its buttons, and (S6 T6b) the saves on disk — CONTINUE, the
    /// LOAD… page — and the SETTINGS page. Parented to <see cref="RootLifetimeScope"/>; the scene is written by <c>EntrySceneBuilder</c>.
    /// </summary>
    public sealed class EntryLifetimeScope : LifetimeScope
    {
        [SerializeField] EntryScreenView _view;
        [SerializeField] SaveScreenView _saveScreen;
        [SerializeField] SettingsScreenView _settingsScreen;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_view == null || _saveScreen == null || _settingsScreen == null)
            {
                throw new InvalidOperationException($"{nameof(EntryLifetimeScope)} is missing references. Run Spatium/Setup/Set up project.");
            }

            builder.RegisterComponent(_view);
            builder.Register<EntryCommands>(Lifetime.Scoped).As<IEntryCommands>();
            SaveScreenInstaller.RegisterEntry(builder, _saveScreen, _settingsScreen);
            builder.Register<EntrySaves>(Lifetime.Scoped);
            builder.RegisterEntryPoint<EntryScreenPresenter>().AsSelf().As<IEntryContinue>();
            builder.RegisterEntryPoint<EntryPagesTicker>();
            builder.RegisterEntryPoint<DisplaySettingsPresenter>(
                resolver => new DisplaySettingsPresenter(resolver.Resolve<EntryScreenView>(), resolver.Resolve<IUserSettings>()), Lifetime.Scoped);
#if SPATIUM_SMOKE
            SmokeInstaller.RegisterEntry(builder);
#endif
        }
    }
}

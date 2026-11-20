using System;
using Spatium.Gameplay.Flow;
using Spatium.UI.Entry;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Spatium.App
{
    /// <summary>
    /// The entry screen's composition root: its view and the commands behind its buttons. Parented to
    /// <see cref="RootLifetimeScope"/>; the scene is written by <c>EntrySceneBuilder</c>.
    /// </summary>
    public sealed class EntryLifetimeScope : LifetimeScope
    {
        [SerializeField] EntryScreenView _view;

        protected override void Configure(IContainerBuilder builder)
        {
            if (_view == null)
            {
                throw new InvalidOperationException($"{nameof(EntryLifetimeScope)} is missing references. Run Spatium/Setup/Set up project.");
            }

            builder.RegisterComponent(_view);
            builder.Register<EntryCommands>(Lifetime.Scoped).As<IEntryCommands>();
            builder.RegisterEntryPoint<EntryScreenPresenter>();
        }
    }
}

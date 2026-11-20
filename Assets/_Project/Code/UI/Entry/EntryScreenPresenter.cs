using System;
using System.Collections.Generic;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Runtime;
using VContainer.Unity;

namespace Spatium.UI.Entry
{
    /// <summary>
    /// Fills the entry screen once its document is built — the stock vehicles from <see cref="IEntryCommands"/>, the version —
    /// and turns its buttons into <see cref="IEntryCommands"/>; unsubscribes with the entry scope.
    /// </summary>
    public sealed class EntryScreenPresenter : ITickable, IDisposable
    {
        readonly EntryScreenView _view;
        readonly IEntryCommands _commands;
        readonly IAppVersion _version;
        bool _bound;

        public EntryScreenPresenter(EntryScreenView view, IEntryCommands commands, IAppVersion version)
        {
            _view = view;
            _commands = commands;
            _version = version;
        }

        public void Tick()
        {
            if (_bound || !_view.TryBind())
            {
                return;
            }

            _bound = true;
            IReadOnlyList<StockVehicle> stock = _commands.StockVehicles;
            var labels = new List<string>(stock.Count);
            for (int i = 0; i < stock.Count; i++)
            {
                labels.Add(stock[i].Name);
            }

            _view.SetStock(labels);
            _view.SetVersion("v" + _version.Version);
            _view.AssembleClicked += OnAssemble;
            _view.FlyClicked += OnFly;
            _view.QuitClicked += OnQuit;
        }

        public void Dispose()
        {
            _view.AssembleClicked -= OnAssemble;
            _view.FlyClicked -= OnFly;
            _view.QuitClicked -= OnQuit;
        }

        void OnAssemble() => _commands.Assemble();

        void OnFly(int index) => _commands.FlyStock(_commands.StockVehicles[index].Id);

        void OnQuit() => _commands.Quit();
    }
}

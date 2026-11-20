using System;
using System.Collections.Generic;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using VContainer.Unity;

namespace Spatium.UI.Entry
{
    /// <summary>Fills the entry screen and turns its buttons into <see cref="IEntryCommands"/>; unsubscribes with the entry scope.</summary>
    public sealed class EntryScreenPresenter : IStartable, IDisposable
    {
        readonly EntryScreenView _view;
        readonly IEntryCommands _commands;

        public EntryScreenPresenter(EntryScreenView view, IEntryCommands commands)
        {
            _view = view;
            _commands = commands;
        }

        public void Start()
        {
            _view.Build("SPATIUM");
            _view.AddAssembleButton("ASSEMBLE");
            IReadOnlyList<StockVehicle> stock = _commands.StockVehicles;
            for (int i = 0; i < stock.Count; i++)
            {
                _view.AddFlyButton("FLY " + stock[i].Name, i);
            }

            _view.AddQuitButton("QUIT");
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

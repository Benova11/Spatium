using System;
using System.Collections.Generic;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using Spatium.Services.Runtime;
using VContainer.Unity;

namespace Spatium.UI.Entry
{
    /// <summary>
    /// Fills the entry screen once its document is built — the mission's label (<c>FLY TO THE MOON AND BACK - LV-9</c>), the stock
    /// vehicles from <see cref="IEntryCommands"/>, the version (<c>Early Access 0.5</c>) —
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
            bool mission = _commands.TryGetMissionVehicle(out StockVehicle vehicle);
            _view.SetMission(MissionLabel + (mission ? " - " + vehicle.Name : string.Empty), mission);
            _view.SetVersion(VersionPrefix + _version.Version);
            _view.MissionClicked += OnMission;
            _view.AssembleClicked += OnAssemble;
            _view.FlyClicked += OnFly;
            _view.QuitClicked += OnQuit;
        }

        /// <summary>The primary action's words; the vehicle's name follows.</summary>
        const string MissionLabel = "FLY TO THE MOON AND BACK";

        /// <summary>The build's release stage (UX gate N4): <c>Early Access 0.5</c>.</summary>
        const string VersionPrefix = "Early Access ";

        public void Dispose()
        {
            _view.MissionClicked -= OnMission;
            _view.AssembleClicked -= OnAssemble;
            _view.FlyClicked -= OnFly;
            _view.QuitClicked -= OnQuit;
        }

        void OnMission() => _commands.FlyMission();

        void OnAssemble() => _commands.Assemble();

        void OnFly(int index) => _commands.FlyStock(_commands.StockVehicles[index].Id);

        void OnQuit() => _commands.Quit();
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Flow;
using Spatium.Gameplay.Vehicles;
using Spatium.Meta.Saves;
using Spatium.Services.Runtime;
using Spatium.UI.Saves;
using VContainer.Unity;

namespace Spatium.UI.Entry
{
    /// <summary>The entry screen's saves and pages, as one dependency.</summary>
    public sealed class EntrySaves
    {
        public EntrySaves(ISaveCatalogue catalogue, SaveEntryWords words, MenuPages pages, ICompanySaveList company)
        {
            Company = company;
            Catalogue = catalogue;
            Words = words;
            Pages = pages;
        }

        public ISaveCatalogue Catalogue { get; }
        public SaveEntryWords Words { get; }
        public MenuPages Pages { get; }

        /// <summary>The company saves on disk (year-one UX §10: the title screen's Continue).</summary>
        public ICompanySaveList Company { get; }
    }

    /// <summary>
    /// Fills the entry screen once its document is built — the mission's label (<c>FLY TO THE MOON AND BACK - LV-9</c>), the stock
    /// vehicles from <see cref="IEntryCommands"/>, the version (<c>Early Access 0.5</c>) — and turns its buttons into <see cref="IEntryCommands"/>;
    /// CONTINUE (living-vehicle UX §11.3: <c>CONTINUE  LV-9 · orbit 108 x 112 km (Moon) · T+ 3d 01:49</c>, the newest loadable save of any
    /// flight, above the primary button when one exists), LOAD… and SETTINGS open their pages. Lists the saves on disk once the screen shows;
    /// unsubscribes and stops with the entry scope.
    /// </summary>
    public sealed class EntryScreenPresenter : ITickable, IDisposable, IEntryContinue
    {
        readonly EntryScreenView _view;
        readonly IEntryCommands _commands;
        readonly IAppVersion _version;
        readonly EntrySaves _saves;
        readonly CancellationTokenSource _life = new CancellationTokenSource();
        bool _bound;
        int _listed = -1;
        string _continueSlot;

        public EntryScreenPresenter(EntryScreenView view, IEntryCommands commands, IAppVersion version, EntrySaves saves)
        {
            _view = view;
            _commands = commands;
            _version = version;
            _saves = saves;
        }

        /// <summary>The save CONTINUE resumes; null when there is none.</summary>
        public string ContinueSlot => _continueSlot;

        public void Tick()
        {
            if (!_bound)
            {
                Bind();
                return;
            }

            if (_saves.Catalogue.Revision != _listed)
            {
                _listed = _saves.Catalogue.Revision;
                SaveEntry newest = Newest();
                _continueSlot = newest?.SlotId;
                _view.SetContinue(newest != null ? _saves.Words.Continue(newest) : null);
            }
        }

        void Bind()
        {
            if (!_view.TryBind())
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
            _view.SetContinue(null);
            _view.SetCompanyContinue(Spatium.UI.Company.BoardText.TitleContinue, false);
            _view.NewCompanyClicked += OnNewCompany;
            _view.CompanyContinueClicked += OnCompanyContinue;
            ListCompanySave().Forget();
            _view.MissionClicked += OnMission;
            _view.AssembleClicked += OnAssemble;
            _view.FlyClicked += OnFly;
            _view.QuitClicked += OnQuit;
            _view.ContinueClicked += OnContinue;
            _view.LoadClicked += OnLoad;
            _view.SettingsClicked += OnSettings;
            _saves.Catalogue.RefreshAsync(_life.Token).Forget();
        }

        /// <summary>The primary action's words; the vehicle's name follows.</summary>
        const string MissionLabel = "FLY TO THE MOON AND BACK";

        /// <summary>The build's release stage (UX gate N4): <c>Early Access 0.5</c>.</summary>
        const string VersionPrefix = "Early Access ";

        public void Dispose()
        {
            _life.Cancel();
            _life.Dispose();
            _view.NewCompanyClicked -= OnNewCompany;
            _view.CompanyContinueClicked -= OnCompanyContinue;
            _view.MissionClicked -= OnMission;
            _view.AssembleClicked -= OnAssemble;
            _view.FlyClicked -= OnFly;
            _view.QuitClicked -= OnQuit;
            _view.ContinueClicked -= OnContinue;
            _view.LoadClicked -= OnLoad;
            _view.SettingsClicked -= OnSettings;
        }

        /// <summary>The newest save a session can start from (any flight, any kind; the list is newest first).</summary>
        SaveEntry Newest()
        {
            foreach (SaveEntry entry in _saves.Catalogue.Entries)
            {
                if (entry.Loadable)
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>The company save Continue takes up; null while the folder is read or when there is none.</summary>
        public string CompanyContinueSlot { get; private set; }

        async UniTaskVoid ListCompanySave()
        {
            try
            {
                CompanySaveEntry newest = await _saves.Company.NewestAsync(_life.Token);
                if (newest.Exists)
                {
                    CompanyContinueSlot = newest.SlotId;
                    _view.SetCompanyContinue(Spatium.UI.Company.BoardText.TitleContinueOf(newest.Name), true);
                }
            }
            catch (OperationCanceledException)
            {
                // The screen was left while the folder was read.
            }
        }

        void OnNewCompany()
        {
            if (!PageOpen) _commands.NewCompany();
        }

        void OnCompanyContinue()
        {
            if (!PageOpen && CompanyContinueSlot != null) _commands.ContinueCompany(CompanyContinueSlot);
        }

        bool PageOpen => _saves.Pages.IsOpen;

        void OnMission()
        {
            if (!PageOpen) _commands.FlyMission();
        }

        void OnAssemble()
        {
            if (!PageOpen) _commands.Assemble();
        }

        void OnFly(int index)
        {
            if (!PageOpen) _commands.FlyStock(_commands.StockVehicles[index].Id);
        }

        void OnQuit()
        {
            if (!PageOpen) _commands.Quit();
        }

        void OnContinue()
        {
            if (!PageOpen && _continueSlot != null) _commands.ResumeAsync(_continueSlot).Forget();
        }

        void OnLoad() => _saves.Pages.Saves.Open(SaveScreenMode.Load);

        void OnSettings() => _saves.Pages.Settings.Open();
    }
}

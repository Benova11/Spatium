using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Gameplay.Session;
using Spatium.Meta.Crafts;
using Spatium.UI.Formatting;

namespace Spatium.UI.Assembly
{
    /// <summary>
    /// Drives the craft browser (vehicle-assembly UX §11): the list from the craft library — stock first, read-only, opening as
    /// copies — with each craft's card figures and edit time, Open and Delete, and in save mode a name field with Save as.
    /// Re-reads the list when it opens and after a file operation; opening, saving and deleting go through
    /// <see cref="IAssemblyFlows"/> (with their confirms).
    /// </summary>
    public sealed class CraftBrowserPresenter : IFramePresenter, IDisposable
    {
        readonly AssemblyScreenView _view;
        readonly ICraftFileSession _file;
        readonly IAssemblyFlows _flows;
        readonly AssemblyPanelContext _context;
        readonly FormattedValue _a = new FormattedValue();
        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        CraftBrowserView _browser;
        IReadOnlyList<CraftEntry> _entries = Array.Empty<CraftEntry>();
        int _uiRevision = -1, _fileRevision = -1, _listing;
        bool _open;

        public CraftBrowserPresenter(AssemblyScreenView view, ICraftFileSession file, IAssemblyFlows flows, AssemblyPanelContext context)
        {
            _view = view;
            _file = file;
            _flows = flows;
            _context = context;
        }

        public void Present(float frameSeconds)
        {
            if (_browser == null)
            {
                if (!_view.TryBind())
                {
                    return;
                }

                _browser = _view.Browser;
                _browser.OpenClicked += OnOpen;
                _browser.DeleteClicked += OnDelete;
                _browser.SaveAsClicked += _flows.SaveAs;
                _browser.CloseClicked += _context.UiCommands.CloseBrowser;
                _browser.SetVisible(false);
            }

            IAssemblyUiState ui = _context.Ui;
            if (ui.Revision != _uiRevision)
            {
                _uiRevision = ui.Revision;
                if (ui.BrowserOpen != _open || ui.BrowserOpen)
                {
                    _open = ui.BrowserOpen;
                    _browser.SetVisible(_open);
                    if (_open)
                    {
                        _browser.SetMode(ui.BrowserSaving ? "SAVE AS" : "OPEN A VEHICLE", ui.BrowserSaving, _file.Name);
                        _browser.SetMessage(string.Empty, false);
                        Relist();
                    }
                }
            }

            if (_file.Revision != _fileRevision)
            {
                _fileRevision = _file.Revision;
                if (_open && !_file.IsBusy)
                {
                    Relist();
                    _browser.SetMessage(AssemblyText.CraftError(_file.LastError), _file.LastError != CraftLoadError.None);
                }
            }
        }

        public void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
            if (_browser == null)
            {
                return;
            }

            _browser.OpenClicked -= OnOpen;
            _browser.DeleteClicked -= OnDelete;
            _browser.SaveAsClicked -= _flows.SaveAs;
            _browser.CloseClicked -= _context.UiCommands.CloseBrowser;
        }

        /// <summary>Reads the list off the main thread; only the latest request fills the rows.</summary>
        void Relist() => RelistAsync(++_listing).Forget();

        async UniTaskVoid RelistAsync(int request)
        {
            IReadOnlyList<CraftEntry> entries = await _file.ListAsync(_lifetime.Token);
            if (request != _listing || !_open)
            {
                return;
            }

            _entries = entries;
            _browser.SetRowCount(_entries.Count);
            for (int i = 0; i < _entries.Count; i++)
            {
                CraftEntry entry = _entries[i];
                if (!entry.IsReadable)
                {
                    // A file that cannot be read is listed so it can be deleted, never opened (UX §13).
                    _browser.SetRow(i, entry.CraftId, "UNREADABLE", AssemblyText.CraftError(entry.Error), string.Empty, true, string.Empty);
                    continue;
                }

                _browser.SetRow(i, entry.Name, entry.IsStock ? "STOCK" : string.Empty, Figures(entry.Summary),
                    entry.IsStock ? "read-only - opens as a copy" : "edited " + entry.EditedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC",
                    !entry.IsStock, entry.IsStock ? "OPEN COPY" : "OPEN");
            }
        }

        string Figures(CraftSummary summary)
        {
            IUnitFormatter f = _context.Format;
            string text = summary.PartCount + (summary.PartCount == 1 ? " part" : " parts");
            f.Length(summary.Height, _a);
            text += " · " + _a.Text + " " + _a.Unit;
            f.Mass(summary.MassWet, _a);
            text += " · " + _a.Text + " " + _a.Unit;
            f.DeltaV(summary.DeltaVVacuum, _a);
            return text + " · Δv " + _a.Text + " m/s vac";
        }

        void OnOpen(int index)
        {
            if (index < _entries.Count && _entries[index].IsReadable)
            {
                _flows.Open(_entries[index].CraftId);
            }
        }

        void OnDelete(int index)
        {
            if (index < _entries.Count && !_entries[index].IsStock)
            {
                _flows.Delete(_entries[index].CraftId, _entries[index].IsReadable ? _entries[index].Name : _entries[index].CraftId);
            }
        }
    }
}

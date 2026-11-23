using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Spatium.Core.Assembly;
using Spatium.Gameplay.Assembly;
using Spatium.Gameplay.Session;
using Spatium.Meta.Crafts;

namespace Spatium.UI.Assembly
{
    /// <inheritdoc cref="ICraftFileSession"/>
    /// <remarks>
    /// The dirty flag compares the design with the one last opened or saved (structural equality), checked when the design's
    /// revision changes; a design with no file is dirty once it has parts. A save captures the design it writes, so an edit made
    /// while the write runs leaves the design dirty. Saves write the card figures from the screen's analysis and the selected
    /// target's id; ids are new GUIDs and timestamps the wall clock's (file metadata only). The library's async forms do the
    /// I/O on the thread pool and answer on the main thread, where the design is loaded. The craft listing names are checked
    /// against is read once on the first frame and again by every listing, save and delete.
    /// </remarks>
    public sealed class CraftFileSession : ICraftFileSession, IFramePresenter, IDisposable
    {
        readonly ICraftLibrary _library;
        readonly IAssemblyModel _model;
        readonly IAssemblyScreenModel _screen;
        readonly IAssemblyScreenCommands _screenCommands;
        readonly IAssemblyCommands _hall;
        readonly CraftFileContext _context;
        readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        VehicleDesign _baseline;
        DateTime _createdUtc;
        string _description = string.Empty;
        int _designRevision = int.MinValue;
        bool _listingRequested;
        IReadOnlyList<CraftEntry> _listing = Array.Empty<CraftEntry>();

        public CraftFileSession(ICraftLibrary library, IAssemblyModel model, IAssemblyScreenModel screen, IAssemblyScreenCommands screenCommands,
            IAssemblyCommands hall, CraftFileContext context)
        {
            _library = library;
            _model = model;
            _screen = screen;
            _screenCommands = screenCommands;
            _hall = hall;
            _context = context;
        }

        public int Revision { get; private set; }

        public bool IsBusy { get; private set; }

        public string CraftId { get; private set; } = string.Empty;

        public string Name => _model.Editor.Design.Name;

        public bool IsDirty { get; private set; }

        public CraftLoadError LastError { get; private set; }

        public CraftFileOperation LastOperation { get; private set; }

        public int ResultRevision { get; private set; }

        public IReadOnlyList<MissingPartRecord> LastMissingParts { get; private set; } = Array.Empty<MissingPartRecord>();

        public IReadOnlyList<TweakableRepair> LastRepairs { get; private set; } = Array.Empty<TweakableRepair>();

        public void Present(float frameSeconds)
        {
            if (!_listingRequested)
            {
                _listingRequested = true;
                WarmListing().Forget();
            }

            if (_model.Editor.Revision != _designRevision)
            {
                CompareWithFile();
            }
        }

        public void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        public async UniTask<IReadOnlyList<CraftEntry>> ListAsync(CancellationToken cancellation)
        {
            IReadOnlyList<CraftEntry> entries = await _library.ListAsync(cancellation);
            _listing = entries;
            return entries;
        }

        public CraftLoadError New()
        {
            if (IsBusy)
            {
                return CraftLoadError.Busy;
            }

            Load(VehicleDesign.Empty(UntitledName()), string.Empty, null);
            // A new design starts on the game's mission (UX gate, the first 30 seconds).
            _screenCommands.SelectTargetById(_screen.DefaultTarget.Id);
            return Done(CraftFileOperation.New, CraftLoadError.None);
        }

        public async UniTask<CraftLoadError> OpenAsync(string craftId, CancellationToken cancellation)
        {
            if (!Begin())
            {
                return CraftLoadError.Busy;
            }

            try
            {
                CraftLoadResult result = await _library.OpenAsync(craftId, cancellation);
                if (!result.Succeeded)
                {
                    return Done(CraftFileOperation.Open, result.Error);
                }

                CraftDocument document = result.Document;
                // A stock craft opens as an unsaved copy: no file, so it is dirty until saved.
                Load(document.Design, document.CraftId, string.IsNullOrEmpty(document.CraftId) ? null : document.Design);
                _createdUtc = document.CreatedUtc;
                _description = document.Description;
                // A saved design reopens on the target it was saved with, None included; a stock copy (no file) opens on the mission.
                _screenCommands.SelectTargetById(string.IsNullOrEmpty(document.CraftId) ? _screen.DefaultTarget.Id : document.TargetId);
                LastMissingParts = result.MissingParts;
                LastRepairs = result.Repairs;
                return Done(CraftFileOperation.Open, CraftLoadError.None);
            }
            finally
            {
                End();
            }
        }

        public UniTask<CraftLoadError> SaveAsync(CancellationToken cancellation) =>
            string.IsNullOrEmpty(CraftId) ? SaveAsAsync(Name, cancellation) : SaveOverAsync(CraftId, Name, cancellation);

        public async UniTask<CraftLoadError> SaveAsAsync(string name, CancellationToken cancellation)
        {
            if (!Begin())
            {
                return CraftLoadError.Busy;
            }

            try
            {
                await ListAsync(cancellation);
                CraftLoadError refused = Validate(name, null);
                if (refused != CraftLoadError.None)
                {
                    return Done(CraftFileOperation.Save, refused);
                }

                RenameDesign(DesignNames.Normalise(name));
                return await Write(Guid.NewGuid().ToString("N"), _context.Clock.UtcNow, cancellation);
            }
            finally
            {
                End();
            }
        }

        public async UniTask<CraftLoadError> SaveOverAsync(string craftId, string name, CancellationToken cancellation)
        {
            if (!Begin())
            {
                return CraftLoadError.Busy;
            }

            try
            {
                RenameDesign(DesignNames.Normalise(name));
                return await Write(craftId, craftId == CraftId ? _createdUtc : _context.Clock.UtcNow, cancellation);
            }
            finally
            {
                End();
            }
        }

        public async UniTask<CraftLoadError> DeleteAsync(string craftId, CancellationToken cancellation)
        {
            if (!Begin())
            {
                return CraftLoadError.Busy;
            }

            try
            {
                CraftLoadError error = await _library.DeleteAsync(craftId, cancellation);
                if (error == CraftLoadError.None)
                {
                    if (craftId == CraftId)
                    {
                        // The open design loses its file: it is unsaved from now on.
                        CraftId = string.Empty;
                        _baseline = null;
                        CompareWithFile();
                    }

                    await ListAsync(cancellation);
                }

                return Done(CraftFileOperation.Delete, error);
            }
            finally
            {
                End();
            }
        }

        public string FindByName(IReadOnlyList<CraftEntry> entries, string name)
        {
            string trimmed = DesignNames.Normalise(name);
            for (int i = 0; i < entries.Count; i++)
            {
                if (!entries[i].IsStock && entries[i].IsReadable && entries[i].CraftId != CraftId
                    && string.Equals(entries[i].Name, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return entries[i].CraftId;
                }
            }

            return string.Empty;
        }

        public CraftLoadError Rename(string name)
        {
            if (IsBusy)
            {
                return CraftLoadError.Busy;
            }

            CraftLoadError refused = Validate(name, CraftId);
            if (refused == CraftLoadError.None)
            {
                RenameDesign(DesignNames.Normalise(name));
            }

            return Done(CraftFileOperation.Rename, refused);
        }

        /// <summary>The dirty flag against the file's design, now (after an edit, an open or a save).</summary>
        void CompareWithFile()
        {
            _designRevision = _model.Editor.Revision;
            VehicleDesign design = _model.Editor.Design;
            IsDirty = _baseline == null ? design.Parts.Count > 0 : !design.Equals(_baseline);
            Revision++;
        }

        /// <summary>A name's validity, and whether a saved craft other than <paramref name="exceptCraftId"/> has it by the last listing.</summary>
        CraftLoadError Validate(string name, string exceptCraftId)
        {
            if (!DesignNames.IsValid(name))
            {
                return CraftLoadError.InvalidName;
            }

            return IsNameListed(DesignNames.Normalise(name), exceptCraftId) ? CraftLoadError.NameInUse : CraftLoadError.None;
        }

        bool IsNameListed(string name, string exceptCraftId)
        {
            for (int i = 0; i < _listing.Count; i++)
            {
                CraftEntry entry = _listing[i];
                if (!entry.IsStock && entry.IsReadable && (string.IsNullOrEmpty(exceptCraftId) || entry.CraftId != exceptCraftId)
                    && string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        void RenameDesign(string name)
        {
            if (!string.Equals(_model.Editor.Design.Name, name, StringComparison.Ordinal))
            {
                _model.Editor.Rename(name);
            }
        }

        /// <summary>Writes the design as it is now; on success that design is the file's (an edit made meanwhile stays dirty).</summary>
        async UniTask<CraftLoadError> Write(string craftId, DateTime createdUtc, CancellationToken cancellation)
        {
            VehicleDesign design = _model.Editor.Design;
            DesignReadout readout = _screen.Readout;
            CraftSummary summary = readout != null
                ? new CraftSummary(readout.PartCount, readout.Geometry != null ? readout.Geometry.Height : 0, readout.Performance.MassWet,
                    readout.Performance.DeltaVVacuum)
                : default;
            DateTime now = _context.Clock.UtcNow;
            var document = new CraftDocument(craftId, _description, createdUtc == default ? now : createdUtc, now, _context.Version.Version, _screen.Target.Id,
                summary, design);
            CraftSaveResult result = await _library.SaveAsync(document, cancellation);
            if (result.Succeeded)
            {
                CraftId = craftId;
                _createdUtc = document.CreatedUtc;
                _baseline = design;
                CompareWithFile();
                await ListAsync(cancellation);
            }

            return Done(CraftFileOperation.Save, result.Error);
        }

        void Load(VehicleDesign design, string craftId, VehicleDesign baseline)
        {
            _hall.CancelHeld();
            _hall.Select(-1);
            _model.Editor.Load(design);
            CraftId = craftId ?? string.Empty;
            _baseline = baseline;
            _createdUtc = default;
            _description = string.Empty;
            LastMissingParts = Array.Empty<MissingPartRecord>();
            LastRepairs = Array.Empty<TweakableRepair>();
            CompareWithFile();
        }

        /// <summary>The new-design name (Core's <see cref="DesignNames.Untitled"/>), numbered until no listed craft has it (UX §11).</summary>
        string UntitledName()
        {
            for (int n = 1; ; n++)
            {
                string candidate = n == 1 ? DesignNames.Untitled : DesignNames.Untitled + " " + n;
                if (!IsNameListed(candidate, null))
                {
                    return candidate;
                }
            }
        }

        async UniTaskVoid WarmListing()
        {
            try
            {
                await ListAsync(_lifetime.Token);
            }
            catch (OperationCanceledException)
            {
                // The hall closed first.
            }
        }

        bool Begin()
        {
            if (IsBusy)
            {
                return false;
            }

            IsBusy = true;
            Revision++;
            return true;
        }

        void End()
        {
            IsBusy = false;
            Revision++;
        }

        CraftLoadError Done(CraftFileOperation operation, CraftLoadError error)
        {
            LastOperation = operation;
            LastError = error;
            ResultRevision++;
            Revision++;
            return error;
        }
    }
}

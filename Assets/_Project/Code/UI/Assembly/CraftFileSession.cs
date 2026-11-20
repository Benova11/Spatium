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
    /// revision changes; a design with no file is dirty once it has parts. Saves write the card figures from the screen's
    /// analysis and the selected target's id; ids are new GUIDs and timestamps the wall clock's (file metadata only). The
    /// library's async forms do the I/O on the thread pool and answer on the main thread, where the design is loaded.
    /// </remarks>
    public sealed class CraftFileSession : ICraftFileSession, IFramePresenter
    {
        readonly ICraftLibrary _library;
        readonly IAssemblyModel _model;
        readonly IAssemblyScreenModel _screen;
        readonly IAssemblyScreenCommands _screenCommands;
        readonly IAssemblyCommands _hall;
        readonly CraftFileContext _context;

        VehicleDesign _baseline;
        DateTime _createdUtc;
        string _description = string.Empty;
        int _designRevision = int.MinValue;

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

        public IReadOnlyList<MissingPartRecord> LastMissingParts { get; private set; } = Array.Empty<MissingPartRecord>();

        public IReadOnlyList<TweakableRepair> LastRepairs { get; private set; } = Array.Empty<TweakableRepair>();

        public void Present(float frameSeconds)
        {
            if (_model.Editor.Revision != _designRevision)
            {
                CompareWithFile();
            }
        }

        public UniTask<IReadOnlyList<CraftEntry>> ListAsync(CancellationToken cancellation) => _library.ListAsync(cancellation);

        public async UniTask NewAsync(CancellationToken cancellation)
        {
            string name = await UntitledNameAsync(cancellation);
            Load(VehicleDesign.Empty(name), string.Empty, null);
            _screenCommands.SelectTarget(0);
            Done(CraftLoadError.None);
        }

        public async UniTask<CraftLoadError> OpenAsync(string craftId, CancellationToken cancellation)
        {
            if (!Begin())
            {
                return CraftLoadError.None;
            }

            try
            {
                CraftLoadResult result = await _library.OpenAsync(craftId, cancellation);
                if (!result.Succeeded)
                {
                    return Done(result.Error);
                }

                CraftDocument document = result.Document;
                // A stock craft opens as an unsaved copy: no file, so it is dirty until saved.
                Load(document.Design, document.CraftId, string.IsNullOrEmpty(document.CraftId) ? null : document.Design);
                _createdUtc = document.CreatedUtc;
                _description = document.Description;
                _screenCommands.SelectTargetById(document.TargetId);
                LastMissingParts = result.MissingParts;
                LastRepairs = result.Repairs;
                return Done(CraftLoadError.None);
            }
            finally
            {
                End();
            }
        }

        public UniTask<CraftLoadError> SaveAsync(CancellationToken cancellation) =>
            string.IsNullOrEmpty(CraftId) ? SaveAsAsync(Name, cancellation) : Guarded(CraftId, _createdUtc, cancellation);

        public async UniTask<CraftLoadError> SaveAsAsync(string name, CancellationToken cancellation)
        {
            CraftLoadError refused = await ValidateAsync(name, null, cancellation);
            if (refused != CraftLoadError.None)
            {
                return Done(refused);
            }

            RenameDesign(DesignNames.Normalise(name));
            return await Guarded(Guid.NewGuid().ToString("N"), _context.Clock.UtcNow, cancellation);
        }

        public UniTask<CraftLoadError> SaveOverAsync(string craftId, string name, CancellationToken cancellation)
        {
            RenameDesign(DesignNames.Normalise(name));
            return Guarded(craftId, _context.Clock.UtcNow, cancellation);
        }

        public CraftLoadError Delete(string craftId)
        {
            CraftLoadError error = _library.Delete(craftId);
            if (error == CraftLoadError.None && craftId == CraftId)
            {
                // The open design loses its file: it is unsaved from now on.
                CraftId = string.Empty;
                _baseline = null;
                CompareWithFile();
            }

            return Done(error);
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

        public async UniTask<CraftLoadError> RenameAsync(string name, CancellationToken cancellation)
        {
            VehicleDesign asked = _model.Editor.Design;
            string craftId = CraftId;
            CraftLoadError refused = await ValidateAsync(name, craftId, cancellation);
            if (!ReferenceEquals(asked, _model.Editor.Design) || craftId != CraftId)
            {
                // Another design or file arrived while the names were read: the rename was for the one that left.
                return Done(CraftLoadError.None);
            }

            if (refused != CraftLoadError.None)
            {
                return Done(refused);
            }

            RenameDesign(DesignNames.Normalise(name));
            return Done(CraftLoadError.None);
        }

        /// <summary>The dirty flag against the file's design, now (after an edit, an open or a save).</summary>
        void CompareWithFile()
        {
            _designRevision = _model.Editor.Revision;
            VehicleDesign design = _model.Editor.Design;
            IsDirty = _baseline == null ? design.Parts.Count > 0 : !design.Equals(_baseline);
            Revision++;
        }

        async UniTask<CraftLoadError> ValidateAsync(string name, string exceptCraftId, CancellationToken cancellation)
        {
            if (!DesignNames.IsValid(name))
            {
                return CraftLoadError.InvalidName;
            }

            return await _library.IsNameInUseAsync(DesignNames.Normalise(name), string.IsNullOrEmpty(exceptCraftId) ? null : exceptCraftId, cancellation)
                ? CraftLoadError.NameInUse
                : CraftLoadError.None;
        }

        void RenameDesign(string name)
        {
            if (!string.Equals(_model.Editor.Design.Name, name, StringComparison.Ordinal))
            {
                _model.Editor.Rename(name);
            }
        }

        async UniTask<CraftLoadError> Guarded(string craftId, DateTime createdUtc, CancellationToken cancellation)
        {
            if (!Begin())
            {
                return CraftLoadError.None;
            }

            try
            {
                return await Write(craftId, createdUtc, cancellation);
            }
            finally
            {
                End();
            }
        }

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
            }

            return Done(result.Error);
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

        /// <summary>The new-design name (Core's <see cref="DesignNames.Untitled"/>), numbered until no saved craft has it (UX §11).</summary>
        async UniTask<string> UntitledNameAsync(CancellationToken cancellation)
        {
            IReadOnlyList<CraftEntry> entries = await _library.ListAsync(cancellation);
            for (int n = 1; ; n++)
            {
                string candidate = n == 1 ? DesignNames.Untitled : DesignNames.Untitled + " " + n;
                if (!Named(entries, candidate))
                {
                    return candidate;
                }
            }
        }

        /// <summary>Is a readable saved craft in <paramref name="entries"/> called <paramref name="name"/> (case-insensitive)?</summary>
        static bool Named(IReadOnlyList<CraftEntry> entries, string name)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (!entries[i].IsStock && entries[i].IsReadable && string.Equals(entries[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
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

        CraftLoadError Done(CraftLoadError error)
        {
            LastError = error;
            Revision++;
            return error;
        }
    }
}

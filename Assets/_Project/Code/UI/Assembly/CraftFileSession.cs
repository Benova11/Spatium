using System;
using System.Collections.Generic;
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
    /// analysis and the selected target's id; ids are new GUIDs and timestamps the wall clock's (file metadata only).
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

        public string CraftId { get; private set; } = string.Empty;

        public string Name => _model.Editor.Design.Name;

        public bool IsDirty { get; private set; }

        public CraftLoadError LastError { get; private set; }

        public IReadOnlyList<MissingPartRecord> LastMissingParts { get; private set; } = Array.Empty<MissingPartRecord>();

        public void Present(float frameSeconds)
        {
            if (_model.Editor.Revision != _designRevision)
            {
                CompareWithFile();
            }
        }

        /// <summary>The dirty flag against the file's design, now (after an edit, an open or a save).</summary>
        void CompareWithFile()
        {
            _designRevision = _model.Editor.Revision;
            VehicleDesign design = _model.Editor.Design;
            IsDirty = _baseline == null ? design.Parts.Count > 0 : !design.Equals(_baseline);
            Revision++;
        }

        public IReadOnlyList<CraftEntry> List() => _library.List();

        public void New()
        {
            Load(VehicleDesign.Empty(UntitledName()), string.Empty, null);
            _screenCommands.SelectTarget(0);
            Done(CraftLoadError.None);
        }

        public CraftLoadError Open(string craftId)
        {
            CraftLoadResult result = _library.Open(craftId);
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
            return Done(CraftLoadError.None);
        }

        public CraftLoadError Save() => string.IsNullOrEmpty(CraftId) ? SaveAs(Name) : Write(CraftId, _createdUtc);

        public CraftLoadError SaveAs(string name)
        {
            CraftLoadError refused = Validate(name, null);
            if (refused != CraftLoadError.None)
            {
                return Done(refused);
            }

            RenameDesign(name.Trim());
            return Write(Guid.NewGuid().ToString("N"), _context.Clock.UtcNow);
        }

        public CraftLoadError SaveOver(string craftId)
        {
            IReadOnlyList<CraftEntry> entries = _library.List();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].CraftId == craftId && !entries[i].IsStock)
                {
                    RenameDesign(entries[i].Name);
                    return Write(craftId, _context.Clock.UtcNow);
                }
            }

            return Done(CraftLoadError.UnknownCraft);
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

        public string FindByName(string name)
        {
            string trimmed = name?.Trim() ?? string.Empty;
            IReadOnlyList<CraftEntry> entries = _library.List();
            for (int i = 0; i < entries.Count; i++)
            {
                if (!entries[i].IsStock && entries[i].CraftId != CraftId && string.Equals(entries[i].Name, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return entries[i].CraftId;
                }
            }

            return string.Empty;
        }

        public CraftLoadError Rename(string name)
        {
            CraftLoadError refused = Validate(name, CraftId);
            if (refused != CraftLoadError.None)
            {
                return Done(refused);
            }

            RenameDesign(name.Trim());
            return Done(CraftLoadError.None);
        }

        CraftLoadError Validate(string name, string exceptCraftId)
        {
            string trimmed = name?.Trim() ?? string.Empty;
            if (trimmed.Length < 1 || trimmed.Length > CraftLibrary.MaxNameLength)
            {
                return CraftLoadError.InvalidName;
            }

            return _library.IsNameInUse(trimmed, string.IsNullOrEmpty(exceptCraftId) ? null : exceptCraftId) ? CraftLoadError.NameInUse : CraftLoadError.None;
        }

        void RenameDesign(string name)
        {
            if (!string.Equals(_model.Editor.Design.Name, name, StringComparison.Ordinal))
            {
                _model.Editor.Rename(name);
            }
        }

        CraftLoadError Write(string craftId, DateTime createdUtc)
        {
            VehicleDesign design = _model.Editor.Design;
            DesignReadout readout = _screen.Readout;
            CraftSummary summary = readout != null
                ? new CraftSummary(readout.PartCount, readout.Geometry != null ? readout.Geometry.Height : 0, readout.Performance.MassWet,
                    readout.Performance.DeltaVVacuum)
                : default;
            DateTime now = _context.Clock.UtcNow;
            var document = new CraftDocument(craftId, _description, createdUtc == default ? now : createdUtc, now, _context.Version.Version, _screen.Target.Id, summary,
                design);
            CraftSaveResult result = _library.Save(document);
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
            CompareWithFile();
        }

        /// <summary>The new-design name, numbered until no saved craft has it (UX §11 default <c>Untitled vehicle n</c>).</summary>
        string UntitledName()
        {
            string baseName = _context.Flow.NewDesignName;
            for (int n = 1; ; n++)
            {
                string candidate = n == 1 ? baseName : baseName + " " + n;
                if (!_library.IsNameInUse(candidate, null))
                {
                    return candidate;
                }
            }
        }

        CraftLoadError Done(CraftLoadError error)
        {
            LastError = error;
            Revision++;
            return error;
        }
    }
}

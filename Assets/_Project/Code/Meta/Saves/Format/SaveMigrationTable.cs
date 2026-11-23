using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Spatium.Meta.Saves
{
    /// <summary>One step of the save format's migrations: rewrites a file of <see cref="FromVersion"/> (as a JSON tree) into the next version.</summary>
    public interface ISaveMigration
    {
        /// <summary>The format version this step reads (it writes <c>FromVersion + 1</c>).</summary>
        int FromVersion { get; }

        /// <summary>Rewrites <paramref name="file"/> in place (renamed fields, renamed enum names, moved sections) and sets its <c>format_version</c>.</summary>
        void Migrate(JObject file);
    }

    /// <summary>
    /// The save format's one migration table (S6 T5; the craft file's pattern): a step per older version, applied in order until the file
    /// reaches <see cref="SaveFormat.Version"/>. Version 1 is the first format, so the default table is empty; a new format version adds
    /// one step here. An older file with no path to the current version is refused as <see cref="LoadFailure.OlderFormat"/>.
    /// </summary>
    public sealed class SaveMigrationTable
    {
        readonly ISaveMigration[] _steps;

        public SaveMigrationTable(IReadOnlyList<ISaveMigration> steps)
        {
            _steps = new ISaveMigration[steps.Count];
            for (int i = 0; i < steps.Count; i++)
            {
                _steps[i] = steps[i];
            }
        }

        /// <summary>Format 1 is the first: nothing to migrate yet.</summary>
        public static SaveMigrationTable Default => new SaveMigrationTable(new ISaveMigration[0]);

        /// <summary>The step reading <paramref name="version"/>, if there is one.</summary>
        public bool TryGet(int version, out ISaveMigration step)
        {
            for (int i = 0; i < _steps.Length; i++)
            {
                if (_steps[i].FromVersion == version)
                {
                    step = _steps[i];
                    return true;
                }
            }

            step = null;
            return false;
        }
    }
}

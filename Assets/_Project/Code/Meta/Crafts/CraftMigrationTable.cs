using System.Collections.Generic;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The one explicit migration table of the craft format: a step per older version, applied in order until the record
    /// reaches <see cref="CraftFileSerializer.FormatVersion"/>. A new format version adds one step here.
    /// </summary>
    public sealed class CraftMigrationTable
    {
        readonly ICraftMigration[] _steps;

        public CraftMigrationTable(IReadOnlyList<ICraftMigration> steps)
        {
            _steps = new ICraftMigration[steps.Count];
            for (int i = 0; i < steps.Count; i++)
            {
                _steps[i] = steps[i];
            }
        }

        /// <summary>Version 0 (the pre-release sketch format) → 1 → 2 (the payload marker).</summary>
        public static readonly CraftMigrationTable Default = new CraftMigrationTable(new ICraftMigration[] { new CraftMigrationV0ToV1(), new CraftMigrationV1ToV2() });

        /// <summary>The step reading <paramref name="version"/>, if there is one.</summary>
        public bool TryGet(int version, out ICraftMigration step)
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

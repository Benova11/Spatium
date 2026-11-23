using System.Collections.Generic;
using System.Globalization;
using Spatium.Core.Simulation;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// The autosave moments' one table (S6 T5/T6b): checkpoint kind ↔ autosave moment, and an autosave's stored name — the moment, with the
    /// node id for the burn moments (<c>BeforeBurn 3</c>), so the list and the revert advisory can say "10 min before burn 3" after a reload.
    /// </summary>
    public static class AutosaveMoments
    {
        static readonly KeyValuePair<CheckpointKind, AutosaveMoment>[] Table =
        {
            new KeyValuePair<CheckpointKind, AutosaveMoment>(CheckpointKind.Launch, AutosaveMoment.Launch),
            new KeyValuePair<CheckpointKind, AutosaveMoment>(CheckpointKind.BeforeBurn, AutosaveMoment.BeforeBurn),
            new KeyValuePair<CheckpointKind, AutosaveMoment>(CheckpointKind.Touchdown, AutosaveMoment.Touchdown),
            new KeyValuePair<CheckpointKind, AutosaveMoment>(CheckpointKind.OrbitAfterAscent, AutosaveMoment.OrbitAfterAscent),
            new KeyValuePair<CheckpointKind, AutosaveMoment>(CheckpointKind.EntryPrep, AutosaveMoment.EntryPrep),
            new KeyValuePair<CheckpointKind, AutosaveMoment>(CheckpointKind.OrbitReached, AutosaveMoment.OrbitReached),
            new KeyValuePair<CheckpointKind, AutosaveMoment>(CheckpointKind.BurnDone, AutosaveMoment.BurnDone),
        };

        /// <summary>The autosave moment a checkpoint is saved as; <see cref="AutosaveMoment.None"/> for none.</summary>
        public static AutosaveMoment MomentOf(CheckpointKind kind)
        {
            foreach (KeyValuePair<CheckpointKind, AutosaveMoment> pair in Table)
            {
                if (pair.Key == kind)
                {
                    return pair.Value;
                }
            }

            return AutosaveMoment.None;
        }

        /// <summary>The checkpoint an autosave moment stands for; false for the engine side's (periodic, leaving the flight).</summary>
        public static bool TryKindOf(AutosaveMoment moment, out CheckpointKind kind)
        {
            foreach (KeyValuePair<CheckpointKind, AutosaveMoment> pair in Table)
            {
                if (pair.Value == moment)
                {
                    kind = pair.Key;
                    return true;
                }
            }

            kind = default;
            return false;
        }

        /// <summary>An autosave's stored name: the moment, then the node id when there is one (<c>BurnDone 3</c>).</summary>
        public static string Name(AutosaveMoment moment, int index) =>
            index > 0 ? moment + " " + index.ToString(CultureInfo.InvariantCulture) : moment.ToString();

        /// <summary>The node id an autosave's name carries; −1 when none.</summary>
        public static int IndexOf(string name)
        {
            int space = name?.LastIndexOf(' ') ?? -1;
            return space > 0 && int.TryParse(name.Substring(space + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) ? index : -1;
        }
    }
}

using System.Collections.Generic;

namespace Spatium.Core.Assembly
{
    /// <summary>Copying a sub-assembly under new instance ids (a pure function over a part map; symmetry copies and duplicates use it).</summary>
    public static class SubAssemblyCopy
    {
        /// <summary>
        /// Copies the parts <paramref name="sub"/> (parents first, from <paramref name="parts"/>) under ids from
        /// <paramref name="next"/> on, into <paramref name="parts"/>; the copy's top gets <paramref name="topAttachment"/>, the
        /// rest keep their links re-pointed at the copies. Part k of the copy joins symmetry group
        /// <paramref name="groupBase"/> + k (none when <paramref name="groupBase"/> is 0). New ids go to
        /// <paramref name="created"/>; returns the next free id.
        /// </summary>
        public static int Copy(IDictionary<int, DesignPart> parts, IReadOnlyList<int> sub, int next, DesignAttachment topAttachment, int groupBase,
            List<int> created)
        {
            var ids = new Dictionary<int, int>(sub.Count);
            for (int i = 0; i < sub.Count; i++)
            {
                ids[sub[i]] = next++;
            }

            for (int i = 0; i < sub.Count; i++)
            {
                DesignPart original = parts[sub[i]];
                DesignAttachment attachment = i == 0 ? topAttachment : original.Attachment.WithParent(ids[original.Attachment.ParentInstanceId]);
                int id = ids[sub[i]];
                parts[id] = new DesignPart(id, original.PartId, attachment, original.Tweaks, groupBase != 0 ? groupBase + i : 0);
                created.Add(id);
            }

            return next;
        }
    }
}

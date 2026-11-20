namespace Spatium.Core.Assembly
{
    /// <summary>What two designs share, for the read-outs' caches (pure functions).</summary>
    public static class DesignComparison
    {
        /// <summary>
        /// True when the two designs place the same parts in the same places: same part ids, definitions, root and
        /// attachments (tweakables, stages, names and symmetry groups may differ).
        /// </summary>
        public static bool SameGeometry(VehicleDesign a, VehicleDesign b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            if (a == null || b == null || a.RootInstanceId != b.RootInstanceId || a.Parts.Count != b.Parts.Count)
            {
                return false;
            }

            for (int i = 0; i < a.Parts.Count; i++)
            {
                DesignPart x = a.Parts[i], y = b.Parts[i];
                if (x.InstanceId != y.InstanceId || x.PartId != y.PartId || !x.Attachment.Equals(y.Attachment))
                {
                    return false;
                }
            }

            return true;
        }
    }
}

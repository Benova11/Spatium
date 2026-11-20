namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// The craft file format (pure: document ↔ string; JSON via Newtonsoft, UX §11 record with snake_case names).
    /// Attachments are stored by node ids and roll steps, never positions. Reading ignores unknown fields, migrates older
    /// format versions through one explicit migration table, and turns unknown part ids into placeholders with a report —
    /// it never throws on content.
    /// </summary>
    public interface ICraftFileSerializer
    {
        /// <summary>The format version this build writes.</summary>
        int CurrentFormatVersion { get; }

        /// <summary>The document as craft-file JSON.</summary>
        string Serialize(CraftDocument document);

        /// <summary>Reads craft-file JSON of any known version.</summary>
        CraftLoadResult Deserialize(string json);
    }
}

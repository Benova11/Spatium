using System.Collections.Generic;

namespace Spatium.Meta.Crafts
{
    /// <summary>
    /// Where craft files live, as text by craft id. The engine side implements it on the file system under the save root
    /// (<c>&lt;id&gt;.craft.json</c> + the thumbnail sidecar); <see cref="InMemoryCraftStorage"/> serves tests.
    /// </summary>
    public interface ICraftStorage
    {
        /// <summary>The ids of every stored craft (any order).</summary>
        IReadOnlyList<string> ListIds();

        /// <summary>The stored text of <paramref name="craftId"/>, if it exists.</summary>
        bool TryRead(string craftId, out string content);

        /// <summary>Stores <paramref name="content"/> under <paramref name="craftId"/>, replacing any; false when the write failed.</summary>
        bool Write(string craftId, string content);

        /// <summary>Removes <paramref name="craftId"/>; false if it did not exist.</summary>
        bool Delete(string craftId);
    }
}

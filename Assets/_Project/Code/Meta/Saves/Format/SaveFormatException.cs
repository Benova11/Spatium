using System;

namespace Spatium.Meta.Saves
{
    /// <summary>
    /// A save that cannot be written or read as the format says (internal to the codec: it becomes a typed result). Carries the field path
    /// where it happened, built outward as the walk unwinds (<c>state[0].Vehicles[1].Parts[12].Modules[0]</c>).
    /// </summary>
    public sealed class SaveFormatException : Exception
    {
        string _path = string.Empty;

        public SaveFormatException(string message) : base(message)
        {
        }

        /// <summary>The field path from the file's root to where it broke.</summary>
        public string Path => _path;

        /// <summary>Puts <paramref name="segment"/> in front of the path (a field name, or an index as <c>[n]</c>).</summary>
        public SaveFormatException Within(string segment)
        {
            if (segment.Length > 0 && segment[0] == '[')
            {
                _path = segment + _path;
            }
            else
            {
                _path = _path.Length == 0 || _path[0] == '[' ? segment + _path : segment + "." + _path;
            }

            return this;
        }

        public override string Message => _path.Length == 0 ? base.Message : $"{base.Message} (at {_path})";
    }
}

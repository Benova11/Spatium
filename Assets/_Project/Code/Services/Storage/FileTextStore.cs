using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Spatium.Services.Storage
{
    /// <inheritdoc cref="ITextFileStore"/>
    /// <remarks>
    /// One folder (created on first write), one extension. A write goes to <c>&lt;file&gt;.tmp</c>, is flushed to disk, then
    /// replaces the target (<see cref="File.Replace(string, string, string)"/>, or a move when there is none); on any failure the
    /// temporary file is removed and the old file is untouched. Plain .NET I/O only, so it is safe off the main thread.
    /// </remarks>
    public sealed class FileTextStore : ITextFileStore
    {
        /// <summary>Suffix of the temporary file a write goes through.</summary>
        public const string TemporarySuffix = ".tmp";

        static readonly Encoding Utf8 = new UTF8Encoding(false);

        readonly string _directory;
        readonly string _extension;

        public FileTextStore(string directory, string extension)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("A folder is required.", nameof(directory));
            if (string.IsNullOrEmpty(extension) || extension[0] != '.') throw new ArgumentException("The extension starts with a dot.", nameof(extension));
            _directory = directory;
            _extension = extension;
        }

        public IReadOnlyList<string> ListIds()
        {
            var ids = new List<string>();
            try
            {
                if (!Directory.Exists(_directory))
                {
                    return ids;
                }

                foreach (string path in Directory.GetFiles(_directory))
                {
                    string name = Path.GetFileName(path);
                    if (name.EndsWith(_extension, StringComparison.Ordinal) && name.Length > _extension.Length)
                    {
                        ids.Add(name.Substring(0, name.Length - _extension.Length));
                    }
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // The folder cannot be read (permissions, a vanished volume): list nothing rather than fail the caller.
                ids.Clear();
            }

            return ids;
        }

        public bool TryRead(string id, out string content)
        {
            content = null;
            if (!TryPath(id, out string path) || !File.Exists(path))
            {
                return false;
            }

            try
            {
                content = File.ReadAllText(path, Utf8);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        public bool Write(string id, string content)
        {
            if (content == null || !TryPath(id, out string path))
            {
                return false;
            }

            string temporary = path + TemporarySuffix;
            try
            {
                Directory.CreateDirectory(_directory);
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = Utf8.GetBytes(content);
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(temporary, path, null);
                }
                else
                {
                    File.Move(temporary, path);
                }

                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                TryDeleteFile(temporary);
                return false;
            }
        }

        public bool Delete(string id)
        {
            if (!TryPath(id, out string path) || !File.Exists(path))
            {
                return false;
            }

            try
            {
                File.Delete(path);
                // Sidecars (the craft thumbnail): <id>.<one extension>. A file with a further dot after the id ("<id>.b.craft.json")
                // belongs to another id and is left alone.
                foreach (string sidecar in Directory.GetFiles(_directory, id + ".*"))
                {
                    string rest = Path.GetFileName(sidecar).Substring(id.Length + 1);
                    if (rest.Length > 0 && rest.IndexOf('.') < 0)
                    {
                        TryDeleteFile(sidecar);
                    }
                }

                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return false;
            }
        }

        public UniTask<IReadOnlyList<string>> ListIdsAsync(CancellationToken cancellationToken) =>
            UniTask.RunOnThreadPool(() => ListIds(), cancellationToken: cancellationToken);

        public UniTask<string> ReadAsync(string id, CancellationToken cancellationToken) =>
            UniTask.RunOnThreadPool(() => TryRead(id, out string content) ? content : null, cancellationToken: cancellationToken);

        public UniTask<bool> WriteAsync(string id, string content, CancellationToken cancellationToken) =>
            UniTask.RunOnThreadPool(() => Write(id, content), cancellationToken: cancellationToken);

        public UniTask<IReadOnlyList<KeyValuePair<string, string>>> ReadAllAsync(CancellationToken cancellationToken) =>
            UniTask.RunOnThreadPool(() => ReadAll(cancellationToken), cancellationToken: cancellationToken);

        public UniTask<bool> DeleteAsync(string id, CancellationToken cancellationToken) =>
            UniTask.RunOnThreadPool(() => Delete(id), cancellationToken: cancellationToken);

        /// <summary>Every document in one pass (one thread-pool job for the whole folder), stopping early when cancelled.</summary>
        IReadOnlyList<KeyValuePair<string, string>> ReadAll(CancellationToken cancellationToken)
        {
            IReadOnlyList<string> ids = ListIds();
            var documents = new List<KeyValuePair<string, string>>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                documents.Add(new KeyValuePair<string, string>(ids[i], TryRead(ids[i], out string content) ? content : null));
            }

            return documents;
        }

        bool TryPath(string id, out string path)
        {
            path = null;
            // No dot either: an id is never another id's sidecar prefix ("a" and "a.b").
            if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.IndexOf('.') >= 0 || id.IndexOf('/') >= 0
                || id.IndexOf('\\') >= 0)
            {
                return false;
            }

            path = Path.Combine(_directory, id + _extension);
            return true;
        }

        static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // Best effort: a leftover temporary file never matches the document's extension, so it is never listed.
            }
        }
    }
}

namespace Waffle.Server.Core.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// The files of an uploaded suite or pack, with safe relative paths.
    /// </summary>
    public sealed class FileSet
    {
        /// <summary>
        /// Most files in one upload.
        /// </summary>
        public const int MaxFiles = 5000;

        private const int _MaxPath = 512;
        private readonly SortedDictionary<string, byte[]> _Files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        private readonly HashSet<string> _Names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly long _MaxBytes;

        /// <summary>
        /// Path to content, ordered by path.
        /// </summary>
        public IReadOnlyDictionary<string, byte[]> Files
        {
            get { return _Files; }
        }

        /// <summary>
        /// Total size in bytes.
        /// </summary>
        public long SizeBytes { get; private set; } = 0;

        /// <summary>
        /// SHA-256 over every path and content. The same files always give the same hash.
        /// </summary>
        public string Hash
        {
            get
            {
                return HashOf(_Files.Select(f => new KeyValuePair<string, string>(f.Key, HashOf(f.Value))));
            }
        }

        private FileSet(long maxBytes)
        {
            _MaxBytes = Require.Range(maxBytes, 1L, Int64.MaxValue, nameof(maxBytes));
        }

        /// <summary>
        /// Read files sent as JSON.
        /// </summary>
        /// <param name="files">Files.</param>
        /// <param name="maxBytes">Largest total size, 1 or more.</param>
        /// <returns>Files.</returns>
        /// <exception cref="ServerException"><c>uploadInvalid</c>.</exception>
        public static FileSet FromUpload(IReadOnlyList<UploadFile> files, long maxBytes)
        {
            Require.NotNull(files, nameof(files));
            FileSet ret = new FileSet(Require.Range(maxBytes, 1, Int64.MaxValue, nameof(maxBytes)));
            foreach (UploadFile file in files)
            {
                if (file == null || file.Path == null) throw Invalid("Every file needs a `path`.", null);
                ret.Add(file.Path, Decode(file.Path, file.Content, file.Encoding));
            }
            return ret.Checked();
        }

        /// <summary>
        /// Read a zip archive. A single top folder that holds everything is removed.
        /// </summary>
        /// <param name="archive">Archive.</param>
        /// <param name="maxBytes">Largest total size after unpacking, 1 or more.</param>
        /// <returns>Files.</returns>
        /// <exception cref="ServerException"><c>uploadInvalid</c>.</exception>
        public static FileSet FromZip(byte[] archive, long maxBytes)
        {
            Require.NotNull(archive, nameof(archive));
            FileSet ret = new FileSet(Require.Range(maxBytes, 1, Int64.MaxValue, nameof(maxBytes)));
            try
            {
                using ZipArchive zip = new ZipArchive(new MemoryStream(archive, false), ZipArchiveMode.Read);
                List<ZipArchiveEntry> entries = zip.Entries.Where(e => !e.FullName.EndsWith('/') && !e.FullName.StartsWith("__MACOSX/", StringComparison.Ordinal) && e.Name != ".DS_Store").ToList();
                if (entries.Count > MaxFiles) throw Invalid("There are more than " + MaxFiles + " files.", null);
                string top = entries.Count > 0 && entries[0].FullName.Contains('/', StringComparison.Ordinal) ? entries[0].FullName.Substring(0, entries[0].FullName.IndexOf('/', StringComparison.Ordinal) + 1) : "";
                if (!entries.All(e => e.FullName.StartsWith(top, StringComparison.Ordinal)) || top == "../" || top == "./") top = "";
                foreach (ZipArchiveEntry entry in entries)
                {
                    // The upper half holds the Unix mode. 0xA000 marks a symbolic link.
                    if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000) throw Invalid("Links are not allowed.", entry.FullName);
                    ret.Add(entry.FullName.Substring(top.Length), ret.Unpack(entry));
                }
            }
            catch (InvalidDataException e)
            {
                throw new ServerException(ErrorCodes.UploadInvalid, "This is not a readable zip file.", null, null, e);
            }
            return ret.Checked();
        }

        /// <summary>
        /// Decode a file as UTF-8 text.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <returns>Text without a byte order mark.</returns>
        /// <exception cref="ServerException"><c>uploadInvalid</c>: the file is not UTF-8 text.</exception>
        public string Text(string path)
        {
            try
            {
                string text = new UTF8Encoding(false, true).GetString(_Files[Require.NotBlank(path, nameof(path))]);
                if (text.Contains('\0', StringComparison.Ordinal)) throw Invalid("The file is not text.", path);
                return text.StartsWith('\uFEFF') ? text.Substring(1) : text;
            }
            catch (DecoderFallbackException)
            {
                throw Invalid("The file is not UTF-8 text.", path);
            }
        }

        /// <summary>
        /// SHA-256 of content in lower case hexadecimal.
        /// </summary>
        /// <param name="content">Content.</param>
        /// <returns>Hash.</returns>
        public static string HashOf(byte[] content)
        {
            return Convert.ToHexStringLower(SHA256.HashData(Require.NotNull(content, nameof(content))));
        }

        /// <summary>
        /// No files.
        /// </summary>
        /// <returns>Files.</returns>
        internal static FileSet Empty()
        {
            return new FileSet(1);
        }

        /// <summary>
        /// The files of a stored pack, whose paths were checked when they were stored.
        /// </summary>
        /// <param name="files">Content by path.</param>
        /// <param name="maxBytes">Largest total size after a change, 1 or more.</param>
        /// <returns>Files.</returns>
        internal static FileSet Stored(IEnumerable<KeyValuePair<string, byte[]>> files, long maxBytes)
        {
            FileSet ret = new FileSet(maxBytes);
            foreach (KeyValuePair<string, byte[]> file in Require.NotNull(files, nameof(files)))
            {
                ret._Files[file.Key] = file.Value;
                ret._Names.Add(file.Key);
                ret.SizeBytes += file.Value.LongLength;
            }
            return ret;
        }

        /// <summary>
        /// The same files with changes. These files stay as they are. New paths obey the rules of an upload.
        /// </summary>
        /// <param name="edits">Changes in order.</param>
        /// <param name="pinned">Path that no change may touch.</param>
        /// <returns>Files.</returns>
        /// <exception cref="ServerException"><c>uploadInvalid</c>.</exception>
        internal FileSet With(IReadOnlyList<PackFileEdit> edits, string pinned)
        {
            Require.NotNull(edits, nameof(edits));
            Require.NotBlank(pinned, nameof(pinned));
            FileSet ret = new FileSet(_MaxBytes);
            Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(_Files, StringComparer.Ordinal);
            HashSet<string> written = new HashSet<string>(StringComparer.Ordinal);
            foreach (PackFileEdit edit in edits)
            {
                if (edit == null || String.IsNullOrEmpty(edit.Path)) throw Invalid("Every file needs a `path`.", null);
                if (String.Equals(edit.Path, pinned, StringComparison.OrdinalIgnoreCase)) throw Invalid("The file " + pinned + " changes only with the values of the pack.", edit.Path);
                if (edit.Delete)
                {
                    if (!files.Remove(edit.Path)) throw Invalid("There is no such file.", edit.Path, "notFound");
                    written.Remove(edit.Path);
                    continue;
                }
                byte[]? content;
                if (edit.From != null)
                {
                    if (!_Files.TryGetValue(edit.From, out content)) throw Invalid("There is no such file.", edit.From, "notFound");
                }
                else content = Decode(edit.Path, edit.Content, edit.Encoding);
                files[edit.Path] = content;
                written.Add(edit.Path);
            }
            // Stored files keep their names, also those that an earlier version let in.
            foreach (KeyValuePair<string, byte[]> file in files.Where(f => !written.Contains(f.Key))) ret.Take(file.Key, file.Value);
            foreach (string path in written.OrderBy(p => p, StringComparer.Ordinal)) ret.Add(path, files[path]);
            return ret.Checked();
        }

        /// <summary>
        /// The same files with another content for one of them.
        /// </summary>
        /// <param name="path">Path of a file, or of a new one.</param>
        /// <param name="content">Content.</param>
        /// <returns>Files.</returns>
        internal FileSet With(string path, byte[] content)
        {
            Require.NotBlank(path, nameof(path));
            Require.NotNull(content, nameof(content));
            FileSet ret = new FileSet(_MaxBytes);
            foreach (KeyValuePair<string, byte[]> file in _Files.Where(f => f.Key != path)) ret.Take(file.Key, file.Value);
            ret.Take(path, content);
            return ret;
        }

        /// <summary>
        /// Hash of a set of files whose hashes are known.
        /// </summary>
        /// <param name="files">Hash of each file by path, in ordinal order of the paths.</param>
        /// <returns>The value of <see cref="Hash"/> for the same files.</returns>
        internal static string HashOf(IEnumerable<KeyValuePair<string, string>> files)
        {
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, string> file in Require.NotNull(files, nameof(files))) text.Append(file.Key).Append('\n').Append(file.Value).Append('\n');
            return Tokens.Hash(text.ToString());
        }

        private static ServerException Invalid(string message, string? path, string code = "invalid")
        {
            ServerException ret = new ServerException(ErrorCodes.UploadInvalid, message);
            if (path == null) return ret;
            string shown = path.Length > _MaxPath ? path.Substring(0, _MaxPath) : path;
            return ret.With("path", shown).Field("files", code, message, "path", shown);
        }

        private static byte[] Decode(string path, string? content, string? encoding)
        {
            if (content == null) throw Invalid("The file has no `content`.", path);
            if (encoding != null && encoding != "text" && encoding != "base64") throw Invalid("`encoding` must be text or base64.", path);
            try
            {
                return encoding == "base64" ? Convert.FromBase64String(content) : Encoding.UTF8.GetBytes(content);
            }
            catch (FormatException)
            {
                throw Invalid("The content is not base64.", path);
            }
        }

        private void Take(string path, byte[] content)
        {
            SizeBytes += content.LongLength;
            if (SizeBytes > _MaxBytes) throw Invalid("The files are larger than " + _MaxBytes + " bytes.", path);
            _Names.Add(path);
            _Files[path] = content;
        }

        private byte[] Unpack(ZipArchiveEntry entry)
        {
            // The size in the archive may be wrong, so the unpacked bytes are counted.
            using Stream source = entry.Open();
            using MemoryStream ret = new MemoryStream();
            byte[] buffer = new byte[65536];
            int count;
            while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (SizeBytes + ret.Length + count > _MaxBytes) throw Invalid("The files are larger than " + _MaxBytes + " bytes.", entry.FullName);
                ret.Write(buffer, 0, count);
            }
            return ret.ToArray();
        }

        private void Add(string path, byte[] content)
        {
            string[] parts = path.Split('/');
            bool safe = path.Length > 0 && path.Length <= _MaxPath && !path.Any(c => Char.IsControl(c) || c == '\\' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|')
                && parts.All(p => p.Length > 0 && p != "." && p != ".." && !p.EndsWith('.') && !p.EndsWith(' ') && !p.StartsWith(' '));
            if (!safe) throw Invalid("The path is not a safe relative path.", path, "unsafePath");
            // Two names that differ only in case overwrite each other on Windows and macOS.
            if (!_Names.Add(path)) throw Invalid("The path appears twice.", path);
            if (_Files.Count >= MaxFiles) throw Invalid("There are more than " + MaxFiles + " files.", null);
            SizeBytes += content.LongLength;
            if (SizeBytes > _MaxBytes) throw Invalid("The files are larger than " + _MaxBytes + " bytes.", path);
            _Files.Add(path, content);
        }

        private FileSet Checked()
        {
            if (_Files.Count < 1) throw Invalid("There are no files.", null);
            foreach (string path in _Files.Keys)
            {
                for (int at = path.IndexOf('/', StringComparison.Ordinal); at > 0; at = path.IndexOf('/', at + 1)) if (_Names.Contains(path.Substring(0, at))) throw Invalid("A file and a folder have the same path.", path);
            }
            return this;
        }
    }
}

namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// An in-memory file system for simulated tools. Paths are relative, forward-slash, case-sensitive. Thread safe.
    /// </summary>
    public class VirtualFileSystem
    {
        private readonly Dictionary<string, string> _Files = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly object _Lock = new object();

        /// <summary>
        /// Instantiate with initial files.
        /// </summary>
        /// <param name="files">Initial files, or null.</param>
        public VirtualFileSystem(Dictionary<string, string>? files)
        {
            if (files != null)
                foreach (KeyValuePair<string, string> kvp in files) _Files[NormalizePath(kvp.Key)] = kvp.Value ?? "";
        }

        /// <summary>
        /// Normalize a path: forward slashes, no leading "./" or "/", no trailing "/".
        /// </summary>
        /// <param name="path">Path.</param>
        /// <returns>Normalized path.</returns>
        public static string NormalizePath(string? path)
        {
            string p = (path ?? "").Trim().Replace('\\', '/');
            while (p.StartsWith("./", StringComparison.Ordinal)) p = p.Substring(2);
            p = p.TrimStart('/');
            p = p.TrimEnd('/');
            if (p == ".") p = "";
            return p;
        }

        /// <summary>
        /// Read a file.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <returns>Content, or null when the file does not exist.</returns>
        public string? Read(string path)
        {
            ArgumentNullException.ThrowIfNull(path);
            lock (_Lock)
            {
                string? content;
                return _Files.TryGetValue(NormalizePath(path), out content) ? content : null;
            }
        }

        /// <summary>
        /// Create or replace a file.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="content">Content.</param>
        public void Write(string path, string content)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(content);
            lock (_Lock) _Files[NormalizePath(path)] = content ?? "";
        }

        /// <summary>
        /// Delete a file or every file under a folder.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <returns>Number of files deleted.</returns>
        public int Delete(string path)
        {
            ArgumentNullException.ThrowIfNull(path);
            string p = NormalizePath(path);
            lock (_Lock)
            {
                List<string> keys = _Files.Keys.Where(k => p.Length == 0 || k == p || k.StartsWith(p + "/", StringComparison.Ordinal)).ToList();
                foreach (string k in keys) _Files.Remove(k);
                return keys.Count;
            }
        }

        /// <summary>
        /// List files under a folder (every file when the folder is empty), sorted.
        /// </summary>
        /// <param name="folder">Folder.</param>
        /// <returns>Paths.</returns>
        public List<string> List(string? folder)
        {
            string p = NormalizePath(folder);
            lock (_Lock)
            {
                return _Files.Keys.Where(k => p.Length == 0 || k == p || k.StartsWith(p + "/", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// Copy of every file.
        /// </summary>
        /// <returns>Path to content.</returns>
        public Dictionary<string, string> Snapshot()
        {
            lock (_Lock) return new Dictionary<string, string>(_Files, StringComparer.Ordinal);
        }
    }
}

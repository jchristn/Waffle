namespace Waffle.Workspaces
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using Waffle.Exceptions;

    /// <summary>
    /// Checks relative paths the same way on every operating system. Thread safe (stateless).
    /// </summary>
    public static class WorkspacePath
    {
        /// <summary>
        /// Longest path accepted, in characters.
        /// </summary>
        public const int MaxLength = 1024;

        /// <summary>
        /// Normalize a relative path: forward slashes, no empty or "." parts.
        /// </summary>
        /// <param name="path">Path, or null.</param>
        /// <returns>Normalized path.</returns>
        /// <exception cref="WorkspacePathException">The path is blank, absolute, too long, goes to a parent folder or
        /// contains a character that is not allowed.</exception>
        public static string Normalize(string? path)
        {
            string? problem = Problem(path);
            if (problem != null) throw new WorkspacePathException(path, "Path '" + Printable(path) + "' " + problem + ".");
            return String.Join('/', Parts(path!));
        }

        /// <summary>
        /// Say what is wrong with a relative path.
        /// </summary>
        /// <param name="path">Path, or null.</param>
        /// <returns>The rest of a sentence that starts with the path, or null when the path is fine.</returns>
        public static string? Problem(string? path)
        {
            if (String.IsNullOrWhiteSpace(path)) return "is empty";
            if (path.Length > MaxLength) return "is longer than " + MaxLength + " characters";
            foreach (char c in path) if (Char.IsControl(c)) return "contains a control character";
            if (path[0] == '/' || path[0] == '\\') return "must be relative";
            if (path.Length > 1 && path[1] == ':' && Char.IsAsciiLetter(path[0])) return "must be relative";
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && path.Contains(':')) return "contains a colon";
            List<string> parts = Parts(path);
            if (parts.Count < 1) return "names no file";
            foreach (string part in parts)
            {
                // Windows drops trailing dots and spaces, so ".. " would mean the parent folder there.
                if (part.TrimEnd('.', ' ').Length < 1) return part == ".." ? "must not go to a parent folder" : "has a part made only of dots or spaces";
            }
            return null;
        }

        private static List<string> Parts(string path)
        {
            List<string> ret = new List<string>();
            foreach (string part in path.Replace('\\', '/').Split('/')) if (part.Length > 0 && part != ".") ret.Add(part);
            return ret;
        }

        private static string Printable(string? path)
        {
            if (path == null) return "";
            char[] chars = path.Length > 200 ? path.Substring(0, 200).ToCharArray() : path.ToCharArray();
            for (int i = 0; i < chars.Length; i++) if (Char.IsControl(chars[i])) chars[i] = '?';
            return new string(chars);
        }
    }
}

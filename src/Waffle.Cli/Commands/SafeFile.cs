namespace Waffle.Cli.Commands
{
    using System;
    using System.IO;
    using System.Text;

    /// <summary>
    /// Replaces files of the user in one step, so that a crash or a full disk leaves the old content or the new one, and
    /// never a part.
    /// </summary>
    public static class SafeFile
    {
        /// <summary>
        /// Write a text file as UTF-8 without a byte order mark. A symbolic link stays a link, and its target is replaced. The
        /// file keeps its permissions.
        /// </summary>
        /// <param name="path">File. Not blank. Its folder must exist.</param>
        /// <param name="text">Content. Not null.</param>
        /// <exception cref="ArgumentNullException">A value is null.</exception>
        /// <exception cref="ArgumentException">Path is blank.</exception>
        /// <exception cref="IOException">The file could not be written.</exception>
        /// <exception cref="UnauthorizedAccessException">The file may not be written.</exception>
        public static void WriteText(string path, string text)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            ArgumentNullException.ThrowIfNull(text);
            FileInfo file = new FileInfo(Path.GetFullPath(path));
            string target = file.LinkTarget == null ? file.FullName : file.ResolveLinkTarget(true)!.FullName;
            bool exists = File.Exists(target);
            // Moving another file over it would get around the protection.
            if (exists && (File.GetAttributes(target) & FileAttributes.ReadOnly) != 0) throw new UnauthorizedAccessException("The file is read-only: " + target);
            string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(new UTF8Encoding(false).GetBytes(text));
                    stream.Flush(true);
                }
                if (exists && !OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, File.GetUnixFileMode(target));
                File.Move(temporary, target, true);
            }
            catch
            {
                if (File.Exists(temporary)) File.Delete(temporary);
                throw;
            }
        }
    }
}

namespace Waffle.Server.Core
{
    using System;
    using System.IO;

    /// <summary>
    /// Creates files and folders that only the account of the server can read. They hold password hashes, prompts and answers.
    /// On Windows, the rights of the parent folder apply. What exists already keeps its rights.
    /// </summary>
    public static class PrivateFiles
    {
        private const UnixFileMode _File = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        /// <summary>
        /// Create a folder and the folders above it when they do not exist.
        /// </summary>
        /// <param name="path">Folder.</param>
        public static void CreateFolder(string path)
        {
            Require.NotBlank(path, nameof(path));
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(path);
                return;
            }
            string full = Path.GetFullPath(path);
            // The mode applies to the last folder only, so the folders above it come first.
            string? parent = Path.GetDirectoryName(full);
            if (parent != null && !Directory.Exists(parent)) CreateFolder(parent);
            Directory.CreateDirectory(full, _File | UnixFileMode.UserExecute);
        }

        /// <summary>
        /// Create a file for writing.
        /// </summary>
        /// <param name="path">File. It must not exist.</param>
        /// <returns>Stream. The caller disposes it.</returns>
        /// <exception cref="IOException">The file exists or cannot be created.</exception>
        public static FileStream CreateFile(string path)
        {
            Require.NotBlank(path, nameof(path));
            FileStreamOptions options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.ReadWrite };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = _File;
            return new FileStream(path, options);
        }
    }
}

namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Deletes folders in which other programs worked. Thread safe (stateless).
    /// </summary>
    internal static class RunnerFolders
    {
        /// <summary>
        /// Delete a folder with everything in it, also what was made read-only. Links are deleted, not followed.
        /// </summary>
        /// <param name="path">Folder. Not empty. It may be missing.</param>
        /// <returns>Null when it is gone, otherwise what stood in the way.</returns>
        internal static string? TryDelete(string path)
        {
            RunnerGuard.Text(path, 4096, nameof(path));
            try
            {
                if (!Directory.Exists(path)) return null;
                Open(path);
                Directory.Delete(path, true);
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return ex.Message;
            }
        }

        private static void Open(string root)
        {
            Stack<string> folders = new Stack<string>();
            folders.Push(root);
            while (folders.Count > 0)
            {
                string folder = folders.Pop();
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                foreach (FileSystemInfo item in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                {
                    if (item.LinkTarget != null) continue;
                    if (item is DirectoryInfo) folders.Push(item.FullName);
                    else if (OperatingSystem.IsWindows() && (item.Attributes & FileAttributes.ReadOnly) != 0) item.Attributes &= ~FileAttributes.ReadOnly;
                }
            }
        }
    }
}

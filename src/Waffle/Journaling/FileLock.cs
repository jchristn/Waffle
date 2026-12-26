namespace Waffle.Journaling
{
    using System;
    using System.IO;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Locks of files on Unix, where FileStream knows only two: one that keeps every other FileStream out, also one that only
    /// reads, and one that lets a second writer in.
    /// </summary>
    internal static class FileLock
    {
        private const int _Shared = 1;
        private const int _NoWait = 4;

        /// <summary>
        /// Let others read a file that this process has locked for itself alone. A second process that asks for the file alone
        /// is still refused. Does nothing on Windows.
        /// </summary>
        /// <param name="stream">Stream opened with FileShare.None.</param>
        /// <returns>False when another process took the file in between, so that this one has lost it.</returns>
        internal static bool LetOthersRead(FileStream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            if (OperatingSystem.IsWindows()) return true;
            try
            {
                if (Flock(stream.SafeFileHandle.DangerousGetHandle().ToInt32(), _Shared | _NoWait) == 0) return true;
                // Any other error, such as a file system without locks, leaves things as they were.
                return !IsLocked(Marshal.GetLastPInvokeError());
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
            {
                return true;
            }
        }

        /// <summary>
        /// Whether opening a file failed because another process has it open.
        /// </summary>
        /// <param name="ex">Exception of the attempt.</param>
        /// <returns>True when it did.</returns>
        internal static bool IsLocked(IOException ex)
        {
            ArgumentNullException.ThrowIfNull(ex);
            return IsLocked(ex.HResult & 0xFFFF);
        }

        // ERROR_SHARING_VIOLATION and ERROR_LOCK_VIOLATION on Windows, EWOULDBLOCK on Linux and on macOS.
        private static bool IsLocked(int code)
        {
            if (OperatingSystem.IsWindows()) return code == 32 || code == 33;
            return code == (OperatingSystem.IsLinux() ? 11 : 35);
        }

        [DllImport("libc", EntryPoint = "flock", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
        private static extern int Flock(int handle, int operation);
    }
}

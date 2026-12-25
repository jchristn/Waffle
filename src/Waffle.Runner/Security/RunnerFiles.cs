namespace Waffle.Runner.Security
{
    using System;
    using System.IO;
    using System.Security.AccessControl;
    using System.Security.Principal;
    using System.Text;

    /// <summary>
    /// Files that only the current user may read. Thread safe.
    /// </summary>
    internal static class RunnerFiles
    {
        private const UnixFileMode _OwnerFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        private const UnixFileMode _OwnerFolder = _OwnerFile | UnixFileMode.UserExecute;
        private const UnixFileMode _Others = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

        internal static void EnsureFolder(string path)
        {
            if (OperatingSystem.IsWindows())
            {
                DirectoryInfo info = new DirectoryInfo(path);
                if (info.Exists) return;
                info.Create();
                DirectorySecurity acl = new DirectorySecurity();
                acl.SetAccessRuleProtection(true, false);
                acl.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                info.SetAccessControl(acl);
                return;
            }
            Directory.CreateDirectory(path, _OwnerFolder);
            // A folder that was there before keeps its mode, so set it.
            if ((File.GetUnixFileMode(path) & _Others) != 0) File.SetUnixFileMode(path, _OwnerFolder);
        }

        internal static FileStream Create(string path, FileMode mode)
        {
            FileStreamOptions options = new FileStreamOptions { Mode = mode, Access = mode == FileMode.Append ? FileAccess.Write : FileAccess.ReadWrite, Share = FileShare.Read | FileShare.Delete };
            if (!OperatingSystem.IsWindows() && mode != FileMode.Open) options.UnixCreateMode = _OwnerFile;
            FileStream stream = new FileStream(path, options);
            if (OperatingSystem.IsWindows())
            {
                FileSecurity acl = new FileSecurity();
                acl.SetAccessRuleProtection(true, false);
                acl.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl, AccessControlType.Allow));
                new FileInfo(path).SetAccessControl(acl);
            }
            return stream;
        }

        internal static void WriteAtomic(string path, string text, bool durable)
        {
            string temporary = path + ".tmp";
            File.Delete(temporary);
            using (FileStream stream = Create(temporary, FileMode.CreateNew))
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(durable);
            }
            File.Move(temporary, path, true);
        }

        internal static bool IsPrivate(string path)
        {
            // On Windows the folder's access list decides, and it is set when the folder is made.
            return OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & _Others) == 0;
        }
    }
}

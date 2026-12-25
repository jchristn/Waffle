namespace Waffle.Workspaces
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Subjects.Harness;

    /// <summary>
    /// A workspace in a folder on this computer. It limits where Waffle reads and writes. It does not contain a hostile
    /// process: a command runs with the rights of the user who started Waffle. Thread safe, except that two callers must
    /// not write the same file at once.
    /// </summary>
    public class LocalWorkspace : IWorkspace, IWorkspaceSnapshots, IWorkspaceDeletes, IWorkspaceHashes
    {
        /// <summary>
        /// Folder at the top of a workspace that belongs to Waffle and its harness adapters.
        /// </summary>
        public const string WaffleFolder = Sandbox.WaffleFolder;

        /// <summary>
        /// Most files one snapshot records.
        /// </summary>
        public const int MaxSnapshotFiles = 50000;

        /// <summary>
        /// Variables passed to commands when the environment is not inherited, in addition to
        /// <see cref="HarnessSubject.MinimalEnvironment"/>: where common toolchains and their caches are.
        /// </summary>
        public static IReadOnlyList<string> ToolchainEnvironment { get; } = new List<string>
        {
            "DOTNET_CLI_HOME", "DOTNET_HOST_PATH", "NUGET_PACKAGES", "JAVA_HOME", "GOROOT", "GOPATH", "GOCACHE", "GOMODCACHE", "GOTOOLCHAIN",
            "CARGO_HOME", "RUSTUP_HOME", "RUSTUP_TOOLCHAIN", "GEM_HOME", "GEM_PATH", "RBENV_ROOT", "PYENV_ROOT", "VIRTUAL_ENV", "NVM_DIR",
            "XDG_CACHE_HOME", "XDG_CONFIG_HOME", "XDG_DATA_HOME", "SDKROOT", "DEVELOPER_DIR"
        };

        private const int _MaxLinks = 40;
        private readonly CancellationTokenSource _Closed = new CancellationTokenSource();
        private readonly string _Root;
        private readonly bool _DeleteOnDispose;
        private long _MaxFileBytes = 64L * 1024 * 1024;
        private long _MaxSnapshotContentBytes = 64L * 1024 * 1024;
        private string _HostLabel = "this computer";
        private int _Disposed = 0;

        /// <inheritdoc />
        public string Id { get; }

        /// <summary>
        /// Names the computer in messages. Default "this computer". Must not be blank.
        /// </summary>
        /// <exception cref="ArgumentException">Null or blank.</exception>
        public string HostLabel
        {
            get { return _HostLabel; }
            set { _HostLabel = Guard.NotBlank(value); }
        }

        /// <inheritdoc />
        public string? LocalPath
        {
            get { return _Root; }
        }

        /// <summary>
        /// True to give commands every variable of this process. Default false: they get the usual system and toolchain
        /// variables only, so API keys in the environment do not reach them.
        /// </summary>
        public bool InheritEnvironment { get; set; } = false;

        /// <summary>
        /// Largest file that can be read. Default 67108864 (64 MiB), minimum 1, maximum 1073741824 (1 GiB).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public long MaxFileBytes
        {
            get { return _MaxFileBytes; }
            set { _MaxFileBytes = Guard.Range((long?)value, 1, 1073741824)!.Value; }
        }

        /// <summary>
        /// Bytes of file content one snapshot keeps in total. Files beyond it are recorded with their hash only.
        /// Default 67108864 (64 MiB), minimum 0, maximum 1073741824 (1 GiB).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public long MaxSnapshotContentBytes
        {
            get { return _MaxSnapshotContentBytes; }
            set { _MaxSnapshotContentBytes = Guard.Range((long?)value, 0, 1073741824)!.Value; }
        }

        /// <summary>
        /// Use an existing folder.
        /// </summary>
        /// <param name="directory">Folder. Must exist.</param>
        /// <param name="deleteOnDispose">True to delete the folder and everything in it on dispose. Default false.</param>
        /// <exception cref="ArgumentException">Directory is null or blank.</exception>
        /// <exception cref="SandboxException">The folder does not exist.</exception>
        public LocalWorkspace(string directory, bool deleteOnDispose = false)
        {
            Guard.NotBlank(directory, nameof(directory));
            string full = Path.GetFullPath(directory);
            if (!Directory.Exists(full)) throw new SandboxException("Workspace folder '" + full + "' does not exist.");
            _Root = RealPath(full);
            if (_Root == Path.GetPathRoot(_Root)) throw new SandboxException("Workspace folder '" + full + "' is the root of a drive.");
            _DeleteOnDispose = deleteOnDispose;
            Id = "ws_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        }

        /// <inheritdoc />
        public async Task<WorkspaceCommandResult> RunAsync(WorkspaceCommand command, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(command);
            CheckOpen();
            token.ThrowIfCancellationRequested();
            Guard.NotBlank(command.Executable, nameof(command.Executable));

            string? executable;
            bool absolute = Path.IsPathRooted(command.Executable);
            if (!absolute && (command.Executable.Contains('/') || command.Executable.Contains('\\')))
            {
                executable = Resolve(command.Executable, true);
                if (!File.Exists(executable)) executable = null;
            }
            else
            {
                executable = HarnessLocator.FindOnPath(command.Executable);
            }
            if (executable == null)
                return new WorkspaceCommandResult { Started = false, ExitCode = -1, StandardError = "'" + command.Executable + "' was not found." };

            ProcessStartInfo start = new ProcessStartInfo { FileName = executable, WorkingDirectory = _Root };
            foreach (string a in command.Arguments) start.ArgumentList.Add(a);
            if (!InheritEnvironment)
            {
                HashSet<string> keep = new HashSet<string>(HarnessSubject.MinimalEnvironment.Concat(ToolchainEnvironment), StringComparer.OrdinalIgnoreCase);
                foreach (string name in start.Environment.Keys.ToList()) if (!keep.Contains(name)) start.Environment.Remove(name);
            }
            start.Environment["PWD"] = _Root;
            foreach (KeyValuePair<string, string> kv in command.Environment) start.Environment[kv.Key] = kv.Value;

            using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, _Closed.Token))
            {
                try
                {
                    return await WorkspaceProcess.RunAsync(start, command.TimeoutSeconds, command.MaxOutputChars, linked.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw new OperationCanceledException(token);
                }
            }
        }

        /// <inheritdoc />
        public async Task<byte[]?> ReadAsync(string relativePath, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(relativePath);
            CheckOpen();
            token.ThrowIfCancellationRequested();
            string full = Resolve(relativePath, true);
            try
            {
                FileInfo info = new FileInfo(full);
                if (!info.Exists) return null;
                return await ReadFileAsync(info, relativePath, token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new SandboxException("Could not read '" + relativePath + "': " + ex.Message, ex);
            }
        }

        /// <inheritdoc />
        public WorkspaceHashEnum HashKind
        {
            get { return WorkspaceHashEnum.Sha256; }
        }

        /// <inheritdoc />
        public async Task<string?> HashAsync(string relativePath, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(relativePath);
            CheckOpen();
            token.ThrowIfCancellationRequested();
            string full = Resolve(relativePath, true);
            try
            {
                FileInfo info = new FileInfo(full);
                if (!info.Exists) return null;
                // Pipes, sockets and devices report no length. Opening one could wait forever.
                if (info.Length < 1) return Hash(Array.Empty<byte>());
                using (FileStream stream = OpenRead(info.FullName)) return Convert.ToHexString(await SHA256.HashDataAsync(stream, token).ConfigureAwait(false)).ToLowerInvariant();
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new SandboxException("Could not read '" + relativePath + "': " + ex.Message, ex);
            }
        }

        /// <inheritdoc />
        public async Task WriteAsync(string relativePath, byte[] content, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(relativePath);
            ArgumentNullException.ThrowIfNull(content);
            CheckOpen();
            token.ThrowIfCancellationRequested();
            string full = Resolve(relativePath, true);
            if (full == _Root) throw new WorkspacePathException(relativePath, "Path '" + relativePath + "' is the workspace itself.");
            if (!File.Exists(full) && LinkTargetOf(Resolve(relativePath, false)) != null)
                throw new WorkspacePathException(relativePath, "Path '" + relativePath + "' is a link to a missing file.");
            string parent = Path.GetDirectoryName(full)!;
            string temporary = Path.Combine(parent, ".waffle-write-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant());
            try
            {
                if (Directory.Exists(full)) throw new SandboxException("Could not write '" + relativePath + "': it is a folder.");
                Directory.CreateDirectory(parent);
                // Writing beside the file and renaming never leaves half a file, and never writes through a hard link or
                // into a pipe that something put in its place.
                await File.WriteAllBytesAsync(temporary, content, token).ConfigureAwait(false);
                if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && File.Exists(full)) File.SetUnixFileMode(temporary, File.GetUnixFileMode(full));
                File.Move(temporary, full, true);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                DeleteQuietly(temporary);
                throw new SandboxException("Could not write '" + relativePath + "': " + ex.Message, ex);
            }
            catch (OperationCanceledException)
            {
                DeleteQuietly(temporary);
                throw;
            }
        }

        /// <inheritdoc />
        public Task DeleteAsync(string relativePath, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(relativePath);
            CheckOpen();
            token.ThrowIfCancellationRequested();
            string full = Resolve(relativePath, false);
            try
            {
                if (Directory.Exists(full) && LinkTargetOf(full) == null) throw new SandboxException("Could not delete '" + relativePath + "': it is a folder.");
                if (Directory.Exists(Path.GetDirectoryName(full))) File.Delete(full);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new SandboxException("Could not delete '" + relativePath + "': " + ex.Message, ex);
            }
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public async Task<WorkspaceSnapshot> SnapshotAsync(CancellationToken token)
        {
            CheckOpen();
            WorkspaceSnapshot ret = new WorkspaceSnapshot();
            long kept = 0;
            Stack<string> folders = new Stack<string>();
            folders.Push(_Root);
            while (folders.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string folder = folders.Pop();
                List<FileSystemInfo> entries;
                try
                {
                    entries = new DirectoryInfo(folder).EnumerateFileSystemInfos().ToList();
                }
                catch (DirectoryNotFoundException) when (folder != _Root)
                {
                    continue;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (folder == _Root) throw new SandboxException("Could not read workspace '" + _Root + "': " + ex.Message, ex);
                    ret.Unreadable.Add(Relative(folder));
                    continue;
                }
                foreach (FileSystemInfo entry in entries)
                {
                    token.ThrowIfCancellationRequested();
                    string rel = Relative(entry.FullName);
                    string? link = LinkTargetOf(entry.FullName);
                    if (link == null && entry is DirectoryInfo)
                    {
                        if (!IsLeftOut(rel + "/x")) folders.Push(entry.FullName);
                        continue;
                    }
                    if (IsLeftOut(rel)) continue;
                    if (ret.Files.Count >= MaxSnapshotFiles) throw new SandboxException("The workspace has more than " + MaxSnapshotFiles + " files.");
                    if (link != null)
                    {
                        ret.Files[rel] = new WorkspaceFile { Path = rel, LinkTarget = link, Hash = Hash(Encoding.UTF8.GetBytes(link)) };
                        continue;
                    }
                    try
                    {
                        FileInfo info = (FileInfo)entry;
                        WorkspaceFile file = new WorkspaceFile { Path = rel, Length = info.Length };
                        if (info.Length <= MaxFileBytes && kept + info.Length <= MaxSnapshotContentBytes)
                        {
                            file.Content = await ReadFileAsync(info, rel, token).ConfigureAwait(false);
                            file.Hash = Hash(file.Content);
                            kept += file.Content.Length;
                        }
                        else
                        {
                            using (FileStream stream = OpenRead(info.FullName))
                                file.Hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, token).ConfigureAwait(false)).ToLowerInvariant();
                        }
                        ret.Files[rel] = file;
                    }
                    catch (FileNotFoundException)
                    {
                        // Deleted since the folder was listed.
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        ret.Unreadable.Add(rel);
                    }
                }
            }
            ret.Unreadable.Sort(StringComparer.Ordinal);
            return ret;
        }

        /// <summary>
        /// Stop running commands, then delete the folder when this workspace owns it.
        /// </summary>
        /// <returns>Task.</returns>
        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _Disposed, 1) == 1) return;
            await _Closed.CancelAsync().ConfigureAwait(false);
            if (_DeleteOnDispose)
            {
                for (int attempt = 0; attempt < 5 && Directory.Exists(_Root); attempt++)
                {
                    if (attempt > 0) await Task.Delay(100 * attempt).ConfigureAwait(false);
                    try
                    {
                        MakeDeletable(_Root);
                        Directory.Delete(_Root, true);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        // A stopped process may still hold a file for a moment.
                    }
                }
            }
            GC.SuppressFinalize(this);
        }

        private static string? LinkTargetOf(string full)
        {
            FileInfo info = new FileInfo(full);
            return info.LinkTarget;
        }

        internal static string RealPath(string full)
        {
            string current = Path.GetPathRoot(full)!;
            Stack<string> rest = new Stack<string>(Split(full.Substring(current.Length)).AsEnumerable().Reverse());
            int links = 0;
            while (rest.Count > 0)
            {
                string part = rest.Pop();
                if (part == "..")
                {
                    current = Path.GetDirectoryName(current) ?? current;
                    continue;
                }
                string next = Path.Combine(current, part);
                string? target = LinkTargetOf(next);
                if (target == null)
                {
                    current = next;
                    continue;
                }
                if (++links > _MaxLinks) throw new SandboxException("Workspace folder '" + full + "' passes through too many links.");
                if (Path.IsPathRooted(target))
                {
                    current = Path.GetPathRoot(target)!;
                    target = target.Substring(current.Length);
                }
                foreach (string p in Split(target).AsEnumerable().Reverse()) rest.Push(p);
            }
            return current.Length > 1 ? current.TrimEnd(Path.DirectorySeparatorChar) : current;
        }

        private static List<string> Split(string path)
        {
            return path.Split(new char[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries).Where(p => p != ".").ToList();
        }

        private static string Hash(byte[] content)
        {
            return Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
        }

        private static FileStream OpenRead(string full)
        {
            return new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }

        private static void DeleteQuietly(string full)
        {
            try
            {
                File.Delete(full);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // The failure that brought us here is the one to report.
            }
        }

        private static bool IsLeftOut(string relativePath)
        {
            string first = relativePath.Split('/')[0];
            return first == WaffleFolder || first == ".git" || Sandbox.IsToolCache(relativePath);
        }

        private static void MakeDeletable(string root)
        {
            Stack<string> folders = new Stack<string>();
            folders.Push(root);
            bool windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            while (folders.Count > 0)
            {
                string folder = folders.Pop();
                if (!windows) File.SetUnixFileMode(folder, File.GetUnixFileMode(folder) | UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                foreach (FileSystemInfo entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                {
                    // Links are never followed, so nothing outside the workspace is touched.
                    if (entry.LinkTarget != null) continue;
                    if (entry is DirectoryInfo) folders.Push(entry.FullName);
                    else if (windows && (entry.Attributes & FileAttributes.ReadOnly) != 0) entry.Attributes &= ~FileAttributes.ReadOnly;
                }
            }
        }

        private async Task<byte[]> ReadFileAsync(FileInfo info, string relativePath, CancellationToken token)
        {
            // Pipes, sockets and devices report no length. Opening one could wait forever, so nothing without a length is opened.
            if (info.Length < 1) return Array.Empty<byte>();
            if (info.Length > MaxFileBytes) throw new SandboxException("Could not read '" + relativePath + "': it has " + info.Length + " bytes, more than the limit of " + MaxFileBytes + ".");
            using (FileStream stream = OpenRead(info.FullName))
            using (MemoryStream memory = new MemoryStream((int)info.Length))
            {
                byte[] buffer = new byte[65536];
                while (true)
                {
                    int n = await stream.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false);
                    if (n < 1) return memory.ToArray();
                    if (memory.Length + n > MaxFileBytes) throw new SandboxException("Could not read '" + relativePath + "': it grew past the limit of " + MaxFileBytes + " bytes.");
                    memory.Write(buffer, 0, n);
                }
            }
        }

        private string Relative(string full)
        {
            string rel = full.Substring(_Root.Length).TrimStart(Path.DirectorySeparatorChar);
            return Path.DirectorySeparatorChar == '/' ? rel : rel.Replace(Path.DirectorySeparatorChar, '/');
        }

        private void CheckOpen()
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _Disposed) == 1, this);
        }

        private string Resolve(string relativePath, bool followLast)
        {
            // Walk one part at a time and follow links by hand, so every step can be checked against the workspace.
            Stack<string> rest = new Stack<string>(WorkspacePath.Normalize(relativePath).Split('/').AsEnumerable().Reverse());
            string current = _Root;
            int links = 0;
            while (rest.Count > 0)
            {
                string part = rest.Pop();
                if (part == "..")
                {
                    if (current == _Root) throw Outside(relativePath);
                    current = Path.GetDirectoryName(current)!;
                    continue;
                }
                string next = Path.Combine(current, part);
                string? target;
                try
                {
                    target = LinkTargetOf(next);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    throw new SandboxException("Could not reach '" + relativePath + "': " + ex.Message, ex);
                }
                if (target == null || (!followLast && rest.Count < 1))
                {
                    current = next;
                    continue;
                }
                if (++links > _MaxLinks) throw new WorkspacePathException(relativePath, "Path '" + relativePath + "' passes through too many links.");
                if (Path.IsPathRooted(target))
                {
                    string real = RealPath(Path.GetFullPath(target));
                    if (real != _Root && !real.StartsWith(_Root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw Outside(relativePath);
                    target = real.Substring(_Root.Length);
                    current = _Root;
                }
                foreach (string p in Split(target).AsEnumerable().Reverse()) rest.Push(p);
            }
            return current;
        }

        private static WorkspacePathException Outside(string relativePath)
        {
            return new WorkspacePathException(relativePath, "Path '" + relativePath + "' passes through a link that leaves the workspace.");
        }
    }
}

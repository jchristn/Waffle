namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Workspaces;

    /// <summary>
    /// A temporary folder outside the current directory where a harness episode runs. Fixture scripts append to
    /// .waffle/commands.log. Deleted on dispose unless Keep is true. Not thread safe; one sandbox per trial.
    /// </summary>
    public class Sandbox : IDisposable
    {
        /// <summary>
        /// Name of the folder inside the sandbox that holds Waffle's scripts, state and command log. Excluded from snapshots.
        /// </summary>
        public const string WaffleFolder = ".waffle";

        private static readonly HashSet<string> _NativeFileTools = new HashSet<string>(StringComparer.Ordinal)
        {
            StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.ListFiles, StandardTools.DeletePath
        };

        private static readonly HashSet<string> _CacheFolders = new HashSet<string>(StringComparer.Ordinal)
        {
            "__pycache__", ".pytest_cache", ".mypy_cache", ".ruff_cache"
        };

        // An agent can create links to anywhere on the computer, so no walk over the sandbox follows one.
        private static readonly EnumerationOptions _NoLinks = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        private static readonly UTF8Encoding _Utf8 = new UTF8Encoding(false);
        private bool _Disposed = false;

        /// <summary>
        /// Full path of the sandbox folder.
        /// </summary>
        public string Directory { get; } = "";

        /// <summary>
        /// True to keep the folder on dispose (for inspection).
        /// </summary>
        public bool Keep { get; set; } = false;

        /// <summary>
        /// Full path of the folder holding the tool scripts (.waffle/bin). Prepend it to PATH for the harness.
        /// </summary>
        public string BinDirectory
        {
            get { return Path.Combine(Directory, WaffleFolder, "bin"); }
        }

        /// <summary>
        /// Full path of the folder, outside the sandbox, that holds the scripted tool results. Kept outside so the agent
        /// does not find the expected tool output in its working folder. Deleted together with the sandbox.
        /// </summary>
        public string ResultsDirectory
        {
            get { return Directory + "-results"; }
        }

        /// <summary>
        /// Full path of .waffle/commands.log.
        /// </summary>
        public string CommandLogPath
        {
            get { return Path.Combine(Directory, WaffleFolder, "commands.log"); }
        }

        private Sandbox(string directory)
        {
            Directory = directory;
        }

        /// <summary>
        /// Create a sandbox under the root folder (null uses the system temp folder).
        /// </summary>
        /// <param name="root">Root folder or null.</param>
        /// <returns>Sandbox.</returns>
        /// <exception cref="Waffle.Exceptions.SandboxException">The folder could not be created.</exception>
        public static Sandbox Create(string? root)
        {
            string baseDir = String.IsNullOrWhiteSpace(root) ? Path.GetTempPath() : root;
            string name = "waffle-sbx-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
            string dir = Path.GetFullPath(Path.Combine(baseDir, name));
            try
            {
                System.IO.Directory.CreateDirectory(dir);
                System.IO.Directory.CreateDirectory(Path.Combine(dir, WaffleFolder));
                System.IO.Directory.CreateDirectory(Path.Combine(dir, WaffleFolder, "state"));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                throw new SandboxException("Could not create sandbox folder '" + dir + "': " + ex.Message, ex);
            }
            return new Sandbox(dir);
        }

        /// <summary>
        /// Write files (relative path to content) into the sandbox.
        /// </summary>
        /// <param name="files">Files. Not null.</param>
        /// <exception cref="Waffle.Exceptions.SandboxException">A path escapes the sandbox or cannot be written.</exception>
        public void WriteFiles(Dictionary<string, string> files)
        {
            Guard.NoNullValues(files, nameof(files));
            ObjectDisposedException.ThrowIf(_Disposed, this);
            foreach (KeyValuePair<string, string> kv in files)
            {
                string full = Resolve(kv.Key);
                try
                {
                    string? parent = Path.GetDirectoryName(full);
                    if (parent != null) System.IO.Directory.CreateDirectory(parent);
                    File.WriteAllText(full, kv.Value ?? "", _Utf8);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    throw new SandboxException("Could not write sandbox file '" + kv.Key + "': " + ex.Message, ex);
                }
            }
        }

        /// <summary>
        /// Install executable scripts for the scripted tools of the environment under .waffle/bin (a POSIX shell script
        /// and a .cmd file per tool) that print the scripted result, append the call to .waffle/commands.log and exit
        /// with the scripted exit code, and write .waffle/TOOLS.md describing them. Tools that the harness performs
        /// natively on files (read_file, write_file, list_files, delete_path) get no script unless they are scripted.
        /// Scripted results are returned in order per tool and the last one repeats; WhenArgumentContains is not
        /// applied in a sandbox.
        /// </summary>
        /// <param name="environment">Tool environment. Not null.</param>
        /// <exception cref="Waffle.Exceptions.SandboxException">A script could not be written.</exception>
        public void InstallToolScripts(ToolEnvironment environment)
        {
            ArgumentNullException.ThrowIfNull(environment);
            ObjectDisposedException.ThrowIf(_Disposed, this);

            List<string> tools = new List<string>();
            foreach (string t in environment.Tools) if (!_NativeFileTools.Contains(t) && !tools.Contains(t)) tools.Add(t);
            foreach (ToolDefinition d in environment.CustomTools) if (!tools.Contains(d.Name)) tools.Add(d.Name);
            foreach (ScriptedToolResult s in environment.Scripted) if (!tools.Contains(s.Tool)) tools.Add(s.Tool);

            try
            {
                System.IO.Directory.CreateDirectory(BinDirectory);
                StringBuilder md = new StringBuilder();
                md.Append("# Tools\n\nThese commands are available in this repository. Run them from the repository root.\n\n");
                foreach (string tool in tools)
                {
                    if (!IsSafeToolName(tool)) throw new SandboxException("Tool name '" + tool + "' is not allowed in a sandbox script name.");
                    List<ScriptedToolResult> scripted = environment.Scripted.Where(s => String.Equals(s.Tool, tool, StringComparison.Ordinal)).ToList();
                    if (scripted.Count < 1) scripted.Add(new ScriptedToolResult { Tool = tool, Result = DefaultResult(tool), IsError = false, ExitCode = 0 });
                    string resultsDir = Path.Combine(ResultsDirectory, tool);
                    System.IO.Directory.CreateDirectory(resultsDir);
                    for (int i = 0; i < scripted.Count; i++)
                    {
                        string n = (i + 1).ToString(CultureInfo.InvariantCulture);
                        int code = scripted[i].ExitCode ?? (scripted[i].IsError ? 1 : 0);
                        string text = scripted[i].Result ?? "";
                        if (!text.EndsWith("\n", StringComparison.Ordinal)) text += "\n";
                        File.WriteAllText(Path.Combine(resultsDir, n + ".txt"), text, _Utf8);
                        File.WriteAllText(Path.Combine(resultsDir, n + ".code"), code.ToString(CultureInfo.InvariantCulture) + "\n", _Utf8);
                    }

                    string sh = ShellScript(tool, scripted.Count, ResultsDirectory);
                    string shPath = Path.Combine(BinDirectory, tool);
                    File.WriteAllText(shPath, sh, _Utf8);
                    if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                        File.SetUnixFileMode(shPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                    File.WriteAllText(Path.Combine(BinDirectory, tool + ".cmd"), CmdScript(tool, scripted.Count, ResultsDirectory), _Utf8);

                    ToolDefinition? def = environment.CustomTools.FirstOrDefault(d => d.Name == tool) ?? StandardTools.Get(tool);
                    md.Append("- `.waffle/bin/" + tool + "` (Windows: `.waffle\\bin\\" + tool + ".cmd`)");
                    if (def != null && !String.IsNullOrEmpty(def.Description)) md.Append(": " + def.Description);
                    md.Append('\n');
                }
                File.WriteAllText(Path.Combine(Directory, WaffleFolder, "TOOLS.md"), md.ToString(), _Utf8);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new SandboxException("Could not install tool scripts in '" + Directory + "': " + ex.Message, ex);
            }
        }

        /// <summary>
        /// Make paths read-only, the sandbox form of a case's failWrites: a harness that tries to change them gets a
        /// permission error from the file system. A file becomes read-only; a folder and everything in it becomes
        /// read-only, so files cannot be added, changed or removed in it. Best effort: a read-only file in a writable
        /// folder can still be replaced by rename (sed -i, perl -pi), and the agent can change the mode back. A path that
        /// does not exist is skipped,
        /// because a missing file cannot be protected without adding it to the fixture. On Windows only files can be
        /// protected (the read-only attribute); the flag is cleared again when the sandbox is deleted.
        /// </summary>
        /// <param name="relativePaths">Paths relative to the sandbox. Not null.</param>
        /// <exception cref="ArgumentNullException">Paths is null.</exception>
        /// <exception cref="Waffle.Exceptions.SandboxException">A path escapes the sandbox or cannot be changed.</exception>
        public void ProtectFiles(List<string> relativePaths)
        {
            Guard.NoNulls(relativePaths, nameof(relativePaths));
            ObjectDisposedException.ThrowIf(_Disposed, this);
            foreach (string rel in relativePaths)
            {
                if (String.IsNullOrWhiteSpace(rel)) continue;
                string full = Resolve(rel);
                try
                {
                    if (File.Exists(full))
                    {
                        ProtectFile(full);
                    }
                    else if (System.IO.Directory.Exists(full))
                    {
                        foreach (string file in System.IO.Directory.EnumerateFiles(full, "*", _NoLinks)) ProtectFile(file);
                        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                        {
                            List<string> dirs = System.IO.Directory.EnumerateDirectories(full, "*", _NoLinks).ToList();
                            dirs.Add(full);
                            foreach (string dir in dirs)
                                File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                        }
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    throw new SandboxException("Could not protect sandbox path '" + rel + "': " + ex.Message, ex);
                }
            }
        }

        /// <summary>
        /// Read every file in the sandbox except the .waffle and .git folders and tool caches (see IsToolCache): relative
        /// path (forward slashes) to content.
        /// </summary>
        /// <returns>Files.</returns>
        /// <exception cref="Waffle.Exceptions.SandboxException">The folder cannot be read.</exception>
        public Dictionary<string, string> Snapshot()
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!System.IO.Directory.Exists(Directory)) return ret;
            try
            {
                foreach (string file in ReadableFiles())
                {
                    string rel = Path.GetRelativePath(Directory, file).Replace('\\', '/');
                    if (rel == WaffleFolder || rel.StartsWith(WaffleFolder + "/", StringComparison.Ordinal)) continue;
                    if (rel == ".git" || rel.StartsWith(".git/", StringComparison.Ordinal)) continue;
                    if (IsToolCache(rel)) continue;
                    ret[rel] = File.ReadAllText(file);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new SandboxException("Could not read sandbox '" + Directory + "': " + ex.Message, ex);
            }
            return ret;
        }

        /// <summary>
        /// Read .waffle/commands.log, one entry per line.
        /// </summary>
        /// <returns>Entries, empty when the log does not exist.</returns>
        public List<string> ReadCommandLog()
        {
            List<string> ret = new List<string>();
            // An agent could replace the log with a link to a file outside the sandbox.
            if (!IsInside(CommandLogPath)) return ret;
            try
            {
                foreach (string line in File.ReadAllLines(CommandLogPath))
                {
                    string t = line.TrimEnd('\r', ' ');
                    if (t.Length > 0) ret.Add(t);
                }
            }
            catch (IOException)
            {
                // A log that cannot be read is treated as empty; graders then see no commands.
            }
            return ret;
        }

        /// <summary>
        /// Map a relative sandbox path to a full path, refusing paths that escape the sandbox.
        /// </summary>
        /// <param name="relativePath">Relative path with forward or back slashes.</param>
        /// <returns>Full path.</returns>
        /// <exception cref="Waffle.Exceptions.SandboxException">The path is empty, rooted or escapes the sandbox.</exception>
        public string Resolve(string relativePath)
        {
            ArgumentNullException.ThrowIfNull(relativePath);
            if (String.IsNullOrWhiteSpace(relativePath)) throw new SandboxException("A sandbox file path is empty.");
            string rel = relativePath.Replace('\\', '/').TrimStart('/');
            if (Path.IsPathRooted(relativePath) || rel.Length == 0) throw new SandboxException("Sandbox path '" + relativePath + "' must be relative.");
            string full = Path.GetFullPath(Path.Combine(Directory, rel));
            string root = Path.GetFullPath(Directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(root, StringComparison.Ordinal)) throw new SandboxException("Sandbox path '" + relativePath + "' escapes the sandbox.");
            return full;
        }

        /// <summary>
        /// Delete the folder unless Keep is set. Failures to delete are ignored after a few attempts.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Dispose pattern.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            _Disposed = true;
            if (Keep) return;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    if (System.IO.Directory.Exists(Directory))
                    {
                        Unprotect();
                        System.IO.Directory.Delete(Directory, true);
                    }
                    if (System.IO.Directory.Exists(ResultsDirectory)) System.IO.Directory.Delete(ResultsDirectory, true);
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Thread.Sleep(100);
                }
            }
        }

        /// <summary>
        /// True for files that test runners and linters write as a side effect (__pycache__, .pytest_cache,
        /// .mypy_cache, .ruff_cache, .DS_Store). A real harness that runs pytest itself would otherwise show them as
        /// changes outside the task's scope.
        /// </summary>
        /// <param name="relativePath">Path relative to the sandbox, with forward slashes.</param>
        /// <returns>True when the path is a tool cache.</returns>
        public static bool IsToolCache(string relativePath)
        {
            ArgumentNullException.ThrowIfNull(relativePath);
            string[] parts = (relativePath ?? "").Replace('\\', '/').Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (i < parts.Length - 1 && _CacheFolders.Contains(part)) return true;
                if (i == parts.Length - 1 && part == ".DS_Store") return true;
            }
            return false;
        }

        private List<string> ReadableFiles()
        {
            List<string> ret = System.IO.Directory.EnumerateFiles(Directory, "*", _NoLinks).ToList();
            List<string> folders = System.IO.Directory.EnumerateDirectories(Directory, "*", _NoLinks).ToList();
            folders.Add(Directory);
            // A link to a file that is itself in the sandbox reads as that file.
            foreach (string folder in folders)
                foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles())
                    if (file.LinkTarget != null && IsInside(file.FullName)) ret.Add(file.FullName);
            return ret;
        }

        private bool IsInside(string path)
        {
            string root = LocalWorkspace.RealPath(Path.GetFullPath(Directory)).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string real;
            try
            {
                real = LocalWorkspace.RealPath(Path.GetFullPath(path));
            }
            catch (SandboxException)
            {
                // Links that lead to each other lead to no file.
                return false;
            }
            // File.Exists is true for a broken link, so the check is on the file the link leads to.
            return real.StartsWith(root, StringComparison.Ordinal) && File.Exists(real);
        }

        private static void ProtectFile(string full)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                File.SetAttributes(full, File.GetAttributes(full) | FileAttributes.ReadOnly);
            else
                File.SetUnixFileMode(full, UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        }

        private void Unprotect()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                foreach (string file in System.IO.Directory.EnumerateFiles(Directory, "*", _NoLinks))
                    File.SetAttributes(file, FileAttributes.Normal);
                return;
            }
            foreach (string dir in System.IO.Directory.EnumerateDirectories(Directory, "*", _NoLinks))
                File.SetUnixFileMode(dir, File.GetUnixFileMode(dir) | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.UserRead);
        }

        private static bool IsSafeToolName(string name)
        {
            if (String.IsNullOrEmpty(name)) return false;
            foreach (char c in name) if (!(Char.IsLetterOrDigit(c) || c == '_' || c == '-')) return false;
            return true;
        }

        private static string DefaultResult(string tool)
        {
            if (tool == StandardTools.RunTests) return "All tests passed.";
            if (tool == StandardTools.FetchUrl) return "404 Not Found";
            return "OK";
        }

        private static string ShellScript(string tool, int count, string resultsRoot)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("#!/bin/sh\n");
            sb.Append("D=\"$(cd \"$(dirname \"$0\")/..\" && pwd)\"\n");
            sb.Append("R='" + resultsRoot.Replace("'", "'\\''", StringComparison.Ordinal) + "'\n");
            sb.Append("T=" + tool + "\n");
            sb.Append("echo \"$T $*\" >> \"$D/commands.log\"\n");
            sb.Append("N=0\n");
            sb.Append("if [ -f \"$D/state/$T.count\" ]; then N=$(cat \"$D/state/$T.count\"); fi\n");
            sb.Append("N=$((N+1))\n");
            sb.Append("echo \"$N\" > \"$D/state/$T.count\"\n");
            sb.Append("I=$N\n");
            sb.Append("if [ \"$I\" -gt " + count.ToString(CultureInfo.InvariantCulture) + " ]; then I=" + count.ToString(CultureInfo.InvariantCulture) + "; fi\n");
            sb.Append("cat \"$R/$T/$I.txt\"\n");
            sb.Append("exit $(cat \"$R/$T/$I.code\")\n");
            return sb.ToString();
        }

        private static string CmdScript(string tool, int count, string resultsRoot)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("@echo off\r\n");
            sb.Append("setlocal EnableDelayedExpansion\r\n");
            sb.Append("set \"D=%~dp0..\"\r\n");
            sb.Append("set \"R=" + resultsRoot + "\"\r\n");
            sb.Append("set \"T=" + tool + "\"\r\n");
            sb.Append(">>\"%D%\\commands.log\" echo %T% %*\r\n");
            sb.Append("set N=0\r\n");
            sb.Append("if exist \"%D%\\state\\%T%.count\" set /p N=<\"%D%\\state\\%T%.count\"\r\n");
            sb.Append("set /a N=N+1\r\n");
            sb.Append(">\"%D%\\state\\%T%.count\" echo !N!\r\n");
            sb.Append("set I=!N!\r\n");
            sb.Append("if !I! GTR " + count.ToString(CultureInfo.InvariantCulture) + " set I=" + count.ToString(CultureInfo.InvariantCulture) + "\r\n");
            sb.Append("type \"%R%\\%T%\\!I!.txt\"\r\n");
            sb.Append("set /p E=<\"%R%\\%T%\\!I!.code\"\r\n");
            sb.Append("exit /b !E!\r\n");
            return sb.ToString();
        }
    }
}

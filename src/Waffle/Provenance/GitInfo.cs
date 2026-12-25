namespace Waffle.Provenance
{
    using System;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Git commit and dirty state of a folder, read with the git executable. Thread safe (stateless).
    /// </summary>
    public class GitInfo
    {
        /// <summary>
        /// Short commit hash, or null when the folder is not in a repository or git is not available.
        /// </summary>
        public string? Commit { get; set; } = null;

        /// <summary>
        /// True when the working tree has changes, including untracked files.
        /// </summary>
        public bool Dirty { get; set; } = false;

        /// <summary>
        /// Read the git state of a folder.
        /// </summary>
        /// <param name="directory">Folder.</param>
        /// <param name="timeoutMs">Timeout per git call in milliseconds. Default 5000. Below zero waits as long as it takes.</param>
        /// <returns>Git info; Commit is null when unavailable.</returns>
        public static GitInfo Capture(string directory, int timeoutMs = 5000)
        {
            ArgumentNullException.ThrowIfNull(directory);
            if (timeoutMs < 0) timeoutMs = Timeout.Infinite;
            GitInfo info = new GitInfo();
            string? commit = Run(directory, timeoutMs, "rev-parse", "--short", "HEAD");
            if (String.IsNullOrWhiteSpace(commit)) return info;
            info.Commit = commit.Trim();
            string? status = Run(directory, timeoutMs, "status", "--porcelain", "--untracked-files=all");
            info.Dirty = !String.IsNullOrWhiteSpace(status);
            return info;
        }

        /// <summary>
        /// Describe the state as "commit" or "commit (dirty)", or "not a git repository".
        /// </summary>
        /// <returns>Description.</returns>
        public override string ToString()
        {
            if (Commit == null) return "not a git repository";
            return Dirty ? Commit + " (dirty)" : Commit;
        }

        private static string? Run(string directory, int timeoutMs, params string[] args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("git");
                psi.ArgumentList.Add("-C");
                psi.ArgumentList.Add(directory);
                foreach (string a in args) psi.ArgumentList.Add(a);
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process? p = Process.Start(psi))
                {
                    if (p == null) return null;
                    // Read both at once and wait with the limit, so that neither a full pipe nor a git that hangs blocks this.
                    Task<string> output = p.StandardOutput.ReadToEndAsync();
                    Task<string> error = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(true); } catch (InvalidOperationException) { }
                        return null;
                    }
                    Task.WaitAll(output, error);
                    return p.ExitCode == 0 ? output.Result : null;
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }
}

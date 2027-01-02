namespace Test.Shared.GeneratorsCoding
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;

    /// <summary>
    /// Starts the real language tools on files in a folder of their own.
    /// </summary>
    internal static class Runtimes
    {
        /// <summary>
        /// Name of the Python program on this system.
        /// </summary>
        internal static string Python
        {
            get { return OperatingSystem.IsWindows() ? "python" : "python3"; }
        }

        /// <summary>
        /// Whether a tool is installed.
        /// </summary>
        internal static bool Has(string tool, string argument)
        {
            try
            {
                using (Process? p = Process.Start(new ProcessStartInfo(tool, argument) { RedirectStandardOutput = true, RedirectStandardError = true }))
                {
                    return p != null && p.WaitForExit(20000) && p.ExitCode == 0;
                }
            }
            catch (Win32Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Writes the files, runs the tool among them, and returns what it printed. Fails when the tool fails.
        /// </summary>
        internal static async Task<string> RunAsync(string tool, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> files, CancellationToken token)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-run-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                foreach (KeyValuePair<string, string> f in files) await File.WriteAllTextAsync(Path.Combine(folder, f.Key), f.Value, token).ConfigureAwait(false);
                ProcessStartInfo start = new ProcessStartInfo(tool) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = folder };
                foreach (string a in arguments) start.ArgumentList.Add(a);
                using (Process p = Process.Start(start)!)
                {
                    Task<string> errors = p.StandardError.ReadToEndAsync(token);
                    string output = await p.StandardOutput.ReadToEndAsync(token).ConfigureAwait(false);
                    await p.WaitForExitAsync(token).ConfigureAwait(false);
                    string error = await errors.ConfigureAwait(false);
                    CoreAssert.Equal(0, p.ExitCode, tool + " ends well: " + output + error);
                    return output.Replace("\r\n", "\n", StringComparison.Ordinal);
                }
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}

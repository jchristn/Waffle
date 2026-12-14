namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Provenance;
    using Waffle.Reporting;

    /// <summary>
    /// Provenance cases.
    /// </summary>
    public static class ProvenanceTests
    {
        private const string _Suite = "Provenance";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Provenance", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "DirtyIncludesUntracked", "Dirty detection includes untracked files", ct =>
                {
                    if (!GitAvailable()) return Task.CompletedTask;
                    string dir = Path.Combine(Path.GetTempPath(), "waffle-git-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(dir);
                    try
                    {
                        Git(dir, "init", "-q");
                        Git(dir, "config", "user.email", "test@example.invalid");
                        Git(dir, "config", "user.name", "Waffle Test");
                        File.WriteAllText(Path.Combine(dir, "a.txt"), "a");
                        Git(dir, "add", "a.txt");
                        Git(dir, "commit", "-q", "-m", "init");
                        GitInfo clean = GitInfo.Capture(dir);
                        CoreAssert.True(clean.Commit != null && !clean.Dirty, "clean repository: " + clean);
                        File.WriteAllText(Path.Combine(dir, "untracked.txt"), "u");
                        GitInfo dirty = GitInfo.Capture(dir);
                        CoreAssert.True(dirty.Dirty, "untracked file must make the tree dirty");
                    }
                    finally
                    {
                        try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    }
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "NotARepository", "A folder outside git reports no commit", ct =>
                {
                    string dir = Path.Combine(Path.GetTempPath(), "waffle-nogit-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(dir);
                    try
                    {
                        GitInfo info = GitInfo.Capture(dir);
                        CoreAssert.True(info.Commit == null, "no commit outside a repository");
                    }
                    finally
                    {
                        Directory.Delete(dir, true);
                    }
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "ConfigurationHashSensitive", "Configuration hash changes with any setting and with suite content", ct =>
                {
                    EvaluationReport a = Sample();
                    string h = ConfigurationHash.Compute(a);
                    CoreAssert.Equal(h, ConfigurationHash.Compute(Sample()), "stable hash");
                    EvaluationReport b = Sample();
                    b.Settings.Trials = 4;
                    CoreAssert.True(ConfigurationHash.Compute(b) != h, "trials must change the hash");
                    EvaluationReport c = Sample();
                    c.Suites[0].Sha256 = "different";
                    CoreAssert.True(ConfigurationHash.Compute(c) != h, "suite content must change the hash");
                    EvaluationReport d = Sample();
                    d.Subject.Sampling.Temperature = 0.7;
                    CoreAssert.True(ConfigurationHash.Compute(d) != h, "temperature must change the hash");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "EnvironmentCaptured", "Machine, OS, CPU, runtime and version are captured", ct =>
                {
                    ProvenanceInfo p = EnvironmentCapture.Capture();
                    CoreAssert.True(p.Os.Length > 0 && p.Runtime.Length > 0 && p.Cpu.Length > 0, "environment fields");
                    ToolInfo t = EnvironmentCapture.Tool();
                    CoreAssert.True(t.Version.StartsWith("0.", StringComparison.Ordinal), "version " + t.Version);
                    return Task.CompletedTask;
                })
            });
        }

        private static EvaluationReport Sample()
        {
            EvaluationReport r = new EvaluationReport();
            r.Settings.Variants = 3;
            r.Settings.Trials = 3;
            r.Settings.Seed = 1234;
            r.Selection.Requested = "quick";
            r.Subject.Model = "m";
            r.Suites.Add(new SuiteInfo { Id = "output", Version = 1, Sha256 = "abc" });
            return r;
        }

        private static bool GitAvailable()
        {
            try
            {
                return Git(Path.GetTempPath(), "--version") == 0;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false;
            }
        }

        private static int Git(string dir, params string[] args)
        {
            ProcessStartInfo psi = new ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, WorkingDirectory = dir };
            foreach (string a in args) psi.ArgumentList.Add(a);
            using (Process p = Process.Start(psi)!)
            {
                p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                p.WaitForExit();
                return p.ExitCode;
            }
        }
    }
}

namespace Test.Shared.Subjects
{
    using System;
    using System.IO;
    using System.Linq;

    /// <summary>
    /// Locates the built Test.FakeHarness assembly by walking up from the test binary to the src folder.
    /// </summary>
    public static class FakeHarnessPaths
    {
        /// <summary>
        /// Full path of Test.FakeHarness.dll (newest build). WAFFLE_FAKE_HARNESS overrides the lookup; otherwise the
        /// folders above the test binary are searched for Test.FakeHarness or src/Test.FakeHarness.
        /// </summary>
        /// <returns>Path.</returns>
        /// <exception cref="InvalidOperationException">Not built.</exception>
        public static string Dll()
        {
            string? overridePath = Environment.GetEnvironmentVariable("WAFFLE_FAKE_HARNESS");
            if (!String.IsNullOrEmpty(overridePath) && File.Exists(overridePath)) return Path.GetFullPath(overridePath);
            DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string project = Path.Combine(dir.FullName, "Test.FakeHarness");
                if (!File.Exists(Path.Combine(project, "Test.FakeHarness.csproj"))) project = Path.Combine(dir.FullName, "src", "Test.FakeHarness");
                if (Directory.Exists(project) && File.Exists(Path.Combine(project, "Test.FakeHarness.csproj")))
                {
                    string bin = Path.Combine(project, "bin");
                    if (Directory.Exists(bin))
                    {
                        FileInfo? newest = new DirectoryInfo(bin).EnumerateFiles("Test.FakeHarness.dll", SearchOption.AllDirectories)
                            .Where(f => !f.FullName.Contains(Path.DirectorySeparatorChar + "ref" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                            .OrderByDescending(f => f.LastWriteTimeUtc)
                            .FirstOrDefault();
                        if (newest != null) return newest.FullName;
                    }
                    throw new InvalidOperationException("Test.FakeHarness is not built. Build src/Waffle.sln first.");
                }
                dir = dir.Parent;
            }
            throw new InvalidOperationException("Could not find the src/Test.FakeHarness folder above " + AppContext.BaseDirectory + ".");
        }
    }
}

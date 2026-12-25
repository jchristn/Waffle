namespace Waffle.Runner
{
    using System;
    using System.Reflection;
    using System.Runtime.InteropServices;

    /// <summary>
    /// What a runner tells the server about its computer. Thread safe.
    /// </summary>
    public static class RunnerPlatform
    {
        /// <summary>
        /// Waffle version without build metadata.
        /// </summary>
        public static string WaffleVersion { get; } = ReadVersion();

        /// <summary>
        /// Operating system.
        /// </summary>
        public static string OperatingSystem { get; } = Cut(RuntimeInformation.OSDescription, 256);

        /// <summary>
        /// Processor architecture.
        /// </summary>
        public static string Architecture { get; } = RuntimeInformation.OSArchitecture.ToString();

        private static string ReadVersion()
        {
            AssemblyInformationalVersionAttribute? a = typeof(WaffleEvaluator).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            string version = a == null ? "unknown" : a.InformationalVersion.Split('+')[0];
            return version.Length < 1 ? "unknown" : Cut(version, 64);
        }

        private static string Cut(string value, int max)
        {
            string text = String.IsNullOrWhiteSpace(value) ? "unknown" : value.Trim();
            return text.Length <= max ? text : text.Substring(0, max);
        }
    }
}

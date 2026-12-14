namespace Waffle.Provenance
{
    using System;
    using System.Globalization;
    using System.Reflection;
    using System.Runtime.InteropServices;
    using Waffle.Reporting;

    /// <summary>
    /// Captures the machine, runtime and Waffle build for a report. Thread safe (stateless).
    /// </summary>
    public static class EnvironmentCapture
    {
        /// <summary>
        /// Machine, OS, CPU and runtime.
        /// </summary>
        /// <returns>Provenance with CommandLine unset.</returns>
        public static ProvenanceInfo Capture()
        {
            ProvenanceInfo p = new ProvenanceInfo();
            p.Machine = Environment.MachineName;
            p.Os = RuntimeInformation.OSDescription;
            p.Cpu = RuntimeInformation.ProcessArchitecture.ToString() + ", " + Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture) + " cores";
            p.Runtime = RuntimeInformation.FrameworkDescription;
            return p;
        }

        /// <summary>
        /// Waffle version and commit from the assembly informational version ("0.1.0+abc1234").
        /// </summary>
        /// <returns>Tool info.</returns>
        public static ToolInfo Tool()
        {
            ToolInfo t = new ToolInfo();
            string info = typeof(EnvironmentCapture).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            int plus = info.IndexOf('+');
            t.Version = plus < 0 ? info : info.Substring(0, plus);
            if (plus >= 0)
            {
                string commit = info.Substring(plus + 1);
                t.Commit = commit.Length > 7 ? commit.Substring(0, 7) : commit;
            }
            return t;
        }
    }
}

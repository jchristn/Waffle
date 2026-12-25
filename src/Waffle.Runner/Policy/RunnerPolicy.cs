namespace Waffle.Runner.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Serialization;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// What this computer lets a server do. Stored in runner.json. It starts with API endpoints allowed and everything else
    /// denied. Only the owner changes it; no message can.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public class RunnerPolicy
    {
        private string _SchemaVersion = "1.0";
        private List<string> _Labels = new List<string>();
        private List<string> _Endpoints = new List<string> { "*" };
        private List<RunnerKeyRule> _Keys = new List<RunnerKeyRule>();
        private List<RunnerHarnessRule> _Harnesses = new List<RunnerHarnessRule>();
        private List<RunnerCommandRule> _Commands = new List<RunnerCommandRule>();
        private List<RunnerPackRule> _Packs = new List<RunnerPackRule>();
        private int _MaxRuns = 1;
        private int _MaxConcurrency = 4;
        private int _MaxRequests = 16;
        private int _MaxRunMinutes = 1440;
        private int _MaxAttempts = 10;
        private RunnerTelemetryLevelEnum _MaxTelemetryLevel = RunnerTelemetryLevelEnum.Full;
        private long _MaxSpoolBytes = 2147483648;

        /// <summary>
        /// Version of the file format. Always 1.0.
        /// </summary>
        public string SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = RunnerGuard.OneOf(value, "1.0"); }
        }

        /// <summary>
        /// Labels that a run can ask for.
        /// At most 64 of 1 to 64 characters.
        /// </summary>
        public List<string> Labels
        {
            get { return _Labels; }
            set { _Labels = RunnerGuard.Names(value, 64, 64); }
        }

        /// <summary>
        /// Host patterns of the API endpoints that are allowed, see RunnerHostPattern.
        /// Default: any host. An empty list allows none.
        /// </summary>
        public List<string> Endpoints
        {
            get { return _Endpoints; }
            set { _Endpoints = RunnerHostPattern.CheckAll(value); }
        }

        /// <summary>
        /// Keys that the server may refer to.
        /// Default none.
        /// </summary>
        public List<RunnerKeyRule> Keys
        {
            get { return _Keys; }
            set { _Keys = RunnerGuard.Items(value, 256); }
        }

        /// <summary>
        /// Harnesses that the server may use.
        /// Default none.
        /// </summary>
        public List<RunnerHarnessRule> Harnesses
        {
            get { return _Harnesses; }
            set { _Harnesses = RunnerGuard.Items(value, 64); }
        }

        /// <summary>
        /// Commands that the server may use by name.
        /// Default none.
        /// </summary>
        public List<RunnerCommandRule> Commands
        {
            get { return _Commands; }
            set { _Commands = RunnerGuard.Items(value, 256); }
        }

        /// <summary>
        /// Packs that the owner approved.
        /// Default none.
        /// </summary>
        public List<RunnerPackRule> Packs
        {
            get { return _Packs; }
            set { _Packs = RunnerGuard.Items(value, 256); }
        }

        /// <summary>
        /// Runs at a time.
        /// Default 1, minimum 1, maximum 64.
        /// </summary>
        public int MaxRuns
        {
            get { return _MaxRuns; }
            set { _MaxRuns = RunnerGuard.Range(value, 1, 64); }
        }

        /// <summary>
        /// Trials at a time in one run.
        /// Default 4, minimum 1, maximum 64.
        /// </summary>
        public int MaxConcurrency
        {
            get { return _MaxConcurrency; }
            set { _MaxConcurrency = RunnerGuard.Range(value, 1, 64); }
        }

        /// <summary>
        /// Model requests at a time over all runs.
        /// Default 16, minimum 1, maximum 1024.
        /// </summary>
        public int MaxRequests
        {
            get { return _MaxRequests; }
            set { _MaxRequests = RunnerGuard.Range(value, 1, 1024); }
        }

        /// <summary>
        /// Longest time for one attempt of a run.
        /// Default 1440 (a day), minimum 1, maximum 10080 (a week).
        /// </summary>
        public int MaxRunMinutes
        {
            get { return _MaxRunMinutes; }
            set { _MaxRunMinutes = RunnerGuard.Range(value, 1, 10080); }
        }

        /// <summary>
        /// How often an unfinished run is started again after the runner stopped.
        /// Default 10, minimum 1, maximum 1000.
        /// </summary>
        public int MaxAttempts
        {
            get { return _MaxAttempts; }
            set { _MaxAttempts = RunnerGuard.Range(value, 1, 1000); }
        }

        /// <summary>
        /// Highest telemetry level.
        /// Default Full.
        /// </summary>
        public RunnerTelemetryLevelEnum MaxTelemetryLevel
        {
            get { return _MaxTelemetryLevel; }
            set { _MaxTelemetryLevel = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Disk space for messages that the server has not acknowledged, over all runs.
        /// Default 2 GiB, minimum 16 MiB, maximum 1 TiB.
        /// </summary>
        public long MaxSpoolBytes
        {
            get { return _MaxSpoolBytes; }
            set { _MaxSpoolBytes = RunnerGuard.Range(value, 16777216, 1099511627776); }
        }

        /// <summary>
        /// Find an allowed harness. Names ignore case.
        /// </summary>
        /// <param name="name">Name, or null.</param>
        /// <returns>The rule, or null.</returns>
        public RunnerHarnessRule? FindHarness(string? name)
        {
            return Harnesses.FirstOrDefault(h => String.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Find a defined command. Names are exact.
        /// </summary>
        /// <param name="name">Name, or null.</param>
        /// <returns>The rule, or null.</returns>
        public RunnerCommandRule? FindCommand(string? name)
        {
            return Commands.FirstOrDefault(c => String.Equals(c.Name, name, StringComparison.Ordinal));
        }

        /// <summary>
        /// Find an approved pack by its content.
        /// </summary>
        /// <param name="sha256">Content hash, or null.</param>
        /// <returns>The rule, or null.</returns>
        public RunnerPackRule? FindPack(string? sha256)
        {
            return Packs.FirstOrDefault(p => String.Equals(p.Sha256, sha256, StringComparison.Ordinal));
        }

        /// <summary>
        /// Find a key rule. Names are exact.
        /// </summary>
        /// <param name="variable">Variable name, or null.</param>
        /// <returns>The rule, or null.</returns>
        public RunnerKeyRule? FindKey(string? variable)
        {
            return Keys.FirstOrDefault(k => String.Equals(k.Variable, variable, StringComparison.Ordinal));
        }
    }
}

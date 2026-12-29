namespace Waffle.Runner.Protocol
{
    using System.Collections.Generic;

    /// <summary>
    /// Capability flags in the handshake.
    /// </summary>
    public static class RunnerCapabilities
    {
        /// <summary>
        /// The runner evaluates API endpoints.
        /// </summary>
        public const string Api = "api";

        /// <summary>
        /// At least one harness is allowed.
        /// </summary>
        public const string Harness = "harness";

        /// <summary>
        /// At least one command is defined.
        /// </summary>
        public const string Command = "command";

        /// <summary>
        /// The runner runs approved task packs.
        /// </summary>
        public const string Packs = "packs";

        /// <summary>
        /// The runner takes performance measurements.
        /// </summary>
        public const string Performance = "performance";

        /// <summary>
        /// The runner applies run profiles.
        /// </summary>
        public const string Profiles = "profiles";

        /// <summary>
        /// The runner accepts suite files with an offer.
        /// </summary>
        public const string Suites = "suites";

        /// <summary>
        /// The runner grades judged checks.
        /// </summary>
        public const string Judge = "judge";

        /// <summary>
        /// After a restart the runner continues a run from its journal. Without it, the run starts over.
        /// </summary>
        public const string Resume = "resume";

        /// <summary>
        /// The runner knows own cases, changes of built-in tests, and suite files that are sent in parts ahead of an offer.
        /// </summary>
        public const string SuiteChanges = "suiteChanges";

        /// <summary>
        /// Every capability of this version.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            Api, Harness, Command, Packs, Performance, Profiles,
            Suites, Judge, Resume, SuiteChanges
        };
    }
}

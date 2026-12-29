namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Run to plan or start.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public class RunRequest
    {
        private string? _Name = null;
        private string? _SubjectId = null;
        private string? _JudgeId = null;
        private string? _ProfileId = null;
        private JsonElement? _Profile = null;
        private JsonElement? _Settings = null;
        private List<string>? _Selection = null;
        private List<string>? _Steps = null;
        private List<string>? _SuiteIds = null;
        private List<string>? _PackIds = null;
        private string? _Executor = null;
        private string? _RunnerId = null;
        private List<string>? _RunnerLabels = null;
        private Dictionary<string, string>? _Labels = null;
        private string? _IdempotencyKey = null;
        private FactoryTestsEnum? _FactoryTests = null;

        /// <summary>
        /// Display name. Default: made from the subject and selection.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// Subject. Required.
        /// </summary>
        public string? SubjectId
        {
            get { return _SubjectId; }
            set { _SubjectId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Judge.
        /// </summary>
        public string? JudgeId
        {
            get { return _JudgeId; }
            set { _JudgeId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Profile. Default: built-in limits and defaults only.
        /// </summary>
        public string? ProfileId
        {
            get { return _ProfileId; }
            set { _ProfileId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Run profile document, instead of <c>profileId</c>.
        /// </summary>
        public JsonElement? Profile
        {
            get { return _Profile; }
            set { _Profile = Require.Json(value); }
        }

        /// <summary>
        /// Explicit run settings, for example <c>{ "trials": 5, "limits": { "maxCostUsd": 2 } }</c>.
        /// A <c>telemetryLevel</c> above the setting <c>runs.telemetryLevel</c> is refused with <c>validationFailed</c>.
        /// </summary>
        public JsonElement? Settings
        {
            get { return _Settings; }
            set { _Settings = Require.Json(value); }
        }

        /// <summary>
        /// Steps to run: <c>behavior</c>, <c>performance</c> and <c>packs</c>, one or more of them. Default: the cases, and the
        /// performance step when the profile turns it on. Task packs run whenever <c>packIds</c> names some, so
        /// <c>["packs"]</c> runs nothing else.
        /// </summary>
        public List<string>? Steps
        {
            get { return _Steps; }
            set { _Steps = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Dimensions, groups or templates. Default: the profile's selection, otherwise <c>quick</c>, as in <c>waffle run</c>. <c>all</c>
        /// runs every dimension. An empty list is refused.
        /// </summary>
        public List<string>? Selection
        {
            get { return _Selection; }
            set { _Selection = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Stored suites to load beside the built-in ones, at most 32.
        /// </summary>
        public List<string>? SuiteIds
        {
            get { return _SuiteIds; }
            set { _SuiteIds = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Packs to run, at most 32. They need a runner.
        /// </summary>
        public List<string>? PackIds
        {
            get { return _PackIds; }
            set { _PackIds = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// <c>automatic</c> (default), <c>server</c> or <c>runner</c>.
        /// </summary>
        public string? Executor
        {
            get { return _Executor; }
            set { _Executor = Require.MaxLength(value, 16); }
        }

        /// <summary>
        /// Runner to use.
        /// </summary>
        public string? RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Labels a runner must have, at most 32.
        /// </summary>
        public List<string>? RunnerLabels
        {
            get { return _RunnerLabels; }
            set { _RunnerLabels = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Free labels, at most 32.
        /// </summary>
        public Dictionary<string, string>? Labels
        {
            get { return _Labels; }
            set { _Labels = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Up to 128 characters. Repeating a request with the same key returns the first run. The <c>Idempotency-Key</c> header does the same.
        /// </summary>
        public string? IdempotencyKey
        {
            get { return _IdempotencyKey; }
            set { _IdempotencyKey = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Version of the tests that ship with Waffle. Default <c>changed</c> when the tenant has changes, otherwise <c>original</c>. A stored request always names it.
        /// </summary>
        public FactoryTestsEnum? FactoryTests
        {
            get { return _FactoryTests; }
            set { _FactoryTests = Require.Defined(value); }
        }
    }
}

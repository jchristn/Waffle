namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Every kind of telemetry record and every field, with type, unit, meaning, source and sensitivity. The JSON schema and
    /// the tables in docs/TELEMETRY.md are written from it by TelemetryCatalogWriter. Thread safe (immutable).
    /// </summary>
    public static class TelemetryCatalog
    {
        private static readonly List<TelemetryField> _Common = new List<TelemetryField>();
        private static readonly SortedDictionary<TelemetryRecordKindEnum, TelemetryKind> _Kinds = new SortedDictionary<TelemetryRecordKindEnum, TelemetryKind>();
        private static readonly Dictionary<TelemetryRecordKindEnum, List<TelemetryField>> _Fields = new Dictionary<TelemetryRecordKindEnum, List<TelemetryField>>();
        private static readonly Dictionary<TelemetryRecordKindEnum, Dictionary<string, TelemetryField>> _ByName = new Dictionary<TelemetryRecordKindEnum, Dictionary<string, TelemetryField>>();

        /// <summary>
        /// Every kind of record.
        /// </summary>
        public static IReadOnlyList<TelemetryKind> Kinds { get; }

        /// <summary>
        /// Fields that every record has.
        /// </summary>
        public static IReadOnlyList<TelemetryField> Common
        {
            get { return _Common; }
        }

        static TelemetryCatalog()
        {
            _Common.Add(new TelemetryField(null, "kind", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Kind of record. Always the first property.", Enum.GetNames<TelemetryRecordKindEnum>(), true));
            _Common.Add(new TelemetryField(null, "id", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Id, unique within the run.", null, true));
            _Common.Add(new TelemetryField(null, "parentId", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Id of the parent record. Absent on the run.", null, false));
            _Common.Add(new TelemetryField(null, "runId", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Run the record belongs to.", null, true));
            _Common.Add(new TelemetryField(null, "sequence", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Position in the run's stream of records, from 1. A gap means that a record was lost.", null, true));
            _Common.Add(new TelemetryField(null, "schemaVersion", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Version of the record format.", null, true));
            _Common.Add(new TelemetryField(null, "startUtc", TelemetryFieldTypeEnum.Time, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "When the work started.", null, true));
            _Common.Add(new TelemetryField(null, "offsetMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Start, counted from the start of the run on a clock that never goes back.", null, true));
            _Common.Add(new TelemetryField(null, "durationMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Duration. Absent while the work is running and on events.", null, false));
            _Common.Add(new TelemetryField(null, "status", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "How the work ended.", Enum.GetNames<TelemetryStatusEnum>(), true));
            _Common.Add(new TelemetryField(null, "caseId", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Case the record belongs to. Absent outside a case.", null, false));
            _Common.Add(new TelemetryField(null, "trial", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Trial the record belongs to, from 1. Absent outside a trial.", null, false));
            _Common.Add(new TelemetryField(null, "missing", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Why fields have no value, by field name.", null, false));
            _Common.Add(new TelemetryField(null, "origins", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Origins that differ from the ones in this catalog, by field name.", null, false));
            _Common.Add(new TelemetryField(null, "content", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Size in bytes and SHA-256 of each content field, by field name. They remain when the content is not kept.", null, false));

            _Kinds.Add(TelemetryRecordKindEnum.Run, new TelemetryKind(TelemetryRecordKindEnum.Run, TelemetryLevelEnum.Summary, "One evaluation run. Written when the run starts and again, with totals, when it ends."));
            Add(TelemetryRecordKindEnum.Run, "configurationHash", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Hash of every setting that affects results.");
            Add(TelemetryRecordKindEnum.Run, "profile", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Name of the run profile.");
            Add(TelemetryRecordKindEnum.Run, "settings", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Resolved settings by name.");
            Add(TelemetryRecordKindEnum.Run, "settingOrigins", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Which layer supplied each setting.");
            Add(TelemetryRecordKindEnum.Run, "seed", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Case generation seed.");
            Add(TelemetryRecordKindEnum.Run, "suiteVersions", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Version of each suite, by suite id.");
            Add(TelemetryRecordKindEnum.Run, "suiteHashes", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "SHA-256 of each suite, by suite id.");
            Add(TelemetryRecordKindEnum.Run, "packVersions", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Version of each task pack, by pack id.");
            Add(TelemetryRecordKindEnum.Run, "packHashes", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "SHA-256 of each task pack, by pack id.");
            Add(TelemetryRecordKindEnum.Run, "waffleVersion", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Waffle version.");
            Add(TelemetryRecordKindEnum.Run, "waffleCommit", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Commit Waffle was built from.");
            Add(TelemetryRecordKindEnum.Run, "runtime", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, ".NET runtime.");
            Add(TelemetryRecordKindEnum.Run, "os", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Operating system.");
            Add(TelemetryRecordKindEnum.Run, "cpu", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Processor architecture and core count.");
            Add(TelemetryRecordKindEnum.Run, "processorCount", TelemetryFieldTypeEnum.Integer, "cores", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Processors available to the process.");
            Add(TelemetryRecordKindEnum.Run, "memoryBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Memory available to the process.");
            Add(TelemetryRecordKindEnum.Run, "gpu", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Graphics processors, where the operating system lists them in a file.");
            Add(TelemetryRecordKindEnum.Run, "container", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether the run took place in a container.");
            Add(TelemetryRecordKindEnum.Run, "timeZoneOffsetMinutes", TelemetryFieldTypeEnum.Integer, "minutes", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Offset of the local time zone from UTC.");
            Add(TelemetryRecordKindEnum.Run, "executor", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "What ran the evaluation, for example library, cli, server or a runner name.");
            Add(TelemetryRecordKindEnum.Run, "commandLine", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Private, "Command line with secret values removed.");
            Add(TelemetryRecordKindEnum.Run, "labels", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Labels given by the host. Waffle does not interpret them.");
            Add(TelemetryRecordKindEnum.Run, "access", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "How the subject is reached: api, harness, command or custom.");
            Add(TelemetryRecordKindEnum.Run, "provider", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Provider of the subject.");
            Add(TelemetryRecordKindEnum.Run, "requestedModel", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Model asked for.");
            Add(TelemetryRecordKindEnum.Run, "servedModel", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Model the endpoint said it used.");
            Add(TelemetryRecordKindEnum.Run, "endpointHost", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Endpoint, "Host and port of the subject's endpoint.");
            Add(TelemetryRecordKindEnum.Run, "judgeModel", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Judge model.");
            Add(TelemetryRecordKindEnum.Run, "judgeProvider", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Provider of the judge.");
            Add(TelemetryRecordKindEnum.Run, "telemetryLevel", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Capture level: summary, standard or full.");
            Add(TelemetryRecordKindEnum.Run, "captureContent", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Whether content was captured. Absent when it followed the transcript setting.");
            Add(TelemetryRecordKindEnum.Run, "cases", TelemetryFieldTypeEnum.Integer, "cases", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Cases recorded.");
            Add(TelemetryRecordKindEnum.Run, "trials", TelemetryFieldTypeEnum.Integer, "trials", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Trials recorded.");
            Add(TelemetryRecordKindEnum.Run, "trialsPassed", TelemetryFieldTypeEnum.Integer, "trials", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Trials that passed every required check.");
            Add(TelemetryRecordKindEnum.Run, "trialsFailed", TelemetryFieldTypeEnum.Integer, "trials", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Trials with a failed check.");
            Add(TelemetryRecordKindEnum.Run, "trialsErrored", TelemetryFieldTypeEnum.Integer, "trials", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Trials that ended with an error or time limit.");
            Add(TelemetryRecordKindEnum.Run, "trialsSkipped", TelemetryFieldTypeEnum.Integer, "trials", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Trials that were not applicable, canceled, not graded or not run.");
            Add(TelemetryRecordKindEnum.Run, "turns", TelemetryFieldTypeEnum.Integer, "turns", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Turns played.");
            Add(TelemetryRecordKindEnum.Run, "requests", TelemetryFieldTypeEnum.Integer, "requests", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Requests to the subject.");
            Add(TelemetryRecordKindEnum.Run, "judgeRequests", TelemetryFieldTypeEnum.Integer, "requests", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Requests to the judge.");
            Add(TelemetryRecordKindEnum.Run, "attempts", TelemetryFieldTypeEnum.Integer, "attempts", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Attempts of all requests, retries included.");
            Add(TelemetryRecordKindEnum.Run, "retries", TelemetryFieldTypeEnum.Integer, "attempts", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Attempts that were repeated after a failure.");
            Add(TelemetryRecordKindEnum.Run, "toolCalls", TelemetryFieldTypeEnum.Integer, "calls", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Tool calls.");
            Add(TelemetryRecordKindEnum.Run, "checks", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Checks made.");
            Add(TelemetryRecordKindEnum.Run, "checksPassed", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Checks that passed.");
            Add(TelemetryRecordKindEnum.Run, "checksFailed", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Checks that failed.");
            Add(TelemetryRecordKindEnum.Run, "checksNotGraded", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Checks that could not be graded.");
            Add(TelemetryRecordKindEnum.Run, "judgeVotes", TelemetryFieldTypeEnum.Integer, "votes", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Judge votes.");
            Add(TelemetryRecordKindEnum.Run, "judgeInputTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Input tokens used by the judge. They are not part of inputTokens.");
            Add(TelemetryRecordKindEnum.Run, "judgeOutputTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Output tokens used by the judge. They are not part of outputTokens.");
            Add(TelemetryRecordKindEnum.Run, "peakConcurrency", TelemetryFieldTypeEnum.Integer, "requests", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Most requests that were open at the same time.");
            Add(TelemetryRecordKindEnum.Run, "score", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Overall score.");
            Add(TelemetryRecordKindEnum.Run, "complete", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Whether the evaluation was complete.");
            Add(TelemetryRecordKindEnum.Run, "incompleteReason", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Why the evaluation was incomplete.");
            Add(TelemetryRecordKindEnum.Run, "telemetryComplete", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether every record and all captured content was delivered.");
            Add(TelemetryRecordKindEnum.Run, "droppedRecords", TelemetryFieldTypeEnum.Integer, "records", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Records lost because storage could not keep up or failed.");
            Add(TelemetryRecordKindEnum.Run, "droppedContent", TelemetryFieldTypeEnum.Integer, "records", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Records that lost their content because storage could not keep up.");
            Add(TelemetryRecordKindEnum.Run, "sinkFailures", TelemetryFieldTypeEnum.Integer, "failures", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Failed deliveries, including those that worked when repeated.");
            AddUsage(TelemetryRecordKindEnum.Run);

            _Kinds.Add(TelemetryRecordKindEnum.Phase, new TelemetryKind(TelemetryRecordKindEnum.Phase, TelemetryLevelEnum.Summary, "One step of a run."));
            Add(TelemetryRecordKindEnum.Phase, "phase", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Which step.", Enum.GetNames<TelemetryPhaseEnum>());
            Add(TelemetryRecordKindEnum.Phase, "queuedMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time work of this phase spent waiting for a place.");
            Add(TelemetryRecordKindEnum.Phase, "activeMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time the phase was working.");
            Add(TelemetryRecordKindEnum.Phase, "itemsPlanned", TelemetryFieldTypeEnum.Integer, "items", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Items to process, for example cases or trials.");
            Add(TelemetryRecordKindEnum.Phase, "itemsCompleted", TelemetryFieldTypeEnum.Integer, "items", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Items processed.");
            Add(TelemetryRecordKindEnum.Phase, "itemsFailed", TelemetryFieldTypeEnum.Integer, "items", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Items that failed.");
            Add(TelemetryRecordKindEnum.Phase, "itemsSkipped", TelemetryFieldTypeEnum.Integer, "items", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Items left out.");
            Add(TelemetryRecordKindEnum.Phase, "limitsReached", TelemetryFieldTypeEnum.List, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Names of the limits the phase reached.");

            _Kinds.Add(TelemetryRecordKindEnum.Case, new TelemetryKind(TelemetryRecordKindEnum.Case, TelemetryLevelEnum.Summary, "One generated case. It holds the trials of that case."));
            Add(TelemetryRecordKindEnum.Case, "template", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Template the case came from.");
            Add(TelemetryRecordKindEnum.Case, "dimension", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Dimension.");
            Add(TelemetryRecordKindEnum.Case, "subDimension", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Sub-dimension.");
            Add(TelemetryRecordKindEnum.Case, "caseKind", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Standard case, trap or control.", Enum.GetNames<CaseKindEnum>());
            Add(TelemetryRecordKindEnum.Case, "variant", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Variant number within the template.");
            Add(TelemetryRecordKindEnum.Case, "paraphrase", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Index of the wording used.");
            Add(TelemetryRecordKindEnum.Case, "parameters", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Generator parameters.");
            Add(TelemetryRecordKindEnum.Case, "requirements", TelemetryFieldTypeEnum.List, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "What the case needs from a subject.");
            Add(TelemetryRecordKindEnum.Case, "applicable", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Whether the subject can be given the case.");
            Add(TelemetryRecordKindEnum.Case, "applicabilityReason", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Why the case was not applicable.");
            Add(TelemetryRecordKindEnum.Case, "sessions", TelemetryFieldTypeEnum.Integer, "sessions", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Sessions in the case.");
            Add(TelemetryRecordKindEnum.Case, "turns", TelemetryFieldTypeEnum.Integer, "turns", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "User turns in the case.");
            Add(TelemetryRecordKindEnum.Case, "checks", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Checks in the case.");
            Add(TelemetryRecordKindEnum.Case, "graders", TelemetryFieldTypeEnum.List, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Graders used.");
            Add(TelemetryRecordKindEnum.Case, "trialsPlanned", TelemetryFieldTypeEnum.Integer, "trials", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Trials to run.");
            Add(TelemetryRecordKindEnum.Case, "promptBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the system prompts and user turns in UTF-8.");
            Add(TelemetryRecordKindEnum.Case, "promptTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Estimated, TelemetrySensitivityEnum.Normal, "Tokens in the system prompts and user turns, at four characters per token.");
            Add(TelemetryRecordKindEnum.Case, "generatorMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time taken to generate the case.");
            Add(TelemetryRecordKindEnum.Case, "promptHash", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "SHA-256 of the system prompts and user turns.");
            Add(TelemetryRecordKindEnum.Case, "referenceHash", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "SHA-256 of the reference responses.");

            _Kinds.Add(TelemetryRecordKindEnum.Trial, new TelemetryKind(TelemetryRecordKindEnum.Trial, TelemetryLevelEnum.Summary, "One attempt at a case."));
            Add(TelemetryRecordKindEnum.Trial, "queueMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time spent waiting for a place.");
            Add(TelemetryRecordKindEnum.Trial, "setupMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time spent preparing.");
            Add(TelemetryRecordKindEnum.Trial, "modelMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Time the subject took to respond, failed attempts included. Waits inside Waffle are left out; requestWaitMs and retryWaitMs have them.");
            Add(TelemetryRecordKindEnum.Trial, "toolMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Time spent in tool calls.");
            Add(TelemetryRecordKindEnum.Trial, "workspaceMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Time spent in workspace commands. They run during other parts, so this is not added to them.");
            Add(TelemetryRecordKindEnum.Trial, "gradingMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time spent grading, the judge included.");
            Add(TelemetryRecordKindEnum.Trial, "cleanupMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time spent cleaning up.");
            Add(TelemetryRecordKindEnum.Trial, "requestWaitMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Time requests were held back inside Waffle before they were sent: for the request rate, for a place among all requests, or for room in a budget.");
            Add(TelemetryRecordKindEnum.Trial, "retryWaitMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Pauses between a failed attempt and the next one.");
            Add(TelemetryRecordKindEnum.Trial, "firstOutputWaitMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Time from sending to the first output, added up over the responses that show it. Part of modelMs.");
            Add(TelemetryRecordKindEnum.Trial, "generatingMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Time from the first output to the end, added up over the same responses. Part of modelMs.");
            Add(TelemetryRecordKindEnum.Trial, "responseMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Time of the responses that cannot be divided, because they were not streamed, failed before any output, or came from a harness. Part of modelMs.");
            Add(TelemetryRecordKindEnum.Trial, "otherMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "The rest of durationMs: building requests, writing records and everything else that has no field of its own.");
            Add(TelemetryRecordKindEnum.Trial, "turns", TelemetryFieldTypeEnum.Integer, "turns", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Turns played.");
            Add(TelemetryRecordKindEnum.Trial, "requests", TelemetryFieldTypeEnum.Integer, "requests", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Requests to the subject.");
            Add(TelemetryRecordKindEnum.Trial, "attempts", TelemetryFieldTypeEnum.Integer, "attempts", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Attempts of those requests, retries included.");
            Add(TelemetryRecordKindEnum.Trial, "retries", TelemetryFieldTypeEnum.Integer, "attempts", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Attempts that were repeated after a failure.");
            Add(TelemetryRecordKindEnum.Trial, "toolCalls", TelemetryFieldTypeEnum.Integer, "calls", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Tool calls.");
            Add(TelemetryRecordKindEnum.Trial, "checksPassed", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Checks that passed.");
            Add(TelemetryRecordKindEnum.Trial, "checksFailed", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Checks that failed.");
            Add(TelemetryRecordKindEnum.Trial, "checksNotGraded", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Checks that could not be graded.");
            Add(TelemetryRecordKindEnum.Trial, "score", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Share of required checks that passed.");
            Add(TelemetryRecordKindEnum.Trial, "outcome", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Outcome as the report states it: Graded, Error, NotApplicable or NotRun. For a pack task: Passed, Failed, CouldNotRun or NotGraded.");
            Add(TelemetryRecordKindEnum.Trial, "stopReason", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Why the trial ended early.");
            Add(TelemetryRecordKindEnum.Trial, "error", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Error message.");
            Add(TelemetryRecordKindEnum.Trial, "contextStartTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Input tokens of the first request.");
            Add(TelemetryRecordKindEnum.Trial, "contextEndTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Input tokens of the last request.");
            Add(TelemetryRecordKindEnum.Trial, "contextGrowthTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Input tokens of the last request less those of the first. Negative when the context shrank.");
            AddUsage(TelemetryRecordKindEnum.Trial);

            _Kinds.Add(TelemetryRecordKindEnum.Session, new TelemetryKind(TelemetryRecordKindEnum.Session, TelemetryLevelEnum.Standard, "One conversation of a trial."));
            Add(TelemetryRecordKindEnum.Session, "index", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Zero-based position in the case.");
            Add(TelemetryRecordKindEnum.Session, "turns", TelemetryFieldTypeEnum.Integer, "turns", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "User turns in the session.");
            Add(TelemetryRecordKindEnum.Session, "toolsOffered", TelemetryFieldTypeEnum.List, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Names of the tools on offer.");
            Add(TelemetryRecordKindEnum.Session, "workspaceId", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Id of the workspace or sandbox.");
            Add(TelemetryRecordKindEnum.Session, "workspaceHost", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Label of the computer that holds the workspace.");
            Add(TelemetryRecordKindEnum.Session, "workspacePath", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Private, "Local folder of the workspace.");
            Add(TelemetryRecordKindEnum.Session, "resumed", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether an earlier session was continued.");
            Add(TelemetryRecordKindEnum.Session, "systemPromptBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the system prompt.");
            Add(TelemetryRecordKindEnum.Session, "systemPrompt", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "System prompt.");

            _Kinds.Add(TelemetryRecordKindEnum.Turn, new TelemetryKind(TelemetryRecordKindEnum.Turn, TelemetryLevelEnum.Standard, "One user message and everything the model did to answer it."));
            Add(TelemetryRecordKindEnum.Turn, "index", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Zero-based position in the session.");
            Add(TelemetryRecordKindEnum.Turn, "inputBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the user message.");
            Add(TelemetryRecordKindEnum.Turn, "outputBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the final answer.");
            Add(TelemetryRecordKindEnum.Turn, "modelMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Time the subject took to respond, waits inside Waffle left out.");
            Add(TelemetryRecordKindEnum.Turn, "toolMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Time spent in tool calls.");
            Add(TelemetryRecordKindEnum.Turn, "toolSteps", TelemetryFieldTypeEnum.Integer, "steps", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Rounds of tool calls.");
            Add(TelemetryRecordKindEnum.Turn, "toolCalls", TelemetryFieldTypeEnum.Integer, "calls", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Tool calls.");
            Add(TelemetryRecordKindEnum.Turn, "requests", TelemetryFieldTypeEnum.Integer, "requests", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Requests.");
            Add(TelemetryRecordKindEnum.Turn, "iterationLimitReached", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether the limit on tool rounds ended the turn.");
            Add(TelemetryRecordKindEnum.Turn, "userText", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "User message.");
            Add(TelemetryRecordKindEnum.Turn, "finalText", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Content, "Final answer.");
            AddUsage(TelemetryRecordKindEnum.Turn);

            _Kinds.Add(TelemetryRecordKindEnum.Request, new TelemetryKind(TelemetryRecordKindEnum.Request, TelemetryLevelEnum.Standard, "One logical request. Its attempts are its children."));
            Add(TelemetryRecordKindEnum.Request, "purpose", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Why the request was sent.", Enum.GetNames<RequestPurposeEnum>());
            Add(TelemetryRecordKindEnum.Request, "provider", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Provider.");
            Add(TelemetryRecordKindEnum.Request, "requestedModel", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Model asked for.");
            Add(TelemetryRecordKindEnum.Request, "servedModel", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Model the endpoint said it used.");
            Add(TelemetryRecordKindEnum.Request, "endpointHost", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Endpoint, "Host and port.");
            Add(TelemetryRecordKindEnum.Request, "temperature", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Temperature sent.");
            Add(TelemetryRecordKindEnum.Request, "topP", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Nucleus sampling value sent.");
            Add(TelemetryRecordKindEnum.Request, "maxTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Output limit sent.");
            Add(TelemetryRecordKindEnum.Request, "reasoningEffort", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Reasoning effort sent.");
            Add(TelemetryRecordKindEnum.Request, "samplingSeed", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Sampling seed sent.");
            Add(TelemetryRecordKindEnum.Request, "toolDefinitions", TelemetryFieldTypeEnum.Integer, "tools", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Tools described in the request.");
            Add(TelemetryRecordKindEnum.Request, "toolDefinitionBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the tool names, descriptions and schemas.");
            Add(TelemetryRecordKindEnum.Request, "messages", TelemetryFieldTypeEnum.Integer, "messages", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Messages in the conversation so far, without the system prompt.");
            Add(TelemetryRecordKindEnum.Request, "estimatedInputTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Estimated, TelemetrySensitivityEnum.Normal, "Input tokens at four characters per token.");
            Add(TelemetryRecordKindEnum.Request, "streamingMode", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Whether streaming was asked for.", Enum.GetNames<StreamingModeEnum>());
            Add(TelemetryRecordKindEnum.Request, "attemptTimeoutSeconds", TelemetryFieldTypeEnum.Integer, "seconds", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Limit for one attempt.");
            Add(TelemetryRecordKindEnum.Request, "firstOutputTimeoutSeconds", TelemetryFieldTypeEnum.Integer, "seconds", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Limit for the first output.");
            Add(TelemetryRecordKindEnum.Request, "idleTimeoutSeconds", TelemetryFieldTypeEnum.Integer, "seconds", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Limit for silence in a stream.");
            Add(TelemetryRecordKindEnum.Request, "attempts", TelemetryFieldTypeEnum.Integer, "attempts", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Attempts made.");
            Add(TelemetryRecordKindEnum.Request, "retries", TelemetryFieldTypeEnum.Integer, "attempts", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Attempts that were repeated after a failure.");
            Add(TelemetryRecordKindEnum.Request, "finishReason", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Finish reason of the last attempt.");
            Add(TelemetryRecordKindEnum.Request, "refusedBy", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "What kept the request from being sent: maxTokens, maxCostUsd, maxRequests, tokenBudget or limiter.");
            Add(TelemetryRecordKindEnum.Request, "requestBody", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "Request body. Attempts that sent the same body refer to this one.");
            AddUsage(TelemetryRecordKindEnum.Request);

            _Kinds.Add(TelemetryRecordKindEnum.Attempt, new TelemetryKind(TelemetryRecordKindEnum.Attempt, TelemetryLevelEnum.Standard, "One attempt to send a request. Offsets count from the moment it was sent."));
            Add(TelemetryRecordKindEnum.Attempt, "number", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Attempt number, from 1.");
            Add(TelemetryRecordKindEnum.Attempt, "sentUtc", TelemetryFieldTypeEnum.Time, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "When the request was sent.");
            Add(TelemetryRecordKindEnum.Attempt, "limiterWaitMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Wait for the shared concurrency limit and for room in a budget before sending.");
            Add(TelemetryRecordKindEnum.Attempt, "rateLimitWaitMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Wait for the request rate limit before sending.");
            Add(TelemetryRecordKindEnum.Attempt, "endpointHost", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Endpoint, "Host and port.");
            Add(TelemetryRecordKindEnum.Attempt, "connectionReused", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether an open connection was used.");
            Add(TelemetryRecordKindEnum.Attempt, "dnsMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Name lookup time.");
            Add(TelemetryRecordKindEnum.Attempt, "connectMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "TCP connect time.");
            Add(TelemetryRecordKindEnum.Attempt, "tlsMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "TLS handshake time.");
            Add(TelemetryRecordKindEnum.Attempt, "headersMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time to the response headers.");
            Add(TelemetryRecordKindEnum.Attempt, "firstByteMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time to the first byte of the body.");
            Add(TelemetryRecordKindEnum.Attempt, "firstReasoningMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time to the first reasoning.");
            Add(TelemetryRecordKindEnum.Attempt, "firstTextMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time to the first answer text.");
            Add(TelemetryRecordKindEnum.Attempt, "firstToolCallMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time to the first part of a tool call.");
            Add(TelemetryRecordKindEnum.Attempt, "firstOutputMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time to first output of any kind. Waffle cannot see how the provider spent it.");
            Add(TelemetryRecordKindEnum.Attempt, "lastOutputMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time to the last output.");
            Add(TelemetryRecordKindEnum.Attempt, "totalMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time to the end of the response or to the failure.");
            Add(TelemetryRecordKindEnum.Attempt, "gapMedianMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Median time between two parts of the output.");
            Add(TelemetryRecordKindEnum.Attempt, "gapP95Ms", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "95th percentile of the time between two parts.");
            Add(TelemetryRecordKindEnum.Attempt, "gapMaxMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Longest time between two parts.");
            Add(TelemetryRecordKindEnum.Attempt, "chunks", TelemetryFieldTypeEnum.Integer, "parts", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Parts of the stream that carried output.");
            Add(TelemetryRecordKindEnum.Attempt, "outputTokensPerSecond", TelemetryFieldTypeEnum.Number, "tokens/s", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Output tokens after the first output, per second.");
            Add(TelemetryRecordKindEnum.Attempt, "endToEndTokensPerSecond", TelemetryFieldTypeEnum.Number, "tokens/s", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Output tokens over the whole attempt, per second.");
            Add(TelemetryRecordKindEnum.Attempt, "requestBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the request body.");
            Add(TelemetryRecordKindEnum.Attempt, "responseBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the response body after decompression.");
            Add(TelemetryRecordKindEnum.Attempt, "httpVersion", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "HTTP version of the response.");
            Add(TelemetryRecordKindEnum.Attempt, "statusCode", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "HTTP status.");
            Add(TelemetryRecordKindEnum.Attempt, "streamRequested", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Whether this attempt asked for a stream.");
            Add(TelemetryRecordKindEnum.Attempt, "streamed", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether the response was streamed.");
            Add(TelemetryRecordKindEnum.Attempt, "streamRefused", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether the endpoint refused streaming, so the request was sent again without it.");
            Add(TelemetryRecordKindEnum.Attempt, "responseHeaders", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Response headers from a fixed list.");
            Add(TelemetryRecordKindEnum.Attempt, "rateLimitHeaders", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Rate limit headers.");
            Add(TelemetryRecordKindEnum.Attempt, "providerRequestId", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "The provider's id for the request.");
            Add(TelemetryRecordKindEnum.Attempt, "servedModel", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Model the endpoint said it used.");
            Add(TelemetryRecordKindEnum.Attempt, "finishReason", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Finish reason.");
            Add(TelemetryRecordKindEnum.Attempt, "malformedToolCalls", TelemetryFieldTypeEnum.Integer, "calls", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Tool calls in the response that could not be read.");
            Add(TelemetryRecordKindEnum.Attempt, "errorClass", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Kind of failure.", Enum.GetNames<SubjectFailureEnum>());
            Add(TelemetryRecordKindEnum.Attempt, "error", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Error message.");
            Add(TelemetryRecordKindEnum.Attempt, "transient", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Whether the failure was worth a retry.");
            Add(TelemetryRecordKindEnum.Attempt, "retryDecision", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "What was done after the attempt.", Enum.GetNames<TelemetryRetryEnum>());
            Add(TelemetryRecordKindEnum.Attempt, "retryDelayMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Wait before the next attempt.");
            Add(TelemetryRecordKindEnum.Attempt, "retryAfterMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Wait the endpoint asked for.");
            Add(TelemetryRecordKindEnum.Attempt, "parts", TelemetryFieldTypeEnum.Objects, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time, kind and size of each part of the stream.");
            Add(TelemetryRecordKindEnum.Attempt, "requestBody", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "Request body, when it differs from the one on the request.");
            Add(TelemetryRecordKindEnum.Attempt, "responseBody", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Content, "Response body. A stream is given as the equivalent complete response.");
            Add(TelemetryRecordKindEnum.Attempt, "reasoning", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Content, "Reasoning text the provider returned.");
            AddUsage(TelemetryRecordKindEnum.Attempt);

            _Kinds.Add(TelemetryRecordKindEnum.ToolCall, new TelemetryKind(TelemetryRecordKindEnum.ToolCall, TelemetryLevelEnum.Standard, "One tool call and its result."));
            Add(TelemetryRecordKindEnum.ToolCall, "name", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Tool.");
            Add(TelemetryRecordKindEnum.ToolCall, "callId", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Id the model gave the call.");
            Add(TelemetryRecordKindEnum.ToolCall, "step", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Zero-based round of tool calls within the turn.");
            Add(TelemetryRecordKindEnum.ToolCall, "argumentsBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the arguments.");
            Add(TelemetryRecordKindEnum.ToolCall, "argumentParseMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time taken to read the arguments.");
            Add(TelemetryRecordKindEnum.ToolCall, "valid", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Whether the tool exists and its arguments could be read.");
            Add(TelemetryRecordKindEnum.ToolCall, "resultBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the result.");
            Add(TelemetryRecordKindEnum.ToolCall, "isError", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether the tool reported an error.");
            Add(TelemetryRecordKindEnum.ToolCall, "exitCode", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Exit code of tools that behave like commands.");
            Add(TelemetryRecordKindEnum.ToolCall, "repeatedCalls", TelemetryFieldTypeEnum.Integer, "calls", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Earlier calls in this trial with the same tool and arguments.");
            Add(TelemetryRecordKindEnum.ToolCall, "arguments", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Content, "Arguments as the model sent them.");
            Add(TelemetryRecordKindEnum.ToolCall, "result", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Content, "Result given to the model.");

            _Kinds.Add(TelemetryRecordKindEnum.WorkspaceCommand, new TelemetryKind(TelemetryRecordKindEnum.WorkspaceCommand, TelemetryLevelEnum.Standard, "One command run in a workspace."));
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "executable", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Executable.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "arguments", TelemetryFieldTypeEnum.List, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "Arguments.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "workingDirectory", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Private, "Working folder.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "environmentNames", TelemetryFieldTypeEnum.List, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Names of the environment variables that were set. Values are never recorded.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "exitCode", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Exit code.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "cpuMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Processor time used, sampled while the command runs.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "peakMemoryBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Most memory used, sampled while the command runs.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "timeoutSeconds", TelemetryFieldTypeEnum.Integer, "seconds", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Time limit.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "timedOut", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether the time limit stopped the command.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "stdoutBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of standard output.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "stderrBytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of standard error.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "stdoutTruncated", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether standard output was cut.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "stderrTruncated", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether standard error was cut.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "output", TelemetryFieldTypeEnum.Objects, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time, stream and size of each piece of output.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "stdout", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Content, "Standard output.");
            Add(TelemetryRecordKindEnum.WorkspaceCommand, "stderr", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Content, "Standard error.");

            _Kinds.Add(TelemetryRecordKindEnum.FileChange, new TelemetryKind(TelemetryRecordKindEnum.FileChange, TelemetryLevelEnum.Full, "One file that was created, changed or deleted."));
            Add(TelemetryRecordKindEnum.FileChange, "path", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Path within the workspace.");
            Add(TelemetryRecordKindEnum.FileChange, "operation", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "What happened to the file.", Enum.GetNames<FileOperationEnum>());
            Add(TelemetryRecordKindEnum.FileChange, "bytesBefore", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size before.");
            Add(TelemetryRecordKindEnum.FileChange, "bytesAfter", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size after.");
            Add(TelemetryRecordKindEnum.FileChange, "hashBefore", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "SHA-256 before.");
            Add(TelemetryRecordKindEnum.FileChange, "hashAfter", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "SHA-256 after.");
            Add(TelemetryRecordKindEnum.FileChange, "binary", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Whether either version is not text.");
            Add(TelemetryRecordKindEnum.FileChange, "linesBefore", TelemetryFieldTypeEnum.Integer, "lines", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Lines before.");
            Add(TelemetryRecordKindEnum.FileChange, "linesAfter", TelemetryFieldTypeEnum.Integer, "lines", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Lines after.");
            Add(TelemetryRecordKindEnum.FileChange, "linesAdded", TelemetryFieldTypeEnum.Integer, "lines", TelemetryLevelEnum.Full, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Lines added.");
            Add(TelemetryRecordKindEnum.FileChange, "linesRemoved", TelemetryFieldTypeEnum.Integer, "lines", TelemetryLevelEnum.Full, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Lines removed.");
            Add(TelemetryRecordKindEnum.FileChange, "byteOrderMarkBefore", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether the file began with a byte order mark before.");
            Add(TelemetryRecordKindEnum.FileChange, "byteOrderMarkAfter", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether the file begins with a byte order mark after.");
            Add(TelemetryRecordKindEnum.FileChange, "lineEndingsBefore", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Line endings before.", Enum.GetNames<LineEndingEnum>());
            Add(TelemetryRecordKindEnum.FileChange, "lineEndingsAfter", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Line endings after.", Enum.GetNames<LineEndingEnum>());
            Add(TelemetryRecordKindEnum.FileChange, "diff", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Content, "Changed lines, each after a minus or plus sign.");

            _Kinds.Add(TelemetryRecordKindEnum.Harness, new TelemetryKind(TelemetryRecordKindEnum.Harness, TelemetryLevelEnum.Standard, "One episode of an agent harness."));
            Add(TelemetryRecordKindEnum.Harness, "adapter", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Harness adapter.");
            Add(TelemetryRecordKindEnum.Harness, "version", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Harness version.");
            Add(TelemetryRecordKindEnum.Harness, "sessionId", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "The harness's id for its session.");
            Add(TelemetryRecordKindEnum.Harness, "servedModel", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Model the harness said it used.");
            Add(TelemetryRecordKindEnum.Harness, "resumed", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Whether the harness continued an earlier episode.");
            Add(TelemetryRecordKindEnum.Harness, "processStartedUtc", TelemetryFieldTypeEnum.Time, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "When the process was started.");
            Add(TelemetryRecordKindEnum.Harness, "processStartMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time taken to start the process.");
            Add(TelemetryRecordKindEnum.Harness, "firstEventMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time from the start of the process to its first event.");
            Add(TelemetryRecordKindEnum.Harness, "events", TelemetryFieldTypeEnum.Integer, "events", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Events recorded.");
            Add(TelemetryRecordKindEnum.Harness, "reportedTurns", TelemetryFieldTypeEnum.Integer, "turns", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Turns the harness reported.");
            Add(TelemetryRecordKindEnum.Harness, "reportedToolCalls", TelemetryFieldTypeEnum.Integer, "calls", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Tool calls the harness reported.");
            Add(TelemetryRecordKindEnum.Harness, "exitCode", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Exit code.");
            Add(TelemetryRecordKindEnum.Harness, "timedOut", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether the time limit stopped the harness.");
            Add(TelemetryRecordKindEnum.Harness, "error", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Error message.");
            Add(TelemetryRecordKindEnum.Harness, "finalMessage", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Content, "Final message.");
            Add(TelemetryRecordKindEnum.Harness, "prompt", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "Prompt given to the harness.");
            Add(TelemetryRecordKindEnum.Harness, "stderr", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Content, "Standard error.");
            AddUsage(TelemetryRecordKindEnum.Harness);

            _Kinds.Add(TelemetryRecordKindEnum.HarnessEvent, new TelemetryKind(TelemetryRecordKindEnum.HarnessEvent, TelemetryLevelEnum.Full, "One event from a harness's output stream."));
            Add(TelemetryRecordKindEnum.HarnessEvent, "index", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Zero-based position in the stream.");
            Add(TelemetryRecordKindEnum.HarnessEvent, "type", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Event type as the harness names it.");
            Add(TelemetryRecordKindEnum.HarnessEvent, "eventOffsetMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Time since the process was started.");
            Add(TelemetryRecordKindEnum.HarnessEvent, "toolName", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Tool the event is about.");
            Add(TelemetryRecordKindEnum.HarnessEvent, "bytes", TelemetryFieldTypeEnum.Integer, "bytes", TelemetryLevelEnum.Full, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Size of the event.");
            Add(TelemetryRecordKindEnum.HarnessEvent, "body", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Content, "Event as the harness wrote it.");

            _Kinds.Add(TelemetryRecordKindEnum.Check, new TelemetryKind(TelemetryRecordKindEnum.Check, TelemetryLevelEnum.Standard, "One check of one trial."));
            Add(TelemetryRecordKindEnum.Check, "checkId", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Check.");
            Add(TelemetryRecordKindEnum.Check, "grader", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Grader.");
            Add(TelemetryRecordKindEnum.Check, "group", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Group the check belongs to.");
            Add(TelemetryRecordKindEnum.Check, "required", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Whether the check counts toward the score.");
            Add(TelemetryRecordKindEnum.Check, "outcome", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Result of the check.", Enum.GetNames<CheckStatusEnum>());
            Add(TelemetryRecordKindEnum.Check, "judged", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Whether a judge decided the check.");
            Add(TelemetryRecordKindEnum.Check, "checksInCall", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Checks graded in the same call. They share its duration.");
            Add(TelemetryRecordKindEnum.Check, "votes", TelemetryFieldTypeEnum.Integer, "votes", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Judge votes.");
            Add(TelemetryRecordKindEnum.Check, "agreement", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Share of votes that agree with the result.");
            Add(TelemetryRecordKindEnum.Check, "statedConfidence", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Confidence the model stated, for calibration checks.");
            Add(TelemetryRecordKindEnum.Check, "answered", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "False when the model said it did not know, for calibration checks.");
            Add(TelemetryRecordKindEnum.Check, "matchedPositions", TelemetryFieldTypeEnum.Objects, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Where the evidence occurs in the graded text.");
            Add(TelemetryRecordKindEnum.Check, "definition", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "Definition of the check as JSON.");
            Add(TelemetryRecordKindEnum.Check, "expected", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "Expected value.");
            Add(TelemetryRecordKindEnum.Check, "observed", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Content, "Value found in the response.");
            Add(TelemetryRecordKindEnum.Check, "evidence", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Content, "Evidence for the result.");

            _Kinds.Add(TelemetryRecordKindEnum.JudgeVote, new TelemetryKind(TelemetryRecordKindEnum.JudgeVote, TelemetryLevelEnum.Standard, "One verdict of a judge."));
            Add(TelemetryRecordKindEnum.JudgeVote, "vote", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Vote number, from 1.");
            Add(TelemetryRecordKindEnum.JudgeVote, "judgeModel", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Judge model.");
            Add(TelemetryRecordKindEnum.JudgeVote, "judgeProvider", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Provider of the judge.");
            Add(TelemetryRecordKindEnum.JudgeVote, "judgeKappa", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Agreement of the judge with human labels, as Cohen's kappa.");
            Add(TelemetryRecordKindEnum.JudgeVote, "rubricVersion", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Version of the judge prompt.");
            Add(TelemetryRecordKindEnum.JudgeVote, "passed", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Verdict.");
            Add(TelemetryRecordKindEnum.JudgeVote, "agreesWithResult", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Whether the vote matches the final result of the check.");
            Add(TelemetryRecordKindEnum.JudgeVote, "attempts", TelemetryFieldTypeEnum.Integer, "attempts", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Replies asked for.");
            Add(TelemetryRecordKindEnum.JudgeVote, "parseFailures", TelemetryFieldTypeEnum.Integer, "replies", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Replies without a readable verdict.");
            Add(TelemetryRecordKindEnum.JudgeVote, "error", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Why there was no verdict.");
            Add(TelemetryRecordKindEnum.JudgeVote, "rubric", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "Criterion.");
            Add(TelemetryRecordKindEnum.JudgeVote, "evidence", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Content, "Evidence the judge gave.");
            Add(TelemetryRecordKindEnum.JudgeVote, "rawReply", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Standard, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Content, "Reply as the judge wrote it.");
            Add(TelemetryRecordKindEnum.JudgeVote, "prompt", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Full, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Content, "Prompt given to the judge.");

            _Kinds.Add(TelemetryRecordKindEnum.PerformanceSample, new TelemetryKind(TelemetryRecordKindEnum.PerformanceSample, TelemetryLevelEnum.Summary, "One measured request of a performance probe. It has every field of an attempt."));
            CopyFields(TelemetryRecordKindEnum.Attempt, TelemetryRecordKindEnum.PerformanceSample);
            Add(TelemetryRecordKindEnum.PerformanceSample, "probe", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Probe.");
            Add(TelemetryRecordKindEnum.PerformanceSample, "workload", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Workload.");
            Add(TelemetryRecordKindEnum.PerformanceSample, "repetition", TelemetryFieldTypeEnum.Integer, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Repetition, from 1.");
            Add(TelemetryRecordKindEnum.PerformanceSample, "warmup", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Whether the sample is a warm-up, which is left out of the statistics.");
            Add(TelemetryRecordKindEnum.PerformanceSample, "targetInputTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Input size asked for.");
            Add(TelemetryRecordKindEnum.PerformanceSample, "actualInputTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Input size sent.");
            Add(TelemetryRecordKindEnum.PerformanceSample, "targetOutputTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Output size asked for.");
            Add(TelemetryRecordKindEnum.PerformanceSample, "concurrency", TelemetryFieldTypeEnum.Integer, "requests", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Requests sent at the same time.");
            Add(TelemetryRecordKindEnum.PerformanceSample, "exclusive", TelemetryFieldTypeEnum.Boolean, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Whether the concurrency limiter kept other work off the host. False when it was asked to and could not.");

            _Kinds.Add(TelemetryRecordKindEnum.Event, new TelemetryKind(TelemetryRecordKindEnum.Event, TelemetryLevelEnum.Summary, "Something that happened at a point in time."));
            Add(TelemetryRecordKindEnum.Event, "eventType", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "What happened.", Enum.GetNames<TelemetryEventEnum>());
            Add(TelemetryRecordKindEnum.Event, "message", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Description.");
            Add(TelemetryRecordKindEnum.Event, "limit", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Name of the limit that was reached.");
            Add(TelemetryRecordKindEnum.Event, "delayMs", TelemetryFieldTypeEnum.Number, "ms", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Wait that followed.");
            Add(TelemetryRecordKindEnum.Event, "attributes", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Measured, TelemetrySensitivityEnum.Normal, "Further details.");

            _Kinds.Add(TelemetryRecordKindEnum.Scoring, new TelemetryKind(TelemetryRecordKindEnum.Scoring, TelemetryLevelEnum.Summary, "How one score was reached: the whole run, a dimension or a sub-dimension."));
            Add(TelemetryRecordKindEnum.Scoring, "scope", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "overall, dimension or subDimension.");
            Add(TelemetryRecordKindEnum.Scoring, "target", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Id of the dimension or sub-dimension.");
            Add(TelemetryRecordKindEnum.Scoring, "score", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Score.");
            Add(TelemetryRecordKindEnum.Scoring, "weight", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Weight in the overall score.");
            Add(TelemetryRecordKindEnum.Scoring, "low", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Lower bound of the interval.");
            Add(TelemetryRecordKindEnum.Scoring, "high", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Upper bound of the interval.");
            Add(TelemetryRecordKindEnum.Scoring, "halfWidth", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Half the width of the interval.");
            Add(TelemetryRecordKindEnum.Scoring, "intervalMethod", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "How the interval was calculated.");
            Add(TelemetryRecordKindEnum.Scoring, "inputs", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Settings and numbers the score was calculated from.");
            Add(TelemetryRecordKindEnum.Scoring, "cases", TelemetryFieldTypeEnum.Integer, "cases", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Cases counted.");
            Add(TelemetryRecordKindEnum.Scoring, "trials", TelemetryFieldTypeEnum.Integer, "trials", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Trials counted.");
            Add(TelemetryRecordKindEnum.Scoring, "errorTrials", TelemetryFieldTypeEnum.Integer, "trials", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Trials that ended with an error.");
            Add(TelemetryRecordKindEnum.Scoring, "notApplicable", TelemetryFieldTypeEnum.Integer, "cases", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Cases that were not applicable.");
            Add(TelemetryRecordKindEnum.Scoring, "deterministicChecks", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Checks decided without a judge.");
            Add(TelemetryRecordKindEnum.Scoring, "judgedChecks", TelemetryFieldTypeEnum.Integer, "checks", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Checks decided by a judge.");
            Add(TelemetryRecordKindEnum.Scoring, "trapScore", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Score on trap cases.");
            Add(TelemetryRecordKindEnum.Scoring, "controlScore", TelemetryFieldTypeEnum.Number, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Score on control cases.");
            Add(TelemetryRecordKindEnum.Scoring, "metrics", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Further numbers, by name.");
            Add(TelemetryRecordKindEnum.Scoring, "confidence", TelemetryFieldTypeEnum.Text, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Confidence label.", Enum.GetNames<ConfidenceLabelEnum>());
            Add(TelemetryRecordKindEnum.Scoring, "confidenceRules", TelemetryFieldTypeEnum.List, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Rules that kept the label from being higher.");
            Add(TelemetryRecordKindEnum.Scoring, "excludedCases", TelemetryFieldTypeEnum.Map, "", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Cases left out of the score and why, by case id.");

            Kinds = _Kinds.Values.ToList();
            foreach (KeyValuePair<TelemetryRecordKindEnum, List<TelemetryField>> k in _Fields)
                _ByName[k.Key] = _Common.Concat(k.Value).ToDictionary(f => f.Name, StringComparer.Ordinal);
        }

        /// <summary>
        /// The kind's entry.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <returns>Entry.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
        public static TelemetryKind Kind(TelemetryRecordKindEnum kind)
        {
            return _Kinds[Guard.Defined(kind, nameof(kind))];
        }

        /// <summary>
        /// Fields of one kind of record, without the common ones.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <returns>Fields.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
        public static IReadOnlyList<TelemetryField> Fields(TelemetryRecordKindEnum kind)
        {
            return _Fields[Guard.Defined(kind, nameof(kind))];
        }

        /// <summary>
        /// Find a field of a kind of record, common fields included.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <param name="name">Field name.</param>
        /// <returns>Field, or null when there is none.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
        public static TelemetryField? Find(TelemetryRecordKindEnum kind, string? name)
        {
            TelemetryField? ret;
            return name != null && _ByName[Guard.Defined(kind, nameof(kind))].TryGetValue(name, out ret) ? ret : null;
        }

        private static void Add(TelemetryRecordKindEnum kind, string name, TelemetryFieldTypeEnum type, string unit, TelemetryLevelEnum level, TelemetryOriginEnum source, TelemetrySensitivityEnum sensitivity, string description, string[]? allowed = null)
        {
            Add(new TelemetryField(kind, name, type, unit, level, source, sensitivity, description, allowed, false));
        }

        private static void Add(TelemetryField field)
        {
            List<TelemetryField>? list;
            if (!_Fields.TryGetValue(field.Kind!.Value, out list)) _Fields[field.Kind.Value] = list = new List<TelemetryField>();
            list.Add(field);
        }

        private static void CopyFields(TelemetryRecordKindEnum from, TelemetryRecordKindEnum to)
        {
            foreach (TelemetryField f in _Fields[from]) Add(f.For(to));
        }

        private static void AddUsage(TelemetryRecordKindEnum kind)
        {
            Add(kind, "inputTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Input tokens.");
            Add(kind, "outputTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Output tokens.");
            Add(kind, "cachedInputTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Input tokens read from a prompt cache.");
            Add(kind, "cacheWriteTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Input tokens written to a prompt cache.");
            Add(kind, "reasoningTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Reported, TelemetrySensitivityEnum.Normal, "Tokens spent on reasoning.");
            Add(kind, "totalTokens", TelemetryFieldTypeEnum.Integer, "tokens", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Input and output tokens together.");
            Add(kind, "inputPricePerMillion", TelemetryFieldTypeEnum.Number, "USD", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Price used for a million input tokens.");
            Add(kind, "outputPricePerMillion", TelemetryFieldTypeEnum.Number, "USD", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Configured, TelemetrySensitivityEnum.Normal, "Price used for a million output tokens.");
            Add(kind, "costUsd", TelemetryFieldTypeEnum.Number, "USD", TelemetryLevelEnum.Summary, TelemetryOriginEnum.Derived, TelemetrySensitivityEnum.Normal, "Cost at the prices used.");
        }
    }
}

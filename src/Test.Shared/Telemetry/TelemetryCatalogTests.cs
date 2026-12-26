namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Serialization.Metadata;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// The catalog describes every field, the generated files are current, and records survive JSON.
    /// </summary>
    public static class TelemetryCatalogTests
    {
        private const string _Suite = "Telemetry-Catalog";
        private const string _Begin = "<!-- catalog:begin -->\n";
        private const string _End = "<!-- catalog:end -->";

        // The catalog table of the 0.2.0 plan, item by item.
        private static readonly Dictionary<TelemetryRecordKindEnum, string> _Plan = new Dictionary<TelemetryRecordKindEnum, string>
        {
            { TelemetryRecordKindEnum.Run, "configurationHash profile settings settingOrigins seed suiteVersions suiteHashes packVersions packHashes waffleVersion waffleCommit runtime os cpu memoryBytes gpu container timeZoneOffsetMinutes executor commandLine labels trials requests attempts retries toolCalls checks totalTokens costUsd peakConcurrency telemetryComplete droppedRecords droppedContent" },
            { TelemetryRecordKindEnum.Phase, "phase queuedMs activeMs itemsPlanned itemsCompleted itemsFailed itemsSkipped limitsReached" },
            { TelemetryRecordKindEnum.Case, "template dimension subDimension caseKind variant paraphrase parameters requirements applicabilityReason promptBytes promptTokens generatorMs promptHash referenceHash" },
            { TelemetryRecordKindEnum.Trial, "queueMs setupMs modelMs toolMs workspaceMs gradingMs cleanupMs requestWaitMs retryWaitMs firstOutputWaitMs generatingMs responseMs otherMs attempts score outcome stopReason contextStartTokens contextEndTokens contextGrowthTokens" },
            { TelemetryRecordKindEnum.Turn, "index inputBytes outputBytes modelMs toolMs toolSteps iterationLimitReached" },
            { TelemetryRecordKindEnum.Request, "purpose provider requestedModel servedModel endpointHost temperature topP maxTokens reasoningEffort samplingSeed toolDefinitions toolDefinitionBytes messages estimatedInputTokens streamingMode requestBody" },
            { TelemetryRecordKindEnum.Attempt, "number limiterWaitMs rateLimitWaitMs connectionReused dnsMs connectMs tlsMs headersMs firstByteMs firstReasoningMs firstTextMs firstToolCallMs lastOutputMs totalMs gapMedianMs gapP95Ms gapMaxMs chunks requestBytes responseBytes httpVersion statusCode responseHeaders providerRequestId rateLimitHeaders errorClass retryDecision retryDelayMs finishReason responseBody inputTokens outputTokens cachedInputTokens cacheWriteTokens reasoningTokens totalTokens inputPricePerMillion outputPricePerMillion costUsd" },
            { TelemetryRecordKindEnum.ToolCall, "name arguments argumentParseMs valid result resultBytes isError exitCode repeatedCalls" },
            { TelemetryRecordKindEnum.WorkspaceCommand, "executable arguments workingDirectory environmentNames exitCode cpuMs peakMemoryBytes timedOut stdout stderr output stdoutTruncated stderrTruncated" },
            { TelemetryRecordKindEnum.FileChange, "path operation bytesBefore bytesAfter hashBefore hashAfter linesBefore linesAfter diff byteOrderMarkBefore byteOrderMarkAfter lineEndingsBefore lineEndingsAfter" },
            { TelemetryRecordKindEnum.Harness, "adapter version sessionId events reportedTurns reportedToolCalls inputTokens outputTokens costUsd processStartMs firstEventMs" },
            { TelemetryRecordKindEnum.HarnessEvent, "type eventOffsetMs body" },
            { TelemetryRecordKindEnum.Check, "grader definition expected observed evidence matchedPositions group required" },
            { TelemetryRecordKindEnum.JudgeVote, "rubric prompt rawReply passed evidence attempts parseFailures agreesWithResult" },
            { TelemetryRecordKindEnum.PerformanceSample, "probe workload targetInputTokens actualInputTokens concurrency warmup firstOutputMs totalMs outputTokensPerSecond" },
            { TelemetryRecordKindEnum.Event, "eventType message" },
            { TelemetryRecordKindEnum.Scoring, "inputs weight intervalMethod low high confidence confidenceRules excludedCases" }
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? root = RepoPaths.FindRoot();
            string? skip = root == null ? "repository not found next to the test binary" : null;
            return new TestSuiteDescriptor(_Suite, "Telemetry catalog", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Complete", "Every property of every record is in the catalog, and the reverse", ct => { Complete(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Plan", "Every item of the plan's table has a field", ct => { Plan(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Events", "The plan's phases and events exist", ct => { Events(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Lookup", "Fields are found by name; unknown names and kinds are refused", ct => { Lookup(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "SchemaCurrent", "The schema file matches the catalog", ct => { Current(Path.Combine(root!, "schemas", "waffle-telemetry-1.0.schema.json"), null); return Task.CompletedTask; }, null, skip),
                new TestCaseDescriptor(_Suite, "DocsCurrent", "docs/TELEMETRY.md matches the catalog", ct => { Current(Path.Combine(root!, "docs", "TELEMETRY.md"), TelemetryCatalogWriter.ToMarkdown()); return Task.CompletedTask; }, null, skip),
                new TestCaseDescriptor(_Suite, "DocsReasons", "docs/TELEMETRY.md explains every reason, source and metric", ct => { Reasons(File.ReadAllText(Path.Combine(root!, "docs", "TELEMETRY.md"))); return Task.CompletedTask; }, null, skip),
                new TestCaseDescriptor(_Suite, "RoundTrip", "A record with every field set survives JSON and fits the schema", ct => { RoundTrip(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Clamps", "Numbers out of range are clamped, never kept or thrown", ct => { Clamps(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "BadJson", "Damaged records are refused and unknown kinds are recognized", ct => { BadJson(); return Task.CompletedTask; })
            });
        }

        /// <summary>
        /// A record of a kind with every field set.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <returns>Record.</returns>
        public static TelemetryRecord Filled(TelemetryRecordKindEnum kind)
        {
            JsonTypeInfo type = TypeOf(kind);
            TelemetryRecord r = (TelemetryRecord)type.CreateObject!();
            foreach (TelemetryField f in TelemetryCatalog.Fields(kind))
            {
                JsonPropertyInfo p = type.Properties.Single(x => x.Name == f.Name);
                p.Set!(r, Value(p.PropertyType, f.Name));
            }
            r.Id = "id";
            r.ParentId = kind == TelemetryRecordKindEnum.Run ? null : "parent";
            r.RunId = "run";
            r.Sequence = 7;
            r.StartUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            r.OffsetMs = 12.5;
            r.DurationMs = 3.25;
            r.CaseId = "case";
            r.Trial = 2;
            return r;
        }

        private static JsonTypeInfo TypeOf(TelemetryRecordKindEnum kind)
        {
            TelemetryJsonContext c = TelemetryJsonContext.Default;
            switch (kind)
            {
                case TelemetryRecordKindEnum.Run: return c.RunTelemetry;
                case TelemetryRecordKindEnum.Phase: return c.PhaseTelemetry;
                case TelemetryRecordKindEnum.Case: return c.CaseTelemetry;
                case TelemetryRecordKindEnum.Trial: return c.TrialTelemetry;
                case TelemetryRecordKindEnum.Session: return c.SessionTelemetry;
                case TelemetryRecordKindEnum.Turn: return c.TurnTelemetry;
                case TelemetryRecordKindEnum.Request: return c.RequestTelemetry;
                case TelemetryRecordKindEnum.Attempt: return c.AttemptTelemetry;
                case TelemetryRecordKindEnum.ToolCall: return c.ToolCallTelemetry;
                case TelemetryRecordKindEnum.WorkspaceCommand: return c.WorkspaceCommandTelemetry;
                case TelemetryRecordKindEnum.FileChange: return c.FileChangeTelemetry;
                case TelemetryRecordKindEnum.Harness: return c.HarnessTelemetry;
                case TelemetryRecordKindEnum.HarnessEvent: return c.HarnessEventTelemetry;
                case TelemetryRecordKindEnum.Check: return c.CheckTelemetry;
                case TelemetryRecordKindEnum.JudgeVote: return c.JudgeVoteTelemetry;
                case TelemetryRecordKindEnum.PerformanceSample: return c.PerformanceSampleTelemetry;
                case TelemetryRecordKindEnum.Event: return c.EventTelemetry;
                case TelemetryRecordKindEnum.Scoring: return c.ScoringTelemetry;
                default: throw new InvalidOperationException("The test does not know " + kind + ".");
            }
        }

        private static object Value(Type declared, string name)
        {
            Type t = Nullable.GetUnderlyingType(declared) ?? declared;
            if (t == typeof(string)) return "text \"" + name + "\"";
            if (t == typeof(long)) return 200L;
            if (t == typeof(double)) return 0.5;
            if (t == typeof(decimal)) return 0.25m;
            if (t == typeof(bool)) return true;
            if (t == typeof(DateTime)) return new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc);
            if (t == typeof(List<string>)) return new List<string> { "a", "b" };
            if (t == typeof(Dictionary<string, string>)) return new Dictionary<string, string> { { "k", "v" } };
            if (t == typeof(Dictionary<string, double>)) return new Dictionary<string, double> { { "k", 0.5 } };
            if (t == typeof(List<StreamPart>)) return new List<StreamPart> { new StreamPart { OffsetMs = 1, Characters = 2 } };
            if (t == typeof(List<OutputPart>)) return new List<OutputPart> { new OutputPart() };
            if (t == typeof(List<TextSpan>)) return new List<TextSpan> { new TextSpan { Start = 1, Length = 2 } };
            if (t.IsEnum) return Enum.ToObject(t, 1);
            throw new InvalidOperationException("The test has no value for " + t + " (" + name + ").");
        }

        private static void Complete()
        {
            foreach (TelemetryRecordKindEnum kind in Enum.GetValues<TelemetryRecordKindEnum>())
            {
                List<string> undocumented = TelemetryAccess.Undocumented(kind).ToList();
                CoreAssert.True(undocumented.Count == 0, kind + " has undocumented fields: " + String.Join(", ", undocumented));
                HashSet<string> real = TypeOf(kind).Properties.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
                List<string> gone = TelemetryCatalog.Fields(kind).Where(f => !real.Contains(f.Name)).Select(f => f.Name).ToList();
                CoreAssert.True(gone.Count == 0, kind + " lists fields that do not exist: " + String.Join(", ", gone));
                HashSet<string> known = TelemetryCatalog.Common.Concat(TelemetryCatalog.Fields(kind)).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
                List<string> extra = real.Where(p => !known.Contains(p)).ToList();
                CoreAssert.True(extra.Count == 0, kind + " has properties without an entry: " + String.Join(", ", extra));
                CoreAssert.Equal(kind, ((TelemetryRecord)TypeOf(kind).CreateObject!()).Kind, "kind");
                CoreAssert.True(TelemetryCatalog.Kind(kind).Description.EndsWith('.'), kind + " has no description");
                foreach (TelemetryField f in TelemetryCatalog.Fields(kind))
                {
                    CoreAssert.True(f.Description.EndsWith('.') && f.Description.Length > 4, kind + "." + f.Name + " has no description");
                    if (f.Name.EndsWith("Ms", StringComparison.Ordinal)) CoreAssert.Equal("ms", f.Unit, kind + "." + f.Name + " unit");
                    if (f.Name.EndsWith("Bytes", StringComparison.Ordinal)) CoreAssert.Equal("bytes", f.Unit, kind + "." + f.Name + " unit");
                }
            }
        }

        private static void Plan()
        {
            foreach (TelemetryRecordKindEnum kind in Enum.GetValues<TelemetryRecordKindEnum>())
            {
                if (kind == TelemetryRecordKindEnum.Session) continue;
                List<string> absent = _Plan[kind].Split(' ').Where(n => TelemetryCatalog.Find(kind, n) == null).ToList();
                CoreAssert.True(absent.Count == 0, kind + " lacks " + String.Join(", ", absent));
            }
            foreach (string name in "id parentId runId sequence startUtc offsetMs durationMs status schemaVersion missing origins".Split(' '))
                CoreAssert.True(TelemetryCatalog.Common.Any(f => f.Name == name), "no common field " + name);
        }

        private static void Events()
        {
            foreach (string p in "Load Plan Generate Evaluate Judge Performance Packs Score".Split(' ')) CoreAssert.True(Enum.TryParse<TelemetryPhaseEnum>(p, out _), "no phase " + p);
            foreach (string e in "Retry Limit Pause Warning Error LinkLost Resumed".Split(' ')) CoreAssert.True(Enum.TryParse<TelemetryEventEnum>(e, out _), "no event " + e);
        }

        private static void Lookup()
        {
            CoreAssert.Equal(TelemetrySensitivityEnum.Content, TelemetryCatalog.Find(TelemetryRecordKindEnum.Attempt, "responseBody")!.Sensitivity, "sensitivity");
            CoreAssert.True(TelemetryCatalog.Find(TelemetryRecordKindEnum.Attempt, "status") != null, "a common field was not found");
            CoreAssert.True(TelemetryCatalog.Find(TelemetryRecordKindEnum.Attempt, "nothing") == null && TelemetryCatalog.Find(TelemetryRecordKindEnum.Attempt, null) == null, "an unknown field was found");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => TelemetryCatalog.Kind((TelemetryRecordKindEnum)999), "unknown kind");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => TelemetryCatalog.Fields((TelemetryRecordKindEnum)999), "unknown kind");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => TelemetryCatalog.Find((TelemetryRecordKindEnum)999, "x"), "unknown kind");
        }

        private static void Current(string path, string? table)
        {
            bool update = Environment.GetEnvironmentVariable("WAFFLE_UPDATE_TELEMETRY") == "1";
            string have = File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n") : "";
            string want;
            if (table == null) want = TelemetryCatalogWriter.ToJsonSchema();
            else
            {
                int begin = have.IndexOf(_Begin, StringComparison.Ordinal);
                int end = have.IndexOf(_End, StringComparison.Ordinal);
                CoreAssert.True(begin >= 0 && end > begin, path + " has lost its catalog markers");
                want = have.Substring(0, begin + _Begin.Length) + "\n" + table + "\n" + have.Substring(end);
            }
            if (update) File.WriteAllText(path, want);
            else CoreAssert.True(String.Equals(have, want, StringComparison.Ordinal), path + " does not match TelemetryCatalog. Run this test with WAFFLE_UPDATE_TELEMETRY=1 and commit the file.");
        }

        private static void Reasons(string docs)
        {
            foreach (string name in Enum.GetNames<TelemetryMissingEnum>()) CoreAssert.True(docs.Contains("`" + name + "`", StringComparison.Ordinal), "the docs do not explain " + name);
            foreach (string name in Enum.GetNames<TelemetryOriginEnum>()) CoreAssert.True(docs.Contains("| `" + name.ToLowerInvariant() + "` |", StringComparison.Ordinal), "the docs do not explain " + name);
            foreach (string name in Enum.GetNames<TelemetryLevelEnum>()) CoreAssert.True(docs.Contains("| `" + name.ToLowerInvariant() + "` |", StringComparison.Ordinal), "the docs do not explain " + name);
        }

        private static void RoundTrip()
        {
            using (JsonDocument schema = JsonDocument.Parse(TelemetryCatalogWriter.ToJsonSchema()))
            {
                foreach (TelemetryRecordKindEnum kind in Enum.GetValues<TelemetryRecordKindEnum>())
                {
                    TelemetryRecord r = Filled(kind);
                    r.SetOrigin(TelemetryOriginEnum.Estimated, TelemetryCatalog.Fields(kind)[0].Name);
                    r.Content = new Dictionary<string, TelemetryContent> { { "x", new TelemetryContent { Bytes = 3, Sha256 = "ab" } } };
                    string text = TelemetryJson.ToText(r);
                    CoreAssert.True(text.StartsWith("{\"kind\":\"" + kind + "\"", StringComparison.Ordinal) && !text.Contains('\n'), kind + ": wrong start or a line break");
                    TelemetryRecord back = TelemetryJson.Deserialize(System.Text.Encoding.UTF8.GetBytes(text))!;
                    CoreAssert.Equal(r.GetType(), back.GetType(), "type");
                    CoreAssert.Equal(text, TelemetryJson.ToText(back), kind + " after a round trip");
                    using (JsonDocument one = JsonDocument.Parse(text))
                    {
                        foreach (TelemetryField f in TelemetryCatalog.Fields(kind)) CoreAssert.True(one.RootElement.TryGetProperty(f.Name, out _), kind + "." + f.Name + " is not in the JSON");
                        JsonElement definition = schema.RootElement.GetProperty("$defs").GetProperty(kind.ToString());
                        List<SchemaViolation> bad = JsonSchemaValidator.Validate(definition, one.RootElement);
                        CoreAssert.True(bad.Count == 0, kind + " does not fit the schema: " + String.Join("; ", bad.Take(5).Select(b => b.Path + " " + b.Message)));
                    }
                }
                using (JsonDocument wrong = JsonDocument.Parse("{\"kind\":\"Run\",\"id\":5}"))
                    CoreAssert.True(JsonSchemaValidator.Validate(schema.RootElement.GetProperty("$defs").GetProperty("Trial"), wrong.RootElement).Count > 2, "the schema accepted a wrong record");
            }
        }

        private static void Clamps()
        {
            foreach (TelemetryRecordKindEnum kind in Enum.GetValues<TelemetryRecordKindEnum>())
            {
                JsonTypeInfo type = TypeOf(kind);
                TelemetryRecord r = (TelemetryRecord)type.CreateObject!();
                foreach (JsonPropertyInfo p in type.Properties)
                {
                    if (p.Set == null || p.Get == null) continue;
                    Type t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                    if (t == typeof(double))
                    {
                        foreach (double v in new double[] { Double.NaN, Double.PositiveInfinity, Double.NegativeInfinity })
                        {
                            p.Set(r, v);
                            object? now = p.Get(r);
                            CoreAssert.True(now == null || Double.IsFinite((double)now), kind + "." + p.Name + " kept " + v);
                        }
                        p.Set(r, -5.0);
                        if (p.Name.EndsWith("Ms", StringComparison.Ordinal)) CoreAssert.True(!((double?)p.Get(r) < 0), kind + "." + p.Name + " kept a negative time");
                    }
                    else if (t == typeof(long) && (p.Name.EndsWith("Bytes", StringComparison.Ordinal) || p.Name.EndsWith("Tokens", StringComparison.Ordinal)) && p.Name != "contextGrowthTokens")
                    {
                        p.Set(r, -5L);
                        CoreAssert.True(!((long?)p.Get(r) < 0), kind + "." + p.Name + " kept a negative count");
                    }
                    else if (t == typeof(string) && !p.PropertyType.IsValueType) p.Set(r, null);
                }
                TelemetryJson.ToText(r);
            }
            CoreAssert.Throws<WaffleConfigurationException>(() => new TelemetryOptions { QueueCapacity = 0 }, "queue capacity 0");
            CoreAssert.Throws<WaffleConfigurationException>(() => new TelemetryOptions { BatchSize = 0 }, "batch size 0");
            CoreAssert.Throws<WaffleConfigurationException>(() => new TelemetryOptions { MaxSpoolBytes = -1 }, "negative spool");
            CoreAssert.Throws<WaffleConfigurationException>(() => new TelemetryOptions { DrainTimeoutSeconds = -1 }, "negative time limit");
            CoreAssert.Throws<WaffleConfigurationException>(() => new TelemetryOptions { SinkRetries = 101 }, "too many retries");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new TelemetryOptions { Level = (TelemetryLevelEnum)9 }, "unknown level");
        }

        private static void BadJson()
        {
            CoreAssert.True(TelemetryJson.Deserialize("{\"kind\":\"Later\",\"id\":\"x\"}"u8) == null, "an unknown kind was read");
            foreach (string bad in new string[] { "", "null", "[]", "{}", "{\"id\":\"x\"}", "{\"kind\":\"Run\",\"id\":", "{\"kind\":\"Run\",\"seed\":\"x\"}", "{\"kind\":\"Trial\",\"status\":\"Odd\"}", "{\"kind\":5}" })
                CoreAssert.Throws<JsonException>(() => TelemetryJson.Deserialize(System.Text.Encoding.UTF8.GetBytes(bad)), "reading " + bad);
            CoreAssert.Throws<ArgumentNullException>(() => TelemetryJson.Serialize(null!), "null");

            // Half of a surrogate pair can come out of a truncated text and must not lose the record.
            TelemetryRecord r = TelemetryJson.Deserialize(TelemetryJson.Serialize(new EventTelemetry { Message = "cut \uD83D" }))!;
            CoreAssert.True(((EventTelemetry)r).Message!.StartsWith("cut ", StringComparison.Ordinal), "the text was lost");
            r = TelemetryJson.Deserialize("{\"kind\":\"Event\",\"message\":\"m\",\"fromLater\":{\"a\":[1]}}"u8)!;
            CoreAssert.Equal("m", ((EventTelemetry)r).Message, "message next to an unknown field");
        }
    }
}

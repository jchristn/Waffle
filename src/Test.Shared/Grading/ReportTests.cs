namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Reports.Json and Reports.Markdown cases.
    /// </summary>
    public static class ReportTests
    {
        private const string J = "Reports-Json";
        private const string M = "Reports-Markdown";
        private const string Secret = "sk-test-SECRET-1234567890";

        /// <summary>
        /// The JSON suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor JsonSuite()
        {
            return new TestSuiteDescriptor(J, "Reports: JSON", new List<TestCaseDescriptor>
            {
                GFixtures.Sync(J, "RoundTrip", "Serialize and deserialize round-trip", () =>
                {
                    EvaluationReport r = Sample();
                    string json = JsonReportWriter.Serialize(r);
                    EvaluationReport back = JsonReportWriter.Deserialize(json);
                    GAssert.Equal(json, JsonReportWriter.Serialize(back), "round trip");
                    GAssert.True(json.Contains("\"schemaVersion\": \"1.1\"") && json.Contains("\"status\": \"Graded\"") && json.Contains("\"incompleteReason\": null"), "camelCase, enum names, nulls written");
                    GAssert.True(back.StartedUtc.Kind == DateTimeKind.Utc, "UTC kind");
                }),
                GFixtures.Sync(J, "SchemaRequired", "Every required field of the schema is present", () =>
                {
                    string? path = FindSchema();
                    if (path == null) throw new InvalidOperationException("schemas/waffle-report-1.1.schema.json not found above " + AppContext.BaseDirectory);
                    using (JsonDocument schema = JsonDocument.Parse(File.ReadAllText(path)))
                    using (JsonDocument doc = JsonDocument.Parse(JsonReportWriter.Serialize(Sample())))
                    {
                        List<string> problems = new List<string>();
                        Walk(schema.RootElement, schema.RootElement, doc.RootElement, "$", problems);
                        if (problems.Count > 0) throw new InvalidOperationException("Schema problems: " + String.Join("; ", problems.Take(10)));
                    }
                }),
                GFixtures.Case(J, "Utf8NoBom", "Files are UTF-8 without a BOM", async ct =>
                {
                    string file = Path.Combine(Path.GetTempPath(), "waffle-test-" + Guid.NewGuid().ToString("N") + ".json");
                    try
                    {
                        await JsonReportWriter.WriteFileAsync(Sample(), file, ct).ConfigureAwait(false);
                        byte[] bytes = await File.ReadAllBytesAsync(file, ct).ConfigureAwait(false);
                        GAssert.True(!(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF), "BOM found");
                        EvaluationReport back = await JsonReportWriter.ReadFileAsync(file, ct).ConfigureAwait(false);
                        GAssert.Equal("qwen3.8:27b", back.Subject.Model, "model");
                    }
                    finally
                    {
                        if (File.Exists(file)) File.Delete(file);
                    }
                }),
                GFixtures.Sync(J, "SecretsScrubbed", "Secret values never appear after scrubbing, anywhere", () =>
                {
                    EvaluationReport r = Sample();
                    r.Provenance.CommandLine = "waffle run --api-key " + Secret;
                    r.Transcripts["t-1"].Transcript.Sessions[0].Messages.Add(new ChatMessage { Role = MessageRoleEnum.Assistant, Content = "key is " + Secret + " \"quoted\"" });
                    string json = JsonReportWriter.Serialize(ReportRedactor.ScrubSecrets(r, new[] { Secret }));
                    GAssert.True(!json.Contains(Secret) && !json.Contains("SECRET-1234"), "secret found in report");
                }),
                GFixtures.Sync(J, "CommandLineRedaction", "Command line redaction", () =>
                {
                    string s = ReportRedactor.RedactCommandLine(new[] { "run", "--api-key", Secret, "--header", "X-Token: abc123", "--judge-api-key=" + Secret, "--model", "m" });
                    GAssert.True(!s.Contains(Secret) && !s.Contains("abc123"), "secret left: " + s);
                    GAssert.True(s.Contains("--api-key ***") && s.Contains("\"X-Token: ***\"") && s.Contains("--model m"), "redacted form: " + s);
                }),
                GFixtures.Sync(J, "RedactEndpoint", "Endpoint host redaction", () =>
                {
                    GAssert.Equal("https://***/v1", ReportRedactor.RedactEndpoint("https://gateway.internal.example.com/v1"), "redacted");
                    GAssert.Equal("http://***:11434/v1", ReportRedactor.RedactEndpoint("http://127.0.0.1:11434/v1/"), "port kept");
                }),
                GFixtures.Sync(J, "EndpointCredentials", "User info, query and fragment of an endpoint are never reported", () =>
                {
                    foreach (string url in new[] { "https://u:pw@h.test:8443/v1/?key=k1#f", "https://u@h.test:8443/v1?key=k1", "https://h.test:8443/v1#f" })
                    {
                        GAssert.Equal("https://h.test:8443/v1", ReportRedactor.RemoveCredentials(url), url);
                        GAssert.Equal("https://***:8443/v1", ReportRedactor.RedactEndpoint(url), url);
                        using (OpenAiCompatibleSubject subject = new OpenAiCompatibleSubject(new ApiSubjectOptions { Model = "m", Endpoint = new Uri(url) }))
                            GAssert.Equal("https://h.test:8443/v1", subject.Info.Endpoint, url);
                    }
                    GAssert.Equal("http://[::1]:80/a%20b", ReportRedactor.RemoveCredentials("http://[::1]:80/a%20b"), "unchanged without credentials");
                    GAssert.Equal("not a url", ReportRedactor.RemoveCredentials("not a url"), "not a URL");
                    GAssert.True(ReportRedactor.RemoveCredentials(null) == null && ReportRedactor.RemoveCredentials("") == "", "null and empty");
                    GAssert.Equal("***", ReportRedactor.RedactEndpoint("not a url"), "hidden when it cannot be read");
                }),
                GFixtures.Sync(J, "FileNames", "Standard file names", () =>
                {
                    GAssert.Equal("20261214-170211-qwen3.8-27b-sonnet-full", ReportFileNames.BaseName(new DateTime(2026, 12, 14, 17, 2, 11, DateTimeKind.Utc), "qwen3.8:27b", "Sonnet Full"), "name");
                    GAssert.Equal("20261214-170211-model", ReportFileNames.BaseName(new DateTime(2026, 12, 14, 17, 2, 11, DateTimeKind.Utc), "::", null), "fallback");
                }),
                GFixtures.Sync(J, "InvalidReport", "Invalid JSON raises ReportFormatException", () =>
                {
                    try
                    {
                        JsonReportWriter.Deserialize("{\"schemaVersion\":\"2.0\"}");
                        throw new InvalidOperationException("Expected ReportFormatException.");
                    }
                    catch (Waffle.Exceptions.ReportFormatException) { }
                })
            }, null, null);
        }

        /// <summary>
        /// The Markdown suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor MarkdownSuite()
        {
            return new TestSuiteDescriptor(M, "Reports: Markdown", new List<TestCaseDescriptor>
            {
                GFixtures.Sync(M, "Provenance", "Provenance table and dimension table present", () =>
                {
                    string md = MarkdownReportWriter.Render(Sample());
                    GAssert.True(md.Contains("## Provenance") && md.Contains("| Run id |") && md.Contains("## Dimensions") && md.Contains("## Usage and cost"), "sections missing");
                    GAssert.True(md.StartsWith("# Waffle report", StringComparison.Ordinal), "complete report starts with the title");
                }),
                GFixtures.Sync(M, "IncompleteBanner", "Incomplete banner comes first", () =>
                {
                    EvaluationReport r = Sample();
                    r.Complete = false;
                    r.IncompleteReason = "error rate 12% above 5%";
                    GAssert.True(MarkdownReportWriter.Render(r).StartsWith("**INCOMPLETE RUN: error rate 12% above 5%", StringComparison.Ordinal), "banner not first");
                }),
                GFixtures.Sync(M, "NoEmDash", "No em dash anywhere in generated text", () =>
                {
                    EvaluationReport r = Sample();
                    r.Cases[0].Trials[0].Checks[3].Evidence = "used \u2014 here";
                    r.Warnings.Add("a \u2014 b");
                    GAssert.True(!MarkdownReportWriter.Render(r).Contains('\u2014'), "em dash in markdown");
                }),
                GFixtures.Sync(M, "StrengthsMatchCounts", "Strengths and weaknesses match the counts", () =>
                {
                    List<CaseResult> cases = GReports.Many("output", "output.json", "standard", Enumerable.Repeat(1.0, 30).ToArray());
                    cases.AddRange(GReports.Many("reasoning", "reasoning.grid", "standard", Enumerable.Repeat(0.25, 30).ToArray()));
                    EvaluationReport r = GReports.Report(cases, "m");
                    GAssert.True(r.Strengths.Contains("Strong: output.json. 30 of 30 cases fully compliant (High)."), "strengths: " + String.Join(" / ", r.Strengths));
                    GAssert.True(r.Weaknesses.Exists(w => w.StartsWith("Weak: reasoning.grid. Score 0.25; 0 of 30 cases fully compliant", StringComparison.Ordinal)), "weaknesses: " + String.Join(" / ", r.Weaknesses));
                    string md = MarkdownReportWriter.Render(r);
                    GAssert.True(md.Contains("Strong: output.json.") && md.Contains("Worst cases:"), "markdown lists them");
                }),
                GFixtures.Sync(M, "PipesEscaped", "Pipes in cells are escaped", () =>
                {
                    EvaluationReport r = Sample();
                    r.Subject.Model = "a|b";
                    GAssert.True(MarkdownReportWriter.Render(r).Contains("a\\|b"), "pipe not escaped");
                })
            }, null, null);
        }

        /// <summary>
        /// A small scored sample report with a transcript.
        /// </summary>
        /// <returns>Report.</returns>
        public static EvaluationReport Sample()
        {
            List<CaseResult> cases = new List<CaseResult> { GReports.Case("instructions.capacity/20/v2", "instructions", "instructions.capacity", "trap", 0.75, 1.0) };
            cases.AddRange(GReports.Many("instructions", "instructions.negative", "standard", 1, 0.5, 1));
            EvaluationReport r = GReports.Report(cases, "qwen3.8:27b");
            cases[0].Trials[0].TranscriptRef = "t-1";
            TrialTranscript t = new TrialTranscript();
            t.Sessions.Add(new SessionTranscript { TurnResponses = new List<string> { "hello" }, Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "hi" } } });
            r.Transcripts["t-1"] = new TranscriptRecord { CaseId = cases[0].CaseId, Trial = 1, Transcript = t };
            return r;
        }

        private static string? FindSchema()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                DirectoryInfo? d = new DirectoryInfo(start);
                while (d != null)
                {
                    string p = Path.Combine(d.FullName, "schemas", "waffle-report-1.1.schema.json");
                    if (File.Exists(p)) return p;
                    d = d.Parent;
                }
            }
            return null;
        }

        private static void Walk(JsonElement root, JsonElement schema, JsonElement value, string path, List<string> problems)
        {
            JsonElement el;
            if (schema.TryGetProperty("anyOf", out el))
            {
                if (value.ValueKind == JsonValueKind.Null) return;
                foreach (JsonElement branch in el.EnumerateArray())
                {
                    JsonElement r;
                    if (branch.TryGetProperty("$ref", out r)) Walk(root, branch, value, path, problems);
                }
                return;
            }
            if (schema.TryGetProperty("$ref", out el))
            {
                string r = el.GetString() ?? "";
                JsonElement target = root.GetProperty("$defs").GetProperty(r.Substring("#/$defs/".Length));
                Walk(root, target, value, path, problems);
                return;
            }
            if (value.ValueKind == JsonValueKind.Object)
            {
                if (schema.TryGetProperty("required", out el))
                    foreach (JsonElement req in el.EnumerateArray())
                    {
                        JsonElement tmp;
                        if (!value.TryGetProperty(req.GetString() ?? "", out tmp)) problems.Add(path + " missing " + req.GetString());
                    }
                if (schema.TryGetProperty("properties", out el))
                {
                    foreach (JsonProperty p in value.EnumerateObject())
                    {
                        JsonElement ps;
                        if (el.TryGetProperty(p.Name, out ps)) Walk(root, ps, p.Value, path + "." + p.Name, problems);
                        else if (schema.TryGetProperty("additionalProperties", out JsonElement ap) && ap.ValueKind == JsonValueKind.False) problems.Add(path + " has undeclared " + p.Name);
                        else if (schema.TryGetProperty("additionalProperties", out JsonElement aps) && aps.ValueKind == JsonValueKind.Object) Walk(root, aps, p.Value, path + "." + p.Name, problems);
                    }
                }
                else if (schema.TryGetProperty("additionalProperties", out el) && el.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty p in value.EnumerateObject()) Walk(root, el, p.Value, path + "." + p.Name, problems);
                }
            }
            else if (value.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out el))
            {
                int i = 0;
                foreach (JsonElement item in value.EnumerateArray()) Walk(root, el, item, path + "[" + i++ + "]", problems);
            }
        }
    }
}

namespace Test.Shared.Configuration
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Reporting;

    /// <summary>
    /// Run profile parsing, round trips, precedence, origins, the shipped profiles and the JSON schema.
    /// </summary>
    public static class RunProfileTests
    {
        private const string _Suite = "RunProfiles";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Run profiles", new List<TestCaseDescriptor>
            {
                Case("Minimal", "A profile with only a name parses, and comments and trailing commas are allowed", Minimal),
                Case("ProblemPaths", "Each kind of mistake is reported with its JSON path", ProblemPaths),
                Case("AllProblems", "Every problem of a profile is reported at once", AllProblems),
                Case("NotJson", "Text that is not a JSON object is one clear error", NotJson),
                Case("EverySettingEveryPlace", "Every setting is accepted exactly at the steps and scopes the catalog lists", EverySettingEveryPlace),
                Case("OutOfRangePaths", "Every numeric setting outside its range is reported at its path", OutOfRangePaths),
                Case("RoundTrip", "A profile with every setting at every scope survives writing and reading", RoundTrip),
                Case("ReportConverter", "A profile inside a report is written in the file format and reads back", ReportConverter),
                Case("Precedence", "For every setting the narrowest given value wins, with its origin", Precedence),
                Case("RequestPrecedence", "A request value replaces run and step values, and narrower scopes still win", RequestPrecedence),
                Case("TargetsAgainstVariants", "The narrower of case targets and fixed variants applies", TargetsAgainstVariants),
                Case("StepDefaults", "Judging keeps the judge's own retries, and pack trials that time out fail", StepDefaults),
                Case("ListsAreCopied", "Resolved lists are not shared with the profile", ListsAreCopied),
                Case("ValidateInCode", "Validate finds values and scopes that do not belong in a profile built in code", ValidateInCode),
                Case("ResolvedTable", "Rows hold the value, its origin and what it replaces, and the narrowest row is found", ResolvedTable),
                Case("Shipped", "Every shipped profile parses, has its file's name and a description, and matches the schema", Shipped),
                Case("ShippedDepths", "The quick, standard and thorough profiles equal the depths of the same name", ShippedDepths),
                new TestCaseDescriptor(_Suite, "Documentation", "docs/RUN_PROFILES.md has every setting with its range, default and scopes, and its example plans", DocumentationAsync),
                Case("SchemaMatchesCatalog", "The JSON schema lists the same settings, places, ranges and choices as the catalog", SchemaMatchesCatalog),
                new TestCaseDescriptor(_Suite, "Files", "Profile files are read, and a missing or invalid file is a configuration error", FilesAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }

        private static void Minimal()
        {
            RunProfile p = RunProfileJson.Parse("{ // a comment\n \"$schema\": \"x\", \"name\": \"tiny\", }");
            CoreAssert.Equal("tiny", p.Name, "name");
            CoreAssert.Equal("1.0", p.SchemaVersion, "schema version");
            CoreAssert.True(p.Selection == null && p.Description == null && p.Steps.Count == 0 && !RunProfileJson.HasValues(p.Defaults), "nothing else is set");
        }

        private static void Problem(string json, string path, string text)
        {
            List<string> problems = new List<string>();
            RunProfileJson.TryParse(json, problems);
            CoreAssert.True(problems.Count == 1 && problems[0].StartsWith(path + ":", StringComparison.Ordinal) && problems[0].Contains(text, StringComparison.Ordinal),
                json + " should give '" + path + ": ..." + text + "' but gave: " + String.Join(" / ", problems));
            WaffleConfigurationException ex = CoreAssert.Throws<WaffleConfigurationException>(() => RunProfileJson.Parse(json), json);
            CoreAssert.True(ex.Message.Contains(problems[0], StringComparison.Ordinal), "the exception carries the problem: " + ex.Message);
        }

        private static string Doc(string rest)
        {
            return "{\"name\":\"t\"," + rest + "}";
        }

        private static void ProblemPaths()
        {
            Problem("{}", "$.name", "is required");
            Problem("{\"name\":\" \"}", "$.name", "is required");
            Problem(Doc("\"schemaVersion\":\"2.0\""), "$.schemaVersion", "1.0");
            Problem(Doc("\"schemaVersion\":1"), "$.schemaVersion", "1.0");
            Problem(Doc("\"description\":5"), "$.description", "text");
            Problem(Doc("\"selection\":\"quick\""), "$.selection", "list");
            Problem(Doc("\"selection\":[]"), "$.selection", "list");
            Problem(Doc("\"selection\":[\"quick\",\" \"]"), "$.selection", "list");
            Problem(Doc("\"extra\":1"), "$.extra", "unknown property");
            Problem(Doc("\"defaults\":[]"), "$.defaults", "object");
            Problem(Doc("\"defaults\":{\"trails\":3}"), "$.defaults.trails", "unknown setting");
            Problem(Doc("\"defaults\":{\"trials\":\"3\"}"), "$.defaults.trials", "whole number");
            Problem(Doc("\"defaults\":{\"trials\":2.5}"), "$.defaults.trials", "whole number");
            Problem(Doc("\"defaults\":{\"seed\":3000000000}"), "$.defaults.seed", "out of range");
            Problem(Doc("\"defaults\":{\"temperature\":\"hot\"}"), "$.defaults.temperature", "number");
            Problem(Doc("\"defaults\":{\"streaming\":true}"), "$.defaults.streaming", "text");
            Problem(Doc("\"defaults\":{\"streaming\":\"maybe\"}"), "$.defaults.streaming", "off");
            Problem(Doc("\"defaults\":{\"captureContent\":\"yes\"}"), "$.defaults.captureContent", "true or false");
            Problem(Doc("\"defaults\":{\"inputTokens\":4000}"), "$.defaults.inputTokens", "list");
            Problem(Doc("\"defaults\":{\"inputTokens\":[\"a\"]}"), "$.defaults.inputTokens", "list");
            Problem(Doc("\"defaults\":{\"enabled\":false}"), "$.defaults.enabled", "cannot be set here");
            Problem(Doc("\"defaults\":{\"votes\":4}"), "$.defaults.votes", "odd");
            Problem(Doc("\"defaults\":{\"limits\":{\"maxTokens\":0}}"), "$.defaults.limits.maxTokens", "");
            Problem(Doc("\"defaults\":{\"limits\":{\"tokens\":5}}"), "$.defaults.limits.tokens", "unknown setting");
            Problem(Doc("\"defaults\":{\"limits\":7}"), "$.defaults.limits", "unknown setting");
            Problem(Doc("\"steps\":[]"), "$.steps", "object");
            Problem(Doc("\"steps\":{\"cooking\":{}}"), "$.steps.cooking", "unknown step");
            Problem(Doc("\"steps\":{\"behavior\":3}"), "$.steps.behavior", "object");
            Problem(Doc("\"steps\":{\"behavior\":{\"votes\":3}}"), "$.steps.behavior.votes", "judging");
            Problem(Doc("\"steps\":{\"behavior\":{\"runTimeoutSeconds\":3}}"), "$.steps.behavior.runTimeoutSeconds", "cannot be set here");
            Problem(Doc("\"steps\":{\"behavior\":{\"probes\":{}}}"), "$.steps.behavior.probes", "unknown setting");
            Problem(Doc("\"steps\":{\"behavior\":{\"dimensions\":[]}}"), "$.steps.behavior.dimensions", "object");
            Problem(Doc("\"steps\":{\"behavior\":{\"dimensions\":{\"code\":1}}}"), "$.steps.behavior.dimensions['code']", "object");
            Problem(Doc("\"steps\":{\"behavior\":{\"dimensions\":{\" \":{}}}}"), "$.steps.behavior.dimensions", "empty");
            Problem(Doc("\"steps\":{\"behavior\":{\"dimensions\":{\"code\":{\"trials\":0}}}}"), "$.steps.behavior.dimensions['code'].trials", "1");
            Problem(Doc("\"steps\":{\"behavior\":{\"templates\":{\"a.b\":{\"minCases\":5}}}}"), "$.steps.behavior.templates['a.b'].minCases", "cannot be set here");
            Problem(Doc("\"steps\":{\"judging\":{\"subDimensions\":{\"a.b\":{\"trials\":5}}}}"), "$.steps.judging.subDimensions['a.b'].trials", "behavior");
            Problem(Doc("\"steps\":{\"packs\":{\"tasks\":{\"p/t\":{\"trialTimeoutSeconds\":0}}}}"), "$.steps.packs.tasks['p/t'].trialTimeoutSeconds", "1");
        }

        private static void AllProblems()
        {
            List<string> problems = new List<string>();
            RunProfileJson.TryParse("{\"defaults\":{\"trials\":0,\"what\":1},\"steps\":{\"behavior\":{\"dimensions\":{\"code\":{\"trials\":99}}},\"x\":{}}}", problems);
            foreach (string path in new[] { "$.name:", "$.defaults.trials:", "$.defaults.what:", "$.steps.behavior.dimensions['code'].trials:", "$.steps.x:" })
                CoreAssert.Equal(1, problems.Count(p => p.StartsWith(path, StringComparison.Ordinal)), path + " in " + String.Join(" / ", problems));
            CoreAssert.Equal(5, problems.Count, "problems");
        }

        private static void NotJson()
        {
            foreach (string? text in new string?[] { null, "", "  ", "{", "[]", "3", "null", "{\"name\":\"a\"} x" })
            {
                List<string> problems = new List<string>();
                CoreAssert.True(RunProfileJson.TryParse(text, problems) == null && problems.Count == 1, "'" + text + "' gave " + problems.Count + " problems");
            }
        }

        internal static object Sample(RunSettingDescriptor d, int n)
        {
            switch (d.Type)
            {
                case SettingValueTypeEnum.Boolean: return n % 2 == 1;
                case SettingValueTypeEnum.IntegerList: return new List<int> { n, n + 1 };
                case SettingValueTypeEnum.Text: return d.AllowedValues.Count > 0 ? d.AllowedValues[n % d.AllowedValues.Count] : "text" + n;
                case SettingValueTypeEnum.Number:
                    if (d.Name == "limits.maxCostUsd") return n + 0.5m;
                    return Math.Min(d.Maximum ?? 1, n / 10.0);
                default:
                    if (d.Name.StartsWith("limits.", StringComparison.Ordinal)) return (long)n;
                    if (d.Name == "votes") return n * 2 + 1;
                    return d.Minimum > 1000 ? (int)d.Minimum!.Value + n : n;
            }
        }

        private static string Json(object value)
        {
            if (value is List<int> list) return "[" + String.Join(",", list) + "]";
            if (value is string s) return "\"" + s + "\"";
            if (value is bool b) return b ? "true" : "false";
            return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)!;
        }

        private static string Property(RunSettingDescriptor d, object value)
        {
            return d.Name.StartsWith("limits.", StringComparison.Ordinal) ? "{\"limits\":{\"" + d.Name.Substring(7) + "\":" + Json(value) + "}}" : "{\"" + d.Name + "\":" + Json(value) + "}";
        }

        private static readonly SettingScopeEnum[] _Named = { SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe, SettingScopeEnum.Pack, SettingScopeEnum.Task };

        private static void EverySettingEveryPlace()
        {
            int accepted = 0;
            int refused = 0;
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                object value = Sample(d, 1);
                List<string> problems = new List<string>();
                RunProfile? p = RunProfileJson.TryParse(Doc("\"defaults\":" + Property(d, value)), problems);
                CoreAssert.Equal(d.Scopes.Contains(SettingScopeEnum.Run), problems.Count == 0, d.Name + " in defaults: " + String.Join(" / ", problems));
                if (problems.Count == 0) CoreAssert.Equal(RunSettingDescriptor.Format(value), RunSettingDescriptor.Format(d.Get(p!.Defaults)!), d.Name);
                foreach (RunStepEnum step in Enum.GetValues<RunStepEnum>())
                {
                    problems.Clear();
                    RunProfileJson.TryParse(Doc("\"steps\":{\"" + RunProfileResolver.StepName(step) + "\":" + Property(d, value) + "}"), problems);
                    bool allowed = d.Steps.Contains(step) && d.Scopes.Contains(SettingScopeEnum.Step);
                    CoreAssert.Equal(allowed, problems.Count == 0, d.Name + " at step " + step);
                    foreach (SettingScopeEnum scope in _Named)
                    {
                        string? property = RunProfileJson.ScopeProperty(step, scope);
                        if (property == null) continue;
                        problems.Clear();
                        p = RunProfileJson.TryParse(Doc("\"steps\":{\"" + RunProfileResolver.StepName(step) + "\":{\"" + property + "\":{\"n\":" + Property(d, value) + "}}}"), problems);
                        allowed = d.Steps.Contains(step) && d.Scopes.Contains(scope);
                        CoreAssert.Equal(allowed, problems.Count == 0, d.Name + " at " + step + " " + scope + ": " + String.Join(" / ", problems));
                        if (allowed)
                        {
                            accepted++;
                            CoreAssert.Equal(RunSettingDescriptor.Format(value), RunSettingDescriptor.Format(d.Get(p!.Steps[step].Find(scope, "n")!)!), d.Name + " at " + step + " " + scope);
                        }
                        else refused++;
                    }
                }
            }
            CoreAssert.True(accepted > 100 && refused > 50, "accepted " + accepted + ", refused " + refused);
        }

        private static void OutOfRangePaths()
        {
            int tested = 0;
            foreach (RunSettingDescriptor d in RunSettingCatalog.All.Where(x => x.Minimum != null))
            {
                foreach (double bad in new double[] { d.Minimum!.Value - 1, d.Maximum!.Value + 1 })
                {
                    string number = bad.ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
                    string text = d.Type == SettingValueTypeEnum.IntegerList ? "[" + number + "]" : number;
                    string json = d.Name.StartsWith("limits.", StringComparison.Ordinal) ? "{\"limits\":{\"" + d.Name.Substring(7) + "\":" + text + "}}" : "{\"" + d.Name + "\":" + text + "}";
                    List<string> problems = new List<string>();
                    RunProfileJson.TryParse(Doc("\"defaults\":" + json), problems);
                    CoreAssert.True(problems.Count == 1 && problems[0].StartsWith("$.defaults." + d.Name + ":", StringComparison.Ordinal), d.Name + " = " + number + " gave: " + String.Join(" / ", problems));
                    tested++;
                }
            }
            CoreAssert.True(tested > 60, "tested " + tested);
        }

        private static RunProfile Everything()
        {
            RunProfile p = new RunProfile { Name = "everything", Description = "All of it", Selection = new List<string> { "code", "honesty" } };
            int n = 1;
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                if (d.Scopes.Contains(SettingScopeEnum.Run)) d.Set(p.Defaults, Sample(d, n++ % 7 + 1));
                foreach (RunStepEnum step in d.Steps)
                {
                    if (d.Scopes.Contains(SettingScopeEnum.Step)) d.Set(p.Step(step).Settings, Sample(d, n++ % 7 + 1));
                    foreach (SettingScopeEnum scope in _Named)
                        if (d.Scopes.Contains(scope) && RunProfileJson.ScopeProperty(step, scope) != null) d.Set(p.Step(step).For(scope, "name 'x' \"y\""), Sample(d, n++ % 7 + 1));
                }
            }
            return p;
        }

        private static void RoundTrip()
        {
            RunProfile p = Everything();
            foreach (bool indented in new[] { true, false })
            {
                string json = RunProfileJson.Serialize(p, indented);
                RunProfile back = RunProfileJson.Parse(json);
                CoreAssert.Equal(json, RunProfileJson.Serialize(back, indented), "text after a round trip");
                CoreAssert.Equal(4, back.Steps.Count, "steps");
                foreach (RunSettingDescriptor d in RunSettingCatalog.All.Where(x => x.Scopes.Contains(SettingScopeEnum.Run)))
                    CoreAssert.Equal(RunSettingDescriptor.Format(d.Get(p.Defaults)!), RunSettingDescriptor.Format(d.Get(back.Defaults)!), d.Name);
            }
            CoreAssert.Equal(0, RunProfileJson.Validate(p).Count, "problems of a profile with every setting");
        }

        private static void ReportConverter()
        {
            EvaluationReport report = new EvaluationReport { RunId = "wfr_x", Profile = Everything() };
            EvaluationReport back = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report));
            CoreAssert.Equal(RunProfileJson.Serialize(report.Profile), RunProfileJson.Serialize(back.Profile!), "profile in a report");
            string broken = JsonReportWriter.Serialize(new EvaluationReport { RunId = "wfr_x" }).Replace("\"profile\": null", "\"profile\": {\"name\":\"x\",\"defaults\":{\"trials\":0}}", StringComparison.Ordinal);
            ReportFormatException ex = CoreAssert.Throws<ReportFormatException>(() => JsonReportWriter.Deserialize(broken), "invalid profile in a report");
            CoreAssert.True(ex.Message.Contains("$.defaults.trials", StringComparison.Ordinal), ex.Message);
        }

        private static List<SettingScopeRef> Scopes(RunStepEnum step)
        {
            if (step == RunStepEnum.Performance) return new List<SettingScopeRef> { new SettingScopeRef(SettingScopeEnum.Probe, "p") };
            return step == RunStepEnum.Packs ? RunProfileResolver.TaskScopes("k", "t") : RunProfileResolver.CaseScopes("d", "s", "t");
        }

        private static void Precedence()
        {
            int checks = 0;
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
                foreach (RunStepEnum step in d.Steps)
                {
                    RunProfile p = new RunProfile { Name = "p" };
                    // Text settings with two choices need neighbours to differ, which n and n + 1 always do.
                    int n = 1;
                    CheckResolved(p, null, d, step, BuiltInDefaults.Value(d, step), "default");
                    if (d.Scopes.Contains(SettingScopeEnum.Run))
                    {
                        d.Set(p.Defaults, Sample(d, ++n));
                        CheckResolved(p, null, d, step, Sample(d, n), "run");
                        checks++;
                    }
                    if (d.Scopes.Contains(SettingScopeEnum.Step))
                    {
                        d.Set(p.Step(step).Settings, Sample(d, ++n));
                        CheckResolved(p, null, d, step, Sample(d, n), "step " + RunProfileResolver.StepName(step));
                        checks++;
                    }
                    foreach (SettingScopeRef scope in Scopes(step).Where(s => d.Scopes.Contains(s.Scope)))
                    {
                        d.Set(p.Step(step).For(scope.Scope, scope.Name), Sample(d, ++n));
                        d.Set(p.Step(step).For(scope.Scope, "other"), Sample(d, n + 1));
                        CheckResolved(p, null, d, step, Sample(d, n), ResolvedSettingTable.ScopeName(scope.Scope) + " " + scope.Name);
                        checks++;
                    }
                }
            CoreAssert.True(checks > 250, "precedence checks: " + checks);
        }

        private static void CheckResolved(RunProfile p, RunSettings? request, RunSettingDescriptor d, RunStepEnum step, object? expected, string origin)
        {
            ResolvedSettings r = RunProfileResolver.Resolve(p, request, step, Scopes(step));
            object? actual = d.Get(r.Values);
            string what = d.Name + " at " + step + " from " + origin;
            CoreAssert.Equal(expected == null ? "null" : RunSettingDescriptor.Format(expected), actual == null ? "null" : RunSettingDescriptor.Format(actual), what);
            CoreAssert.Equal(origin, r.Origins[d.Name].ToString(), what + " origin");
        }

        private static void RequestPrecedence()
        {
            foreach (RunSettingDescriptor d in RunSettingCatalog.All.Where(x => x.Scopes.Contains(SettingScopeEnum.Run)))
                foreach (RunStepEnum step in d.Steps)
                {
                    RunProfile p = new RunProfile { Name = "p" };
                    d.Set(p.Defaults, Sample(d, 2));
                    if (d.Scopes.Contains(SettingScopeEnum.Step)) d.Set(p.Step(step).Settings, Sample(d, 3));
                    RunSettings request = new RunSettings();
                    d.Set(request, Sample(d, 4));
                    CheckResolved(p, request, d, step, Sample(d, 4), "request");
                    SettingScopeRef? narrow = Scopes(step).FirstOrDefault(s => d.Scopes.Contains(s.Scope));
                    if (narrow == null) continue;
                    d.Set(p.Step(step).For(narrow.Scope, narrow.Name), Sample(d, 5));
                    CheckResolved(p, request, d, step, Sample(d, 5), ResolvedSettingTable.ScopeName(narrow.Scope) + " " + narrow.Name);
                }
        }

        private static ResolvedSettings Behavior(RunProfile p, RunSettings? request)
        {
            return RunProfileResolver.Resolve(p, request, RunStepEnum.Behavior, RunProfileResolver.CaseScopes("d", "s", "t"));
        }

        private static void TargetsAgainstVariants()
        {
            RunProfile p = new RunProfile { Name = "p" };
            p.Defaults.Variants = 2;
            CoreAssert.Equal(2, Behavior(p, null).Values.Variants ?? 0, "variants alone");
            p.Step(RunStepEnum.Behavior).Settings.MinCases = 40;
            CoreAssert.True(Behavior(p, null).Values.Variants == null, "a step target replaces run variants");
            CoreAssert.Equal("step behavior", Behavior(p, null).Origins["variants"].ToString(), "origin says what removed the variants");
            CoreAssert.Equal(5, Behavior(p, new RunSettings { Variants = 5 }).Values.Variants ?? 0, "request variants replace the step target");
            p.Step(RunStepEnum.Behavior).For(SettingScopeEnum.Dimension, "d").MinCases = 7;
            CoreAssert.True(Behavior(p, new RunSettings { Variants = 5 }).Values.Variants == null, "a dimension target replaces request variants");
            p.Step(RunStepEnum.Behavior).For(SettingScopeEnum.Template, "t").Variants = 3;
            CoreAssert.Equal(3, Behavior(p, new RunSettings { Variants = 5 }).Values.Variants ?? 0, "template variants replace the dimension target");
            RunProfile same = new RunProfile { Name = "p" };
            same.Defaults.Variants = 2;
            same.Defaults.MinCases = 9;
            CoreAssert.Equal(2, Behavior(same, null).Values.Variants ?? 0, "variants win in the same place");
            same.Step(RunStepEnum.Behavior).For(SettingScopeEnum.SubDimension, "s").MinCasesPerSubDimension = 4;
            CoreAssert.True(Behavior(same, null).Values.Variants == null, "a sub-dimension target replaces run variants");
        }

        private static void StepDefaults()
        {
            ResolvedSettings judging = RunProfileResolver.Resolve(null, null, RunStepEnum.Judging, null);
            CoreAssert.True(judging.Values.MaxRetries == null && judging.Values.RetryBaseDelayMs == null, "judging retries stay with the judge");
            CoreAssert.Equal(4, RunProfileResolver.Resolve(null, null, RunStepEnum.Behavior, null).Values.MaxRetries ?? -1, "behavior retries");
            CoreAssert.Equal("fail", RunProfileResolver.Resolve(null, null, RunStepEnum.Packs, null).Values.OnTrialTimeout ?? "", "packs");
            CoreAssert.Equal("error", RunProfileResolver.Resolve(null, null, RunStepEnum.Behavior, null).Values.OnTrialTimeout ?? "", "behavior");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => RunProfileResolver.Resolve(null, null, (RunStepEnum)99, null), "unknown step");
            CoreAssert.Throws<ArgumentException>(() => RunProfileResolver.Resolve(new RunProfile { Name = "p", Steps = { { RunStepEnum.Behavior, new StepProfile() } } }, null, RunStepEnum.Behavior, new List<SettingScopeRef> { null! }), "null scope");
        }

        private static void ListsAreCopied()
        {
            RunProfile p = new RunProfile { Name = "p" };
            p.Defaults.InputTokens = new List<int> { 1, 2 };
            ResolvedSettings r = RunProfileResolver.Resolve(p, null, RunStepEnum.Performance, null);
            r.Values.InputTokens!.Add(3);
            CoreAssert.Equal(2, p.Defaults.InputTokens!.Count, "the profile's list");
        }

        private static void ValidateInCode()
        {
            RunProfile p = new RunProfile { Name = "p" };
            p.Defaults.Enabled = false;
            p.Step(RunStepEnum.Behavior).For(SettingScopeEnum.Probe, "x").Trials = 2;
            p.Step(RunStepEnum.Judging).For(SettingScopeEnum.Dimension, "x").Trials = 2;
            List<string> problems = RunProfileJson.Validate(p);
            CoreAssert.True(problems.Any(x => x.StartsWith("$.defaults.enabled:", StringComparison.Ordinal)), String.Join(" / ", problems));
            CoreAssert.True(problems.Any(x => x.StartsWith("$.steps.behavior:", StringComparison.Ordinal) && x.Contains("probe", StringComparison.Ordinal)), String.Join(" / ", problems));
            CoreAssert.True(problems.Any(x => x.StartsWith("$.steps.judging.dimensions['x'].trials:", StringComparison.Ordinal)), String.Join(" / ", problems));
            CoreAssert.Throws<ArgumentNullException>(() => RunProfileJson.Validate(null!), "null");
        }

        private static void ResolvedTable()
        {
            RunProfile p = new RunProfile { Name = "p" };
            p.Defaults.Trials = 4;
            p.Step(RunStepEnum.Behavior).For(SettingScopeEnum.Dimension, "d").Trials = 6;
            p.Step(RunStepEnum.Behavior).For(SettingScopeEnum.Template, "t").Trials = 4;
            List<SettingScopeRef> scopes = RunProfileResolver.CaseScopes("d", "s", "t");
            ResolvedSettings all = RunProfileResolver.Resolve(p, null, RunStepEnum.Behavior, null);
            List<ResolvedSettingInfo> rows = ResolvedSettingTable.StepRows(RunStepEnum.Behavior, all);
            ResolvedSettings before = all;
            for (int i = 0; i < 3; i++)
            {
                ResolvedSettings next = RunProfileResolver.Resolve(p, null, RunStepEnum.Behavior, scopes.Take(i + 1).ToList());
                rows.AddRange(ResolvedSettingTable.ScopeRows(RunStepEnum.Behavior, scopes[i], before, next));
                before = next;
            }
            CoreAssert.Equal(RunSettingCatalog.All.Count(d => d.Steps.Contains(RunStepEnum.Behavior)) + 2, rows.Count, "rows: every step setting, one dimension value, one template value");
            ResolvedSettingInfo wide = ResolvedSettingTable.Find(rows, RunStepEnum.Behavior, "trials", null, null, null)!;
            CoreAssert.True(wide.Value == "4" && wide.Origin == "run" && wide.Replaces == "3" && wide.Scope == null, wide.ToString() + " replaces " + wide.Replaces);
            ResolvedSettingInfo dim = ResolvedSettingTable.Find(rows, RunStepEnum.Behavior, "trials", "d", "s", null)!;
            CoreAssert.True(dim.Value == "6" && dim.Origin == "dimension d" && dim.Replaces == "4" && dim.Where() == "behavior dimension d", dim.ToString());
            CoreAssert.Equal("4", ResolvedSettingTable.Find(rows, RunStepEnum.Behavior, "trials", "d", "s", "t")!.Value ?? "", "template");
            CoreAssert.Equal("4", ResolvedSettingTable.Find(rows, RunStepEnum.Behavior, "trials", "elsewhere", null, null)!.Value ?? "", "another dimension");
            CoreAssert.True(ResolvedSettingTable.Find(rows, RunStepEnum.Judging, "trials", null, null, null) == null, "no rows of another step");
        }

        private static void Shipped()
        {
            using (JsonDocument schema = JsonDocument.Parse(SchemaText()))
            {
                CoreAssert.Equal("packs, performance, quick, ranking, standard, thorough", String.Join(", ", RunProfileLibrary.Names.OrderBy(n => n, StringComparer.Ordinal)), "names");
                foreach (string name in RunProfileLibrary.Names)
                {
                    RunProfile p = RunProfileLibrary.Get(name)!;
                    CoreAssert.Equal(name, p.Name, "name");
                    CoreAssert.True(!String.IsNullOrWhiteSpace(p.Description), name + " has a description");
                    using (JsonDocument doc = JsonDocument.Parse(RunProfileLibrary.Text(name)!)) Conforms(schema.RootElement, schema.RootElement, doc.RootElement, name);
                }
                // The checker itself must be able to fail.
                using (JsonDocument bad = JsonDocument.Parse("{\"name\":\"x\",\"defaults\":{\"trails\":1}}"))
                    CoreAssert.Throws<InvalidOperationException>(() => Conforms(schema.RootElement, schema.RootElement, bad.RootElement, "bad"), "a misspelled setting");
            }
            CoreAssert.True(RunProfileLibrary.Get("nothing") == null, "an unknown name");
        }

        private static void ShippedDepths()
        {
            foreach (string depth in new[] { "quick", "standard", "thorough" })
            {
                ResolvedSettings r = RunProfileResolver.Resolve(RunProfileLibrary.Get(depth), null, RunStepEnum.Behavior, null);
                Waffle.Cases.CaseTargets t = Waffle.Cases.CaseTargets.ForDepth(depth);
                CoreAssert.Equal(t.MinPerDimension, r.Values.MinCases ?? -1, depth + " cases");
                CoreAssert.Equal(t.MinPerSubDimension, r.Values.MinCasesPerSubDimension ?? -1, depth + " cases per sub-dimension");
                CoreAssert.Equal(Waffle.Cases.CaseTargets.TrialsForDepth(depth), r.Values.Trials ?? -1, depth + " trials");
            }
        }

        private static string SchemaText()
        {
            return File.ReadAllText(Path.Combine(RepoPaths.FindRoot()!, "schemas", "waffle-run-profile-1.0.schema.json"));
        }

        private static void Conforms(JsonElement root, JsonElement schema, JsonElement value, string path)
        {
            JsonElement e;
            if (schema.TryGetProperty("$ref", out e)) schema = root.GetProperty("$defs").GetProperty(e.GetString()!.Substring("#/$defs/".Length));
            if (value.ValueKind != JsonValueKind.Object || !schema.TryGetProperty("properties", out JsonElement properties))
            {
                if (value.ValueKind == JsonValueKind.Object && schema.TryGetProperty("additionalProperties", out e))
                    foreach (JsonProperty p in value.EnumerateObject()) Conforms(root, e, p.Value, path + "." + p.Name);
                return;
            }
            foreach (JsonProperty p in value.EnumerateObject())
            {
                if (!properties.TryGetProperty(p.Name, out e)) throw new InvalidOperationException(path + "." + p.Name + " is not in the schema.");
                Conforms(root, e, p.Value, path + "." + p.Name);
            }
        }

        private static void SchemaMatchesCatalog()
        {
            using (JsonDocument doc = JsonDocument.Parse(SchemaText()))
            {
                JsonElement root = doc.RootElement;
                JsonElement defs = root.GetProperty("$defs");
                CoreAssert.Equal(String.Join(",", RunSettingCatalog.All.Select(d => d.Name)), String.Join(",", defs.EnumerateObject().Select(p => p.Name)), "settings");
                foreach (RunSettingDescriptor d in RunSettingCatalog.All)
                {
                    JsonElement s = defs.GetProperty(d.Name);
                    CoreAssert.Equal(d.Description, s.GetProperty("description").GetString()!, d.Name + " description");
                    JsonElement range = d.Type == SettingValueTypeEnum.IntegerList ? s.GetProperty("items") : s;
                    if (d.Minimum != null) CoreAssert.Equal(d.Minimum.Value, range.GetProperty("minimum").GetDouble(), d.Name + " minimum");
                    if (d.Maximum != null) CoreAssert.Equal(d.Maximum.Value, range.GetProperty("maximum").GetDouble(), d.Name + " maximum");
                    string type = d.Type == SettingValueTypeEnum.Integer ? "integer" : d.Type == SettingValueTypeEnum.Number ? "number" : d.Type == SettingValueTypeEnum.Boolean ? "boolean" : d.Type == SettingValueTypeEnum.IntegerList ? "array" : "string";
                    CoreAssert.Equal(type, s.GetProperty("type")[0].GetString()!, d.Name + " type");
                    string allowed = s.TryGetProperty("enum", out JsonElement choices) ? String.Join(",", choices.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString())) : "";
                    CoreAssert.Equal(String.Join(",", d.AllowedValues), allowed, d.Name + " choices");
                }
                JsonElement top = root.GetProperty("properties");
                Place(top.GetProperty("defaults"), d => d.Scopes.Contains(SettingScopeEnum.Run), new List<string>(), "defaults");
                foreach (RunStepEnum step in Enum.GetValues<RunStepEnum>())
                {
                    JsonElement s = top.GetProperty("steps").GetProperty("properties").GetProperty(RunProfileResolver.StepName(step));
                    List<string> scopeNames = _Named.Select(x => RunProfileJson.ScopeProperty(step, x)).Where(x => x != null).Select(x => x!).ToList();
                    Place(s, d => d.Steps.Contains(step) && d.Scopes.Contains(SettingScopeEnum.Step), scopeNames, step.ToString());
                    foreach (SettingScopeEnum scope in _Named.Where(x => RunProfileJson.ScopeProperty(step, x) != null))
                        Place(s.GetProperty("properties").GetProperty(RunProfileJson.ScopeProperty(step, scope)!).GetProperty("additionalProperties"), d => d.Steps.Contains(step) && d.Scopes.Contains(scope), new List<string>(), step + " " + scope);
                }
            }
        }

        private static void Place(JsonElement schema, Func<RunSettingDescriptor, bool> allowed, List<string> scopeNames, string what)
        {
            CoreAssert.True(schema.GetProperty("additionalProperties").ValueKind == JsonValueKind.False, what + " refuses unknown settings");
            List<string> actual = new List<string>();
            foreach (JsonProperty p in schema.GetProperty("properties").EnumerateObject())
            {
                if (p.Name == "limits") actual.AddRange(p.Value.GetProperty("properties").EnumerateObject().Select(l => "limits." + l.Name));
                else if (!scopeNames.Contains(p.Name)) actual.Add(p.Name);
            }
            CoreAssert.True(scopeNames.All(n => schema.GetProperty("properties").TryGetProperty(n, out _)), what + " has its scopes");
            CoreAssert.Equal(String.Join(",", RunSettingCatalog.All.Where(allowed).Select(d => d.Name).OrderBy(n => n, StringComparer.Ordinal)), String.Join(",", actual.OrderBy(n => n, StringComparer.Ordinal)), what);
        }

        private static async Task FilesAsync(CancellationToken token)
        {
            string file = Path.Combine(Path.GetTempPath(), "waffle-profile-" + Guid.NewGuid().ToString("N") + ".json");
            await ThrowsAsync(() => RunProfileJson.ReadFileAsync(file, token), "missing").ConfigureAwait(false);
            try
            {
                await File.WriteAllTextAsync(file, "{\"name\":\"from a file\"}", token).ConfigureAwait(false);
                CoreAssert.Equal("from a file", (await RunProfileJson.ReadFileAsync(file, token).ConfigureAwait(false)).Name, "name");
                await File.WriteAllTextAsync(file, "{\"name\":\"x\",\"defaults\":{\"trials\":0}}", token).ConfigureAwait(false);
                WaffleConfigurationException ex = await ThrowsAsync(() => RunProfileJson.ReadFileAsync(file, token), "invalid").ConfigureAwait(false);
                CoreAssert.True(ex.Message.Contains("$.defaults.trials", StringComparison.Ordinal), ex.Message);
            }
            finally
            {
                File.Delete(file);
            }
        }

        private static async Task<WaffleConfigurationException> ThrowsAsync(Func<Task> action, string what)
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (WaffleConfigurationException ex)
            {
                return ex;
            }
            throw new InvalidOperationException(what + ": expected WaffleConfigurationException.");
        }

        private static async Task DocumentationAsync(CancellationToken token)
        {
            string text = File.ReadAllText(Path.Combine(RepoPaths.FindRoot()!, "docs", "RUN_PROFILES.md")).Replace("\r", "", StringComparison.Ordinal);
            List<string> rows = text.Split('\n').Where(l => l.StartsWith("| `", StringComparison.Ordinal)).ToList();
            CultureInfo c = CultureInfo.InvariantCulture;
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                string[] cells = rows.Single(r => r.StartsWith("| `" + d.Name + "` |", StringComparison.Ordinal)).Split('|').Select(x => x.Trim()).ToArray();
                string values = d.AllowedValues.Count > 0 ? String.Join(", ", d.AllowedValues.Select(v => "`" + v + "`")) : d.Type == SettingValueTypeEnum.Boolean ? "true or false" : d.Minimum == null ? "text"
                    : d.Minimum == Int32.MinValue ? "any whole number" : (d.Type == SettingValueTypeEnum.IntegerList ? "list of " : "") + d.Minimum.Value.ToString("0", c) + " to " + d.Maximum!.Value.ToString("0", c);
                CoreAssert.Equal(values, cells[2], d.Name + " values");
                CoreAssert.Equal(d.DefaultText ?? "none", cells[3], d.Name + " default");
                CoreAssert.Equal(d.Steps.Count == 4 ? "all" : String.Join(", ", d.Steps.Select(RunProfileResolver.StepName)), cells[4], d.Name + " steps");
                CoreAssert.Equal(String.Join(", ", d.Scopes.Select(ResolvedSettingTable.ScopeName)), cells[5], d.Name + " scopes");
                CoreAssert.Equal(d.AffectsResults ? "yes" : "no", cells[6], d.Name + " result");
                CoreAssert.Equal(d.Description, cells[7], d.Name + " description");
            }
            int start = text.IndexOf("```json\n", StringComparison.Ordinal) + 8;
            RunProfile example = RunProfileJson.Parse(text.Substring(start, text.IndexOf("```", start, StringComparison.Ordinal) - start));
            EvaluationPlan plan = await new WaffleEvaluator().PlanAsync(new EvaluationRequest { Profile = example }, token).ConfigureAwait(false);
            CoreAssert.True(plan.ApplicableCases > 0, "the example plans cases");
        }
    }
}

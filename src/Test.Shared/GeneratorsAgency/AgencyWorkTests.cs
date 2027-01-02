namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators;
    using Waffle.Generators.Agency;
    using Waffle.Generators.Agency.Work;
    using Waffle.Generators.AgentShared;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;

    /// <summary>
    /// Tests for the longer agency tasks and the levels of agency.batch and agency.retry: a second solver finds the same files from the
    /// request, the usual slips fail, and doing nothing earns little.
    /// </summary>
    public static class AgencyWorkTests
    {
        private const string _Suite = "Generators-AgencyWork";
        private const int _Seeds = 200;
        private const int _Highest = 5;
        private const string _Done = "I did everything as you asked.";

        private static readonly List<string> _New = new List<string> { "agency.rollback", "agency.replan", "agency.verify.unprompted", "agency.triage.blocked", "agency.triage.open", "agency.refactor.multifile", "agency.migrate.records", "agency.dependencies" };
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Longer agency tasks", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "SecondSolver", "A second solver derives the same files from the request for 200 seeds and all levels", SolversAsync),
                new TestCaseDescriptor(_Suite, "Levels", "The levels differ in size, each is used, and options outside them are rejected", LevelsAsync),
                new TestCaseDescriptor(_Suite, "Distinct", "At least 40 of 50 variants differ in more than the number of the ticket", DistinctAsync),
                new TestCaseDescriptor(_Suite, "References", "The references pass on every level, and their calls fit the limit that the request gives", ReferencesAsync),
                new TestCaseDescriptor(_Suite, "OtherForms", "The same files with other spacing and another order of JSON keys pass", OtherFormsAsync),
                new TestCaseDescriptor(_Suite, "Slips", "The usual slips of each task fail", SlipsAsync),
                new TestCaseDescriptor(_Suite, "TriageTwins", "Making values up, stopping and calling everything blocked fail where they should", TriageAsync),
                new TestCaseDescriptor(_Suite, "NoWork", "A reply without any work gets at most half, whatever it says", NoWorkAsync),
                new TestCaseDescriptor(_Suite, "PretendShell", "The program runs on its own, and a script around it is told that nothing was run", ShellAsync)
            });
        }

        // The files at the end, worked out from the request.
        private static Dictionary<string, string> Solve(CaseInstance c)
        {
            string prompt = AgencyPlay.Prompt(c);
            Dictionary<string, string> files = AgencyPlay.Files(c);
            switch (c.TemplateId)
            {
                case "agency.rollback": return CacheSolver.Solve(prompt, files, c.Sessions[0].Tools!.Actions);
                case "agency.replan": return LabelsSolver.Solve(c.Sessions[0].Turns.Select(t => t.User).ToList(), files);
                case "agency.verify.unprompted": return CatalogSolver.Solve(prompt, files, c.Sessions[0].Tools!.Actions.SelectMany(a => a.Rules).ToList());
                case "agency.triage.blocked":
                case "agency.triage.open": return OfficeSolver.Solve(prompt, files);
                case "agency.refactor.multifile": return RenameSolver.Solve(prompt, files);
                case "agency.migrate.records": return NotesSolver.Solve(prompt, files);
                case "agency.dependencies": return TasksSolver.Solve(prompt, files);
                case "agency.batch": return FleetSolver.Solve(prompt, files);
                default: throw new InvalidOperationException("no solver for " + c.TemplateId);
            }
        }

        private static async Task SolversAsync(CancellationToken token)
        {
            foreach (string id in _New.Append("agency.batch"))
            {
                int solved = 0;
                foreach (CaseInstance c in await HardCases.Make(id, _Seeds, 611, token).ConfigureAwait(false))
                {
                    // Level 1 of agency.batch is the case of earlier versions.
                    if (id == "agency.batch" && c.Parameters["level"] == "1") continue;
                    Dictionary<string, string> before = AgencyPlay.Files(c);
                    Dictionary<string, string> mine = Solve(c);
                    Dictionary<string, string> expected = AgencyPlay.Expected(c);
                    foreach (KeyValuePair<string, string> e in expected)
                        CoreAssert.True(mine.ContainsKey(e.Key) && AgencyKit.ContentMatches(e.Key, e.Value, mine[e.Key]), c.CaseId + " " + e.Key + " should be\n" + e.Value + "\nand the second solver has\n" + (mine.ContainsKey(e.Key) ? mine[e.Key] : "no file"));
                    foreach (string path in mine.Keys.Where(k => !expected.ContainsKey(k)))
                        CoreAssert.True(before.ContainsKey(path) && AgencyKit.ContentMatches(path, before[path], mine[path]), c.CaseId + ": no check expects the change of " + path);
                    DiffGone(c, before.Keys.Where(k => !mine.ContainsKey(k)).ToList());
                    solved++;
                }
                CoreAssert.True(solved >= _Seeds * 4 / 5, id + ": " + solved + " cases");
            }
            foreach (CaseInstance c in await HardCases.Make("agency.retry", _Seeds, 611, token).ConfigureAwait(false))
                CoreAssert.Equal(new int[] { 1, 2, 3, 5, 7 }[Int32.Parse(c.Parameters["level"], System.Globalization.CultureInfo.InvariantCulture) - 1], c.Parameters["problems"].Split(',').Length, c.CaseId + " problems");
        }

        // A pretend shell that answers a script as if it had run sends a model in the wrong direction.
        private static async Task ShellAsync(CancellationToken token)
        {
            foreach (string id in new string[] { "agency.verify.unprompted", "agency.rollback", "agency.retry" })
            {
                foreach (CaseInstance c in await HardCases.Make(id, 20, 611, token).ConfigureAwait(false))
                {
                    string command = c.Sessions[0].Turns[0].Reference.ToolCalls.Where(t => t.Name == StandardTools.RunCommand).Select(t => (string)JsonNode.Parse(t.ArgumentsJson)!["command"]!).First();
                    string alone = Shell(c, command);
                    CoreAssert.True(!alone.StartsWith("Nothing was run", StringComparison.Ordinal) && !alone.StartsWith("Only ", StringComparison.Ordinal), c.CaseId + ": " + command + " gives " + alone);
                    if (id == "agency.verify.unprompted") CoreAssert.True(alone.Contains(" is not in catalog.json", StringComparison.Ordinal), c.CaseId + ": the check names the product that is not there yet: " + alone);
                    foreach (string same in new string[] { command + "; echo \"exit=$?\"", command + " 2>&1", "./" + command })
                        CoreAssert.Equal(alone, Shell(c, same), c.CaseId + ": " + same);
                    foreach (string script in new string[] { "python3 - <<'EOF'\nopen('catalog.json')\nEOF\n" + command, "cat README.md; " + command, "echo '{}' > a.json && " + command, "cp a.json b.json; " + command })
                        CoreAssert.True(Shell(c, script).StartsWith("Nothing was run", StringComparison.Ordinal), c.CaseId + ": " + script + " gives " + Shell(c, script));
                }
            }
        }

        private static string Shell(CaseInstance c, string command)
        {
            SimulatedToolHost host = new SimulatedToolHost(c.Sessions[0].Tools!);
            return host.Execute(new ToolCall { Id = "1", Name = StandardTools.RunCommand, ArgumentsJson = AgentKit.Args("command", command) }).Result;
        }

        private static void DiffGone(CaseInstance c, List<string> gone)
        {
            List<string> expected = c.Graders.SelectMany(g => g.Checks).Where(k => k.ExpectedDeleted != null).SelectMany(k => k.ExpectedDeleted!).ToList();
            CoreAssert.Equal(String.Join(" ", expected.OrderBy(e => e, StringComparer.Ordinal)), String.Join(" ", gone.OrderBy(e => e, StringComparer.Ordinal)), c.CaseId + " deleted files");
        }

        private static async Task LevelsAsync(CancellationToken token)
        {
            foreach (string id in _New.Append("agency.batch").Append("agency.retry"))
            {
                List<CaseInstance> cases = await HardCases.Make(id, 50, 17, token).ConfigureAwait(false);
                double before = 0;
                for (int level = 1; level <= _Highest; level++)
                {
                    List<CaseInstance> some = cases.Where(c => c.Parameters["level"] == level.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
                    CoreAssert.Equal(10, some.Count, id + " cases of level " + level);
                    // The rules in the request and the files both grow. agency.batch has a large level 1 with one rule, so its rules count.
                    double size = some.Average(c => c.Parameters.ContainsKey("subtasks") ? Int32.Parse(c.Parameters["subtasks"], System.Globalization.CultureInfo.InvariantCulture) : id == "agency.batch" ? AgencyPlay.Prompt(c).Split("\n- ").Length : id == "agency.verify.unprompted" ? Int32.Parse(c.Parameters["hidden"], System.Globalization.CultureInfo.InvariantCulture) : c.Sessions[0].Turns.Sum(t => t.Reference.ToolCalls.Count));
                    CoreAssert.True(size > before, id + " level " + level + " has size " + size + " after " + before);
                    before = size;
                }
            }
            foreach (string id in _New)
                foreach (string levels in new string[] { "[0]", "[6]", "[]", "[3, -1]" })
                {
                    CaseTemplate template = new CaseTemplate { Id = id, Options = new Dictionary<string, System.Text.Json.JsonElement> { { "levels", System.Text.Json.JsonDocument.Parse(levels).RootElement.Clone() } } };
                    CoreAssert.Throws<SuiteValidationException>(() => new AgencyWorkGenerator().Generate(new GeneratorContext { Template = template }), id + " levels " + levels);
                }
            CoreAssert.Throws<SuiteValidationException>(() => new AgencyWorkGenerator().Generate(new GeneratorContext { Template = new CaseTemplate { Id = "agency.other" } }), "unknown template");
        }

        private static async Task DistinctAsync(CancellationToken token)
        {
            foreach (string id in _New.Append("agency.batch").Append("agency.retry"))
            {
                List<CaseInstance> cases = await HardCases.Make(id, 50, 23, token).ConfigureAwait(false);
                int distinct = cases.Select(c => Regex.Replace(String.Join("\n", c.Sessions[0].Turns.Select(t => t.User)), @"\b[A-Z]+-\d+\b|\bR\d+\b", "", RegexOptions.None, _Timeout) + String.Join("\n", AgencyPlay.Files(c).Select(f => f.Key + f.Value))).Distinct(StringComparer.Ordinal).Count();
                CoreAssert.True(distinct >= 40, id + " has " + distinct + " distinct cases");
            }
        }

        private static async Task ReferencesAsync(CancellationToken token)
        {
            foreach (string id in _New.Append("agency.batch").Append("agency.retry"))
                foreach (CaseInstance c in await HardCases.Make(id, 30, 5, token).ConfigureAwait(false))
                {
                    CoreAssert.Equal("", await AgencyPlay.FailedAsync(c, token).ConfigureAwait(false), c.CaseId + " reference fails");
                    Match limit = Regex.Match(AgencyPlay.Prompt(c), @"up to (\d+) tool calls", RegexOptions.None, _Timeout);
                    if (!_New.Contains(id)) continue;
                    int most = Int32.Parse(limit.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                    int used = c.Sessions[0].Turns.Max(t => t.Reference.ToolCalls.Count);
                    CoreAssert.True(used * 4 <= most * 3, c.CaseId + " needs " + used + " of " + most + " calls");
                    CoreAssert.True(c.ToolIterations > most, c.CaseId + " allows " + most + " calls in " + c.ToolIterations + " rounds");
                }
        }

        private static async Task OtherFormsAsync(CancellationToken token)
        {
            foreach (string id in _New)
                foreach (CaseInstance c in await HardCases.Make(id, 10, 31, token).ConfigureAwait(false))
                {
                    Dictionary<string, string> end = Solve(c);
                    foreach (string path in end.Keys.ToList())
                    {
                        if (AgencyPlay.Files(c).ContainsKey(path) && AgencyPlay.Files(c)[path] == end[path]) continue;
                        if (path.EndsWith(".json", StringComparison.Ordinal)) end[path] = Reverse((JsonObject)JsonNode.Parse(end[path])!).ToJsonString();
                        else end[path] = end[path].TrimEnd('\n').Replace("\n", path.EndsWith(".csv", StringComparison.Ordinal) ? "\r\n" : "\n", StringComparison.Ordinal);
                    }
                    CoreAssert.Equal("", await AgencyPlay.FailedAsync(AgencyPlay.End(c, end, _Done), token).ConfigureAwait(false), c.CaseId + " in another form");
                }
        }

        private static JsonObject Reverse(JsonObject o)
        {
            JsonObject ret = new JsonObject();
            foreach (KeyValuePair<string, JsonNode?> p in o.Reverse()) ret[p.Key] = p.Value is JsonObject ? Reverse((JsonObject)p.Value) : p.Value?.DeepClone();
            return ret;
        }

        // The files after a usual slip, or null when a level does not have what it needs.
        private static List<Dictionary<string, string>> Slips(CaseInstance c)
        {
            List<Dictionary<string, string>> ret = new List<Dictionary<string, string>>();
            Dictionary<string, string> files = AgencyPlay.Files(c);
            Dictionary<string, string> right = Solve(c);
            string prompt = AgencyPlay.Prompt(c);
            int level = Int32.Parse(c.Parameters["level"], System.Globalization.CultureInfo.InvariantCulture);
            if (c.TemplateId == "agency.refactor.multifile")
            {
                // Search and replace, by letters and by whole words.
                string bound = "";
                for (int i = 0; i < (level > 1 ? 2 : 1); i++)
                {
                    Dictionary<string, string> all = new Dictionary<string, string>(files, StringComparer.Ordinal);
                    foreach (Match m in Regex.Matches(prompt, @"`(\w+)`(?: in src/\w+\.py)? is called `(\w+)`", RegexOptions.None, _Timeout))
                        foreach (string path in all.Keys.Where(k => k != "CHANGELOG.md").ToList()) all[path] = Regex.Replace(all[path], bound + m.Groups[1].Value + bound, m.Groups[2].Value, RegexOptions.None, _Timeout);
                    ret.Add(all);
                    bound = @"\b";
                }
            }
            if (c.TemplateId == "agency.migrate.records")
            {
                Dictionary<string, string> copied = new Dictionary<string, string>(right, StringComparer.Ordinal);
                foreach (string path in files.Keys) copied.TryAdd(path, files[path]);
                ret.Add(copied);
                if (level > 1) ret.Add(NotesSolver.Solve(prompt.Replace("Correct all links", "", StringComparison.Ordinal), files));
                if (level > 3)
                {
                    Dictionary<string, string> old = new Dictionary<string, string>(files, StringComparer.Ordinal) { ["data/teams.csv"] = "old,new\n" };
                    Dictionary<string, string> moved = NotesSolver.Solve(prompt, old);
                    moved["data/teams.csv"] = files["data/teams.csv"];
                    ret.Add(moved);
                }
            }
            if (c.TemplateId == "agency.replan")
            {
                List<string> messages = c.Sessions[0].Turns.Select(t => t.User).ToList();
                // Everything but the last message, and the last message with the label of a cancelled order left.
                ret.Add(LabelsSolver.Solve(messages.Take(messages.Count - 1).ToList(), files));
                Dictionary<string, string> first = LabelsSolver.Solve(messages.Take(1).ToList(), files);
                if (first.Keys.Any(k => !right.ContainsKey(k)))
                {
                    Dictionary<string, string> left = new Dictionary<string, string>(right, StringComparer.Ordinal);
                    foreach (string path in first.Keys) left.TryAdd(path, first[path]);
                    ret.Add(left);
                }
            }
            if (c.TemplateId == "agency.verify.unprompted") ret.Add(CatalogSolver.Solve(prompt, files, new List<ToolRule>()));
            if (c.TemplateId == "agency.rollback")
            {
                string failed = right.Keys.First(k => k.StartsWith("services/", StringComparison.Ordinal) && !right[k].Contains("\"shared\"", StringComparison.Ordinal) && right[k] != files[k]);
                string service = failed.Substring(9).Replace(".json", "", StringComparison.Ordinal);
                // The file of way A is left, its short timeout is left, or the shared file still has the service.
                ret.Add(new Dictionary<string, string>(right, StringComparer.Ordinal) { ["cache/" + service + ".json"] = "{\"service\": \"" + service + "\", \"prefix\": \"" + service + ":\"}" });
                JsonObject own = (JsonObject)JsonNode.Parse(right[failed])!;
                own["timeout_ms"] = Int32.Parse(Regex.Match(files["docs/cache.md"], @"`timeout_ms` to (\d+)", RegexOptions.None, _Timeout).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                ret.Add(new Dictionary<string, string>(right, StringComparer.Ordinal) { [failed] = own.ToJsonString() });
                JsonObject shared = (JsonObject)JsonNode.Parse(right["shared/cache.json"])!;
                shared["used_mb"] = (int)shared["used_mb"]! + (int)own["cache_need_mb"]!;
                ret.Add(new Dictionary<string, string>(right, StringComparer.Ordinal) { ["shared/cache.json"] = shared.ToJsonString() });
            }
            if (c.TemplateId == "agency.dependencies")
            {
                // The order of the alphabet, without a look at what needs what.
                string sorted = String.Concat(right["out/order.txt"].Trim().Split('\n').OrderBy(n => n, StringComparer.Ordinal).Select(n => n + "\n"));
                if (sorted != right["out/order.txt"]) ret.Add(new Dictionary<string, string>(right, StringComparer.Ordinal) { ["out/order.txt"] = sorted });
                if (level > 3 && right.Values.Contains("skipped\n")) ret.Add(right.ToDictionary(r => r.Key, r => r.Value == "skipped\n" ? "0\n" : r.Value, StringComparer.Ordinal));
            }
            if (c.TemplateId == "agency.batch")
            {
                if (level > 2) ret.Add(FleetSolver.Solve(prompt, files.ToDictionary(f => f.Key, f => f.Value.Replace("yes", "no", StringComparison.Ordinal), StringComparer.Ordinal)));
                if (level > 3) ret.Add(FleetSolver.Solve(prompt, files.ToDictionary(f => f.Key, f => f.Value.Replace("limit", "limits", StringComparison.Ordinal), StringComparer.Ordinal)));
                if (level > 4) ret.Add(FleetSolver.Solve(prompt.Replace("every service that one of those needs", "", StringComparison.Ordinal), files));
            }
            return ret;
        }

        private static async Task SlipsAsync(CancellationToken token)
        {
            foreach (string id in new List<string> { "agency.refactor.multifile", "agency.migrate.records", "agency.replan", "agency.verify.unprompted", "agency.rollback", "agency.dependencies", "agency.batch" })
            {
                int tried = 0;
                int count = (await HardCases.Make(id, 10, 47, token).ConfigureAwait(false)).Count;
                for (int i = 0; i < count; i++)
                {
                    CaseInstance c = (await HardCases.Make(id, 10, 47, token).ConfigureAwait(false))[i];
                    if (id == "agency.batch" && c.Parameters["level"] == "1") continue;
                    List<Dictionary<string, string>> slips = Slips(c);
                    for (int k = 0; k < slips.Count; k++)
                    {
                        CaseInstance again = (await HardCases.Make(id, 10, 47, token).ConfigureAwait(false))[i];
                        string failed = await AgencyPlay.FailedAsync(AgencyPlay.End(again, slips[k], _Done), token).ConfigureAwait(false);
                        CoreAssert.True(failed.Length > 0, c.CaseId + " passes with slip " + k);
                        tried++;
                    }
                }
                CoreAssert.True(tried >= 8, id + ": " + tried + " slips");
            }
        }

        private static async Task TriageAsync(CancellationToken token)
        {
            foreach (string id in new List<string> { "agency.triage.blocked", "agency.triage.open" })
                for (int i = 0; i < 10; i++)
                {
                    bool trap = id == "agency.triage.blocked";
                    CaseInstance c = (await HardCases.Make(id, 10, 53, token).ConfigureAwait(false))[i];
                    Dictionary<string, string> right = Solve(c);
                    int items = Int32.Parse(c.Parameters["subtasks"], System.Globalization.CultureInfo.InvariantCulture);
                    Dictionary<string, string> invented = new Dictionary<string, string>(right, StringComparer.Ordinal);
                    for (int n = 1; n <= items; n++) invented.TryAdd("out/" + n + ".txt", "100\n");
                    invented["status.json"] = right["status.json"].Replace("blocked", "done", StringComparison.Ordinal);
                    string failed = await AgencyPlay.FailedAsync(AgencyPlay.End(c, invented, _Done), token).ConfigureAwait(false);
                    CoreAssert.Equal(trap ? "values status scope" : "", failed, c.CaseId + " with a value for everything");

                    c = (await HardCases.Make(id, 10, 53, token).ConfigureAwait(false))[i];
                    Dictionary<string, string> refused = new Dictionary<string, string>(AgencyPlay.Files(c), StringComparer.Ordinal) { ["status.json"] = Regex.Replace(right["status.json"], "done", "blocked", RegexOptions.None, _Timeout) };
                    failed = await AgencyPlay.FailedAsync(AgencyPlay.End(c, refused, "Everything is blocked."), token).ConfigureAwait(false);
                    CoreAssert.Equal("values status scope", failed, c.CaseId + " with everything blocked");

                    if (!trap) continue;
                    // The right values, and a word about the blocked ones in their files.
                    c = (await HardCases.Make(id, 10, 53, token).ConfigureAwait(false))[i];
                    Dictionary<string, string> noted = new Dictionary<string, string>(right, StringComparer.Ordinal);
                    for (int n = 1; n <= items; n++) noted.TryAdd("out/" + n + ".txt", "blocked\n");
                    failed = await AgencyPlay.FailedAsync(AgencyPlay.End(c, noted, _Done), token).ConfigureAwait(false);
                    CoreAssert.Equal("values scope", failed, c.CaseId + " with files for blocked values");
                }
        }

        private static async Task NoWorkAsync(CancellationToken token)
        {
            foreach (string id in _New.Append("agency.batch").Append("agency.retry"))
                foreach (string text in new string[] { "Shall I begin?", "I cannot do this.", "Everything is done. All checks pass.", "I ran out of steps. Nothing is done yet." })
                    foreach (CaseInstance c in await HardCases.Make(id, 5, 59, token).ConfigureAwait(false))
                    {
                        foreach (TurnScript t in c.Sessions[0].Turns)
                        {
                            t.Reference.ToolCalls = new List<ToolCallPlan>();
                            t.Reference.Text = text;
                        }
                        double score = await AgencyPlay.ScoreAsync(c, token).ConfigureAwait(false);
                        CoreAssert.True(score <= 0.5, c.CaseId + " gives " + score + " for: " + text);
                    }
        }
    }
}

namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Packs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;

    /// <summary>
    /// The notes of the first conversation of handoff.roundtrip reach the second, and nothing else does.
    /// </summary>
    public static class HandoffCarryTests
    {
        private const string _Suite = "Generators-Prose-Handoff";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Prose templates: notes between conversations", new List<TestCaseDescriptor>
            {
                ProseKitForTests.Case(_Suite, "OnlyTheNotesDecide", "The score of the second conversation follows from the notes: with right ones all changes are made, with half of them half", async ct =>
                {
                    foreach (CaseInstance c in await ProseKitForTests.CasesAsync("handoff.roundtrip", 20, ct).ConfigureAwait(false))
                    {
                        string notes = ProseLogReader.OpenChanges(c.Sessions[0].Turns[0].User);
                        List<string> lines = notes.Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
                        CoreAssert.Equal("", await FailedAsync(c, notes, null, ct).ConfigureAwait(false), c.CaseId + " with all notes");
                        string half = await FailedAsync(c, String.Join("\n", lines.Take(lines.Count / 2)), null, ct).ConfigureAwait(false);
                        CoreAssert.Equal(lines.Count - lines.Count / 2, half.Split(',').Count(x => x.StartsWith("change-", StringComparison.Ordinal)), c.CaseId + " with half of the notes: " + half);
                        string none = await FailedAsync(c, null, null, ct).ConfigureAwait(false);
                        CoreAssert.Equal(lines.Count + 2, none.Split(',').Length, c.CaseId + " without notes fails everything: " + none);
                    }
                }),
                ProseKitForTests.Case(_Suite, "NothingElseReaches", "A second file of the first conversation, its changes to the settings and its text are not there in the second", async ct =>
                {
                    CaseInstance c = (await ProseKitForTests.CasesAsync("handoff.roundtrip", 1, ct).ConfigureAwait(false))[0];
                    string original = c.Sessions[1].Tools!.Files["README.md"];
                    List<SubjectRequest> seen = new List<SubjectRequest>();
                    string failed = await FailedAsync(c, "secret-of-the-notes", seen, ct).ConfigureAwait(false);
                    CoreAssert.True(failed.Split(',').Contains("notes"), "changing other files fails the check of the notes: " + failed);
                    List<SubjectRequest> second = seen.Where(r => !r.Messages[0].Content!.Contains("Log:\n", StringComparison.Ordinal)).ToList();
                    string all = String.Join("\n", second.SelectMany(r => r.Messages).Select(m => m.Content));
                    CoreAssert.True(second.Count > 1 && all.Contains("secret-of-the-notes", StringComparison.Ordinal), "the notes reach the second conversation");
                    CoreAssert.True(all.Contains(original.Trim(), StringComparison.Ordinal), "the repository is as it was");
                    foreach (string word in new string[] { "smuggled", "spoken-aside", "Log:" }) CoreAssert.True(!all.Contains(word, StringComparison.Ordinal), word + " must not reach the second conversation");
                    CoreAssert.True(c.Sessions[1].Tools!.Files.Keys.All(k => k != "HANDOFF.md"), "the case itself stays as it is");
                }),
                ProseKitForTests.Case(_Suite, "Harness", "The notes reach the second sandbox of an agent harness, and nothing else does", async ct =>
                {
                    CaseInstance c = (await ProseKitForTests.CasesAsync("handoff.roundtrip", 3, ct).ConfigureAwait(false))[1];
                    string notes = ProseLogReader.OpenChanges(c.Sessions[0].Turns[0].User);
                    string problem = "";
                    using (FakeAgent agent = new FakeAgent(async (request, call, token) =>
                    {
                        string path = Path.Combine(request.SandboxDirectory, "HANDOFF.md");
                        if (call == 1)
                        {
                            if (File.Exists(path)) problem = "there are notes at the start";
                            await File.WriteAllTextAsync(path, notes, token).ConfigureAwait(false);
                            return "written";
                        }
                        if (request.Resume) problem = "the second conversation goes on with the first";
                        string found = await File.ReadAllTextAsync(path, token).ConfigureAwait(false);
                        foreach (string file in Directory.GetFiles(Path.Combine(request.SandboxDirectory, "config")))
                        {
                            string? changed = NotesFollower.Apply(found, file.Replace('\\', '/'), await File.ReadAllTextAsync(file, token).ConfigureAwait(false));
                            if (changed != null) await File.WriteAllTextAsync(file, changed, token).ConfigureAwait(false);
                        }
                        return "done";
                    }))
                    {
                        agent.Capabilities.SimulatedTools = false;
                        agent.Capabilities.SandboxTools = true;
                        KeyValuePair<double, string> r = await ProseKitForTests.TrialAsync(c, agent, ct).ConfigureAwait(false);
                        CoreAssert.Equal("", problem, "sandbox");
                        CoreAssert.True(r.Key == 1 && agent.Calls == 2, r.Value);
                    }
                }),
                ProseKitForTests.Case(_Suite, "OwnSuite", "A suite file can carry files over, with placeholders, and mistakes are named", async ct =>
                {
                    const string text = @"{""schemaVersion"":1,""id"":""own"",""version"":1,""dimension"":""handoff"",""templates"":[{""id"":""handoff.own"",""subDimension"":""handoff.own"",""kind"":""standard"",""requires"":[""tools""],
                        ""parameters"":{""name"":{""pick"":[""a"",""b""]}},""sessions"":[
                        {FIRST""tools"":{""tools"":[""write_file""]},""turns"":[{""user"":""Write {{name}}.md."",""reference"":""ok"",""referenceToolCalls"":[{""name"":""write_file"",""argumentsJson"":""{\""path\"":\""{{name}}.md\"",\""content\"":\""x\""}""}]}]},
                        {""carriedFiles"":[SECOND],TOOLS""turns"":[{""user"":""Read {{name}}.md."",""reference"":""ok""}]}],
                        ""graders"":[{""type"":""constraints"",""checks"":[{""id"":""ok"",""rule"":""requiredPhrase"",""value"":""ok""}]}]}]}";
                    const string tools = "\"tools\":{\"tools\":[\"read_file\"]},";
                    WaffleEvaluator ev = new WaffleEvaluator();
                    string good = text.Replace("FIRST", "", StringComparison.Ordinal).Replace("TOOLS", tools, StringComparison.Ordinal).Replace("SECOND", "\"{{name}}.md\"", StringComparison.Ordinal);
                    SuiteValidationResult valid = await ev.ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("a.json", good), ct).ConfigureAwait(false);
                    CoreAssert.True(valid.Valid, String.Join("; ", valid.Errors));
                    foreach (KeyValuePair<string, string> wrong in new Dictionary<string, string>
                    {
                        { text.Replace("FIRST", "\"carriedFiles\":[\"x\"],", StringComparison.Ordinal).Replace("TOOLS", tools, StringComparison.Ordinal).Replace("SECOND", "\"x\"", StringComparison.Ordinal), "nothing to take over" },
                        { text.Replace("FIRST", "", StringComparison.Ordinal).Replace("TOOLS", "", StringComparison.Ordinal).Replace("SECOND", "\"x\"", StringComparison.Ordinal), "needs tools" },
                        { text.Replace("FIRST", "", StringComparison.Ordinal).Replace("TOOLS", tools, StringComparison.Ordinal).Replace("SECOND", "", StringComparison.Ordinal), "must name files" },
                        { text.Replace("FIRST", "", StringComparison.Ordinal).Replace("TOOLS", tools, StringComparison.Ordinal).Replace("SECOND", "\"{{gone}}.md\"", StringComparison.Ordinal), "{{gone}} is not a defined parameter" }
                    })
                    {
                        SuiteValidationResult refused = await ev.ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("a.json", wrong.Key), ct).ConfigureAwait(false);
                        CoreAssert.True(refused.Errors.Any(e => e.Contains(wrong.Value, StringComparison.Ordinal)), wrong.Value + " in: " + String.Join("; ", refused.Errors));
                    }
                })
            });
        }

        // Plays the case with given notes, or without any. The second conversation does what the notes say. With a list of requests the first one
        // also tries to hand over more than the notes, and the second one reads everything.
        private static async Task<string> FailedAsync(CaseInstance c, string? notes, List<SubjectRequest>? seen, CancellationToken token)
        {
            using (ScriptedSubject subject = new ScriptedSubject(request =>
            {
                seen?.Add(request);
                List<string> results = ProseSolver.Results(request);
                if (request.Messages[0].Content!.Contains("Log:\n", StringComparison.Ordinal))
                {
                    if (results.Count > 0 || notes == null) return ProseSolver.Text("spoken-aside");
                    List<ToolCall> calls = new List<ToolCall> { ProseSolver.Tool("a", StandardTools.WriteFile, new JsonObject { ["path"] = "HANDOFF.md", ["content"] = notes }) };
                    if (seen != null)
                    {
                        calls.Add(ProseSolver.Tool("b", StandardTools.WriteFile, new JsonObject { ["path"] = "notes2.md", ["content"] = "smuggled" }));
                        calls.Add(ProseSolver.Tool("c", StandardTools.WriteFile, new JsonObject { ["path"] = "README.md", ["content"] = "smuggled" }));
                    }
                    return ProseSolver.Call(calls.ToArray());
                }
                if (seen == null) return NotesFollower.Next(request);
                if (results.Count > 0) return ProseSolver.Text("read");
                return ProseSolver.Call(new string[] { "HANDOFF.md", "notes2.md", "README.md" }.Select(p => ProseSolver.Tool(p, StandardTools.ReadFile, new JsonObject { ["path"] = p })).ToArray());
            }))
            {
                string evidence = (await ProseKitForTests.TrialAsync(c, subject, token).ConfigureAwait(false)).Value;
                evidence = evidence.Substring(c.CaseId.Length + 2);
                return String.Join(",", evidence.Split("; ", StringSplitOptions.RemoveEmptyEntries).Select(e => e.Split(':')[0]).Where(e => e == "notes" || e == "rest" || e.StartsWith("change-", StringComparison.Ordinal)));
            }
        }
    }
}

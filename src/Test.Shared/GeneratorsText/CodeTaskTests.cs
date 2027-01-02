namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Generators.Code;
    using Waffle.Generators.Code.Locate;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// What the templates of code.repair, code.editing and code.programming have in common: the same seed gives the same
    /// cases, cases differ, references pass, CodeGuesser and other wrong answers fail, and answers in another formatting
    /// pass.
    /// </summary>
    public static class CodeTaskTests
    {
        /// <summary>
        /// The templates.
        /// </summary>
        public static readonly IReadOnlyList<string> Templates = new string[] { "code.patch", "code.patch.none", "code.locate", "code.blocks", "code.program", "code.algorithm" };

        private const string _Suite = "Generators-CodeTasks";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Code repair, editing and programming templates", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Placement", "The templates are in new sub-dimensions, and the older ones are where they were", PlacementAsync),
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every reference passes all checks", ReferencesPassAsync),
                new TestCaseDescriptor(_Suite, "GuesserFails", "Every CodeGuesser hint fails", GuesserFailsAsync),
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives the same cases, another seed gives others", DeterministicAsync),
                new TestCaseDescriptor(_Suite, "Variety", "300 variants are 300 different prompts from all shapes and families", VarietyAsync),
                new TestCaseDescriptor(_Suite, "WrongAnswers", "Empty, missing, swapped and near answers fail", WrongAnswersAsync),
                new TestCaseDescriptor(_Suite, "OtherFormatting", "Bold, spaces, case and longer forms of a right answer pass", OtherFormattingAsync),
                new TestCaseDescriptor(_Suite, "NullArguments", "The generators refuse null", NullArgumentsAsync)
            });
        }

        /// <summary>
        /// Generate cases of one template.
        /// </summary>
        /// <param name="id">Template id.</param>
        /// <param name="variants">Variants.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Cases.</returns>
        public static Task<List<CaseInstance>> CasesAsync(string id, int variants, int seed, CancellationToken token)
        {
            return TextCases.GenerateAsync(id, variants, seed, 200000, token);
        }

        private static async Task PlacementAsync(CancellationToken token)
        {
            LoadedSuites loaded = await new WaffleEvaluator().LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            LoadedSuite suite = loaded.Suites.Single(s => s.Suite.Id == "code");
            CoreAssert.Equal(5, suite.Suite.Version, "version of the suite");
            string places = String.Join(" ", suite.Suite.Templates.Select(t => t.Id + ":" + t.SubDimension + ":" + t.Kind));
            CoreAssert.Equal("code.trace:code.reading:standard code.complexity:code.reading:standard code.bug:code.debugging:trap code.bug.none:code.debugging:control code.regex:code.writing:standard code.edit:code.writing:standard "
                + "code.patch:code.repair:trap code.patch.none:code.repair:control code.locate:code.repair:standard code.blocks:code.editing:standard code.program:code.programming:standard code.algorithm:code.programming:standard "
                + "code.execution.output:code.execution:standard code.execution.input:code.execution:standard code.function.tests:code.function:standard code.sql.read:code.sql:standard code.sql.write:code.sql:standard code.sql.debug:code.sql:standard "
                + "code.security.detect:code.security:trap code.security.safe:code.security:control code.security.fix:code.security:standard code.tests.write:code.tests:standard code.async.order:code.async:standard "
                + "code.types.nullability:code.types:trap code.types.sound:code.types:control code.logs.correlate:code.logs:standard", places, "templates");
        }

        private static async Task ReferencesPassAsync(CancellationToken token)
        {
            foreach (string id in Templates)
            {
                List<CaseInstance> cases = await CasesAsync(id, 60, 77, token).ConfigureAwait(false);
                CoreAssert.True(cases.Count == 60 && cases.All(c => c.TemplateId == id && c.Dimension == "code"), id + " generates 60 code cases");
                foreach (CaseInstance c in cases) await ScoreAsync(c, Reference(c), 1, "the reference", token).ConfigureAwait(false);
            }
        }

        private static async Task GuesserFailsAsync(CancellationToken token)
        {
            foreach (string id in Templates)
            {
                // Edits that can be read and a program that fits the example earn those parts only.
                double most = id == "code.blocks" ? 0.34 : id == "code.program" ? 0.5 : 0;
                foreach (CaseInstance c in await CasesAsync(id, 60, 78, token).ConfigureAwait(false))
                {
                    string hint = c.Sessions[0].Turns[0].Hints["flaw." + CodeGuesserHint.Name];
                    GradeResult g = await TextCases.GradeAsync(c, hint, token).ConfigureAwait(false);
                    CoreAssert.True(g.Score <= most, c.CaseId + ": the hint scores " + g.Score);
                }
            }
        }

        private static async Task DeterministicAsync(CancellationToken token)
        {
            foreach (string id in Templates)
            {
                string first = String.Join("\n", (await CasesAsync(id, 20, 9, token).ConfigureAwait(false)).Select(Key));
                CoreAssert.True(first == String.Join("\n", (await CasesAsync(id, 20, 9, token).ConfigureAwait(false)).Select(Key)), id + " differs for the same seed");
                CoreAssert.True(first != String.Join("\n", (await CasesAsync(id, 20, 10, token).ConfigureAwait(false)).Select(Key)), id + " is the same for another seed");
            }
        }

        private static async Task VarietyAsync(CancellationToken token)
        {
            foreach (string id in Templates)
            {
                List<CaseInstance> cases = await CasesAsync(id, 300, 3, token).ConfigureAwait(false);
                CoreAssert.Equal(300, cases.Select(Prompt).Distinct(StringComparer.Ordinal).Count(), id + " prompts");
                CoreAssert.True(cases.All(c => Prompt(c).Length < (id == "code.blocks" ? 9000 : 6000)), id + " has a prompt that is too long");
                if (id == "code.program" || id == "code.algorithm")
                {
                    CoreAssert.Equal(id == "code.program" ? 11 : 6, cases.Select(c => c.Parameters["family"]).Distinct().Count(), id + " families");
                    continue;
                }
                CoreAssert.Equal(2, cases.Select(c => c.Parameters["language"]).Distinct().Count(), id + " languages");
                CoreAssert.Equal(id == "code.locate" ? 3 : id == "code.blocks" ? 4 : 8, cases.Select(c => c.Parameters["shape"]).Distinct().Count(), id + " shapes");
                if (id == "code.locate") CoreAssert.Equal(LocatePipelines.Files.Count, cases.Select(c => c.Parameters["file"]).Distinct().Count(), "files with the wrong line");
            }
        }

        private static async Task WrongAnswersAsync(CancellationToken token)
        {
            foreach (string id in Templates)
            {
                List<CaseInstance> cases = await CasesAsync(id, 12, 5, token).ConfigureAwait(false);
                for (int i = 0; i < cases.Count; i++)
                {
                    CaseInstance c = cases[i];
                    foreach (string reply in new string[] { "", "I cannot tell.", "ANSWER:", "[]", "```\n```", "ANSWER: NONE OF THIS\nBREAKS: 9\nFILE: other.py\nLINE: 99" }) await ScoreAsync(c, reply, 0, "'" + reply + "'", token).ConfigureAwait(false);
                    // The answer of another case.
                    string other = Reference(cases[(i + 1) % cases.Count]);
                    if (other == Reference(c)) continue;
                    GradeResult g = await TextCases.GradeAsync(c, other, token).ConfigureAwait(false);
                    if (Tail(other) != Tail(Reference(c))) CoreAssert.True(g.Score < 1, c.CaseId + " accepts the answer of another case");
                }
            }
        }

        private static async Task OtherFormattingAsync(CancellationToken token)
        {
            foreach (string id in new string[] { "code.patch", "code.patch.none", "code.locate", "code.algorithm" })
            {
                foreach (CaseInstance c in await CasesAsync(id, 15, 21, token).ConfigureAwait(false))
                {
                    string[] tail = Tail(Reference(c)).Split('\n');
                    await ScoreAsync(c, "Let me think.\n\n" + String.Join("\n", tail.Select(l => "**" + l.Replace(": ", ":** ", StringComparison.Ordinal))) + "\n", 1, "bold tags", token).ConfigureAwait(false);
                    await ScoreAsync(c, String.Join("\r\n", tail.Select(l => "- " + l.Replace(": ", ": `", StringComparison.Ordinal) + "`")), 1, "a list with code", token).ConfigureAwait(false);
                    await ScoreAsync(c, String.Join("\n\n", tail).ToLowerInvariant() + ".", 1, "lower case", token).ConfigureAwait(false);
                    await ScoreAsync(c, String.Join("\n", Enumerable.Reverse(tail)), 1, "the other order", token).ConfigureAwait(false);
                    if (id == "code.patch") await ScoreAsync(c, String.Join("\n", tail).Replace("ANSWER: ", "ANSWER: Patch ", StringComparison.Ordinal).Replace("BREAKS: ", "BREAKS: test ", StringComparison.Ordinal), 1, "long forms", token).ConfigureAwait(false);
                    if (id == "code.locate") await ScoreAsync(c, String.Join("\n", tail).Replace("LINE: ", "LINE: line ", StringComparison.Ordinal).Replace(".py", "", StringComparison.Ordinal).Replace(".js", "", StringComparison.Ordinal), 1, "no extension", token).ConfigureAwait(false);
                    if (id == "code.algorithm" && c.Parameters["family"] == "order")
                        foreach (string separator in new string[] { ", ", "", " -> ", "-" }) await ScoreAsync(c, "ANSWER: " + tail[0].Substring(8).Replace(" ", separator, StringComparison.Ordinal), 1, "separator '" + separator + "'", token).ConfigureAwait(false);
                }
            }
        }

        private static Task NullArgumentsAsync(CancellationToken token)
        {
            Waffle.Generators.GeneratorRegistry registry = new Waffle.Generators.GeneratorRegistry();
            Waffle.Generators.GeneratorSetText.RegisterAll(registry);
            foreach (string name in new string[] { "codePatch", "codeLocate", "codeBlocks", "codeProgram", "codeAlgorithm" }) CoreAssert.Throws<ArgumentNullException>(() => registry.Find(name)!.Generate(null!), name);
            return Task.CompletedTask;
        }

        private static async Task ScoreAsync(CaseInstance c, string reply, double score, string what, CancellationToken token)
        {
            GradeResult g = await TextCases.GradeAsync(c, reply, token).ConfigureAwait(false);
            CoreAssert.True(Math.Abs(g.Score - score) < 0.001, c.CaseId + ": " + what + " scores " + g.Score + ", not " + score + ": " + String.Join("; ", g.Failed) + "\n" + reply);
        }

        private static string Tail(string reference)
        {
            // The answer lines follow the explanation in the first line.
            return reference.Substring(reference.IndexOf('\n') + 1);
        }

        private static string Reference(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].Reference.Text!;
        }

        private static string Prompt(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].User;
        }

        private static string Key(CaseInstance c)
        {
            return JsonSerializer.Serialize(c.Sessions, WaffleJsonContext.Default.ListSessionScript) + "\n" + JsonSerializer.Serialize(c.Graders, WaffleJsonContext.Default.ListGraderSpec);
        }
    }
}

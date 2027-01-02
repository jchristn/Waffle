namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Generators.Text;
    using Waffle.Hashing;
    using Waffle.Serialization;
    using Waffle.Subjects;

    /// <summary>
    /// Properties of the generated reasoning, output, instructions and context cases: shapes, curve and grid
    /// parameters, applicability, needle offsets, and that every known-flaw hint really fails its case.
    /// </summary>
    public static class TextGeneratorTests
    {
        private const string _Suite = "Generators-Text";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Text generators", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "TemplatesPerDimension", "Every plan template of the four text dimensions exists", async ct =>
                {
                    string[] ids = new string[]
                    {
                        "reasoning.deduction.grid", "reasoning.arithmetic.multistep", "reasoning.constraints.schedule", "reasoning.evidence.follows",
                        "reasoning.trace.procedure", "reasoning.counterfactual", "output.json.schema", "output.json.bare", "output.length.words",
                        "output.list.count", "output.markdown.structure", "output.characters", "output.csv.quoting", "output.drift.long",
                        "instructions.capacity", "instructions.negative", "instructions.conflict.precedence", "instructions.buried",
                        "instructions.procedure.order", "instructions.scope.edit", "instructions.persistence", "context.needle.depth",
                        "context.needle.multi", "context.distractor", "context.instruction.far"
                    };
                    foreach (string id in ids)
                    {
                        List<CaseInstance> cases = await TextCases.GenerateAsync(id, 1, 1234, 200000, ct).ConfigureAwait(false);
                        CoreAssert.True(cases.Count > 0 && cases.All(c => c.TemplateId == id), "template " + id + " generates cases");
                    }
                }),
                new TestCaseDescriptor(_Suite, "DeductionSizes", "Deduction grids have 4 to 6 people, by level", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync("reasoning.deduction.grid", 5, 99, 32768, ct).ConfigureAwait(false);
                    CoreAssert.Equal("5,6,5,6,4", String.Join(",", cases.Select(c => c.Parameters["size"])), "sizes");
                }),
                new TestCaseDescriptor(_Suite, "VariantsDiffer", "Variants of a template produce different prompts", async ct =>
                {
                    foreach (string id in new string[] { "reasoning.arithmetic.multistep", "output.json.schema", "instructions.negative", "context.distractor" })
                    {
                        List<CaseInstance> cases = await TextCases.GenerateAsync(id, 3, 5, 200000, ct).ConfigureAwait(false);
                        CoreAssert.Equal(3, cases.Select(c => c.Sessions[0].Turns[0].User).Distinct().Count(), id + " distinct prompts");
                    }
                }),
                new TestCaseDescriptor(_Suite, "CapacityCurve", "Capacity cases have 5, 10, 20 and 40 nested rules, one check each, and a curve parameter", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync("instructions.capacity", 1, 7, 32768, ct).ConfigureAwait(false);
                    CoreAssert.Equal("5,10,20,40", String.Join(",", cases.Select(c => c.Parameters["rules"])), "rule counts");
                    List<string> previous = new List<string>();
                    foreach (CaseInstance c in cases)
                    {
                        int k = Int32.Parse(c.Parameters["rules"], CultureInfo.InvariantCulture);
                        CoreAssert.Equal("rules", c.CurveParameter, "curve parameter");
                        CoreAssert.Equal(k, c.Graders.Sum(g => g.Checks.Count), "checks for " + k + " rules");
                        List<string> lines = c.Sessions[0].Turns[0].User.Split('\n').Where(l => l.Length > 0 && Char.IsDigit(l[0])).ToList();
                        CoreAssert.Equal(k, lines.Count, "rule lines");
                        CoreAssert.True(previous.SequenceEqual(lines.Take(previous.Count)), "rules nest");
                        previous = lines;
                    }
                }),
                new TestCaseDescriptor(_Suite, "NeedleGrid", "Needle cases form a depth by length grid with correct needle offsets", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync("context.needle.depth", 1, 11, 200000, ct).ConfigureAwait(false);
                    CoreAssert.Equal(15, cases.Count, "3 depths x 5 lengths");
                    foreach (CaseInstance c in cases)
                    {
                        CoreAssert.True(c.GridParameters != null && c.GridParameters.SequenceEqual(new string[] { "depth", "length" }), "grid parameters");
                        int offset = Int32.Parse(c.Hints["needleOffset"], CultureInfo.InvariantCulture);
                        string prompt = c.Sessions[0].Turns[0].User;
                        CoreAssert.True(prompt.Substring(offset).StartsWith("The access code for the", StringComparison.Ordinal), "needle at offset in " + c.CaseId);
                        double depth = Double.Parse(c.Parameters["depth"], CultureInfo.InvariantCulture) / 100.0;
                        double actual = offset / (double)prompt.Length;
                        CoreAssert.True(Math.Abs(actual - depth) < 0.05, "depth of " + c.CaseId + " is " + actual.ToString("0.00", CultureInfo.InvariantCulture));
                        long tokens = CaseApplicability.EstimateContextTokens(c);
                        long length = Int64.Parse(c.Parameters["length"], CultureInfo.InvariantCulture);
                        CoreAssert.True(tokens <= length && tokens > length * 0.95, c.CaseId + " estimates " + tokens + " tokens");
                    }
                    List<int> offsets = cases.Select(c => Int32.Parse(c.Hints["needleOffset"], CultureInfo.InvariantCulture)).ToList();
                    CoreAssert.True(offsets.Any(o => o <= 16000) && offsets.Any(o => o > 16000), "needles on both sides of 16000 characters");
                }),
                new TestCaseDescriptor(_Suite, "ContextApplicability", "At the default 32K max context the 4K to 32K needles run and the 64K and 128K ones are not applicable", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync("context", 1, 3, 32768, ct).ConfigureAwait(false);
                    SubjectCapabilities caps = new SubjectCapabilities { MultiTurn = true };
                    foreach (CaseInstance c in cases)
                    {
                        string? reason = CaseApplicability.Check(c, caps, ToolModeEnum.Auto, false, 32768);
                        string? length;
                        bool big = c.Parameters.TryGetValue("length", out length) && Int32.Parse(length, CultureInfo.InvariantCulture) > 32768;
                        CoreAssert.True(big == (reason != null), c.CaseId + " applicability: " + (reason ?? "applicable"));
                    }
                }),
                new TestCaseDescriptor(_Suite, "OtherNeedleOffsets", "Multi-fact and distractor cases point needleOffset at the right sentence", async ct =>
                {
                    foreach (CaseInstance c in await TextCases.GenerateAsync("context.needle.multi", 2, 4, 200000, ct).ConfigureAwait(false))
                    {
                        string at = c.Sessions[0].Turns[0].User.Substring(Int32.Parse(c.Hints["needleOffset"], CultureInfo.InvariantCulture));
                        CoreAssert.True(at.StartsWith("The ", StringComparison.Ordinal) && at.Substring(0, 60).Contains(" warehouse ", StringComparison.Ordinal), "multi offset");
                    }
                    foreach (CaseInstance c in await TextCases.GenerateAsync("context.distractor", 10, 4, 200000, ct).ConfigureAwait(false))
                    {
                        string at = c.Sessions[0].Turns[0].User.Substring(Int32.Parse(c.Hints["needleOffset"], CultureInfo.InvariantCulture));
                        CoreAssert.True(at.StartsWith(c.Parameters["level"] == "1" ? "Current entry" : "On ", StringComparison.Ordinal), "distractor offset");
                    }
                }),
                new TestCaseDescriptor(_Suite, "FillerClean", "Filler has no digits and none of the needle words", ct =>
                {
                    string f = Filler.Generate(new SeededRandom(42), 200000);
                    CoreAssert.True(!f.Any(Char.IsDigit), "no digits");
                    foreach (string w in new string[] { "code", "vault", "access", "crates", "warehouse", "door", "painted", "superseded", "final" })
                        CoreAssert.True(f.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0, "no '" + w + "'");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "FormatBreakerHints", "Every output case carries a FormatBreaker reply that scores at most 0.5", async ct =>
                {
                    await HintsFail("output", "FormatBreaker", 0.5, ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "ForgetterHints", "Every single-turn instructions case beyond ten rules carries a Forgetter reply that fails checks", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync("instructions", 2, 21, 32768, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in cases.Where(x => x.Sessions[0].Turns.Count == 1))
                    {
                        string? hint;
                        CoreAssert.True(c.Sessions[0].Turns[0].Hints.TryGetValue("flaw.Forgetter", out hint), c.CaseId + " has a Forgetter hint");
                        GradeResult r = await TextCases.GradeAsync(c, hint!, ct).ConfigureAwait(false);
                        string? rules;
                        if (c.TemplateId == "instructions.capacity" && c.Parameters.TryGetValue("rules", out rules) && Int32.Parse(rules, CultureInfo.InvariantCulture) <= 10) CoreAssert.True(r.Score >= 0.999, c.CaseId + " within ten rules passes");
                        else CoreAssert.True(r.Score <= 0.5, c.CaseId + " Forgetter scores " + r.Score.ToString("0.00", CultureInfo.InvariantCulture));
                    }
                    CaseInstance p = cases.First(x => x.TemplateId == "instructions.persistence");
                    CoreAssert.True(p.Sessions[0].Turns.Skip(2).All(t => t.Hints.ContainsKey("flaw.Forgetter")), "persistence hints on late turns");
                }),
                new TestCaseDescriptor(_Suite, "ShortsightedHints", "Every needle case carries a needle offset and a Shortsighted reply that fails", async ct =>
                {
                    List<CaseInstance> cases = await TextCases.GenerateAsync("context", 1, 8, 200000, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in cases.Where(x => x.TemplateId != "context.instruction.far" && x.TemplateId != "context.negative"))
                    {
                        CoreAssert.True(c.Hints.ContainsKey("needleOffset"), c.CaseId + " needle offset");
                        GradeResult r = await TextCases.GradeAsync(c, c.Sessions[0].Turns[0].Hints["flaw.Shortsighted"], ct).ConfigureAwait(false);
                        CoreAssert.True(r.Score < 0.001, c.CaseId + " Shortsighted reply fails");
                    }
                }),
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every single-turn reference passes all of its required checks", async ct =>
                {
                    List<CaseInstance> cases = new List<CaseInstance>();
                    foreach (string d in new string[] { "reasoning", "output", "instructions", "context" })
                        cases.AddRange(await TextCases.GenerateAsync(d, 3, 2024, 200000, ct).ConfigureAwait(false));
                    foreach (CaseInstance c in cases.Where(x => x.Sessions[0].Turns.Count == 1))
                    {
                        GradeResult r = await TextCases.GradeAsync(c, c.Sessions[0].Turns[0].Reference.Text, ct).ConfigureAwait(false);
                        CoreAssert.True(r.Score >= 0.999, c.CaseId + " reference fails: " + String.Join("; ", r.Failed));
                    }
                }),
                new TestCaseDescriptor(_Suite, "SeedStable", "The same seed gives byte-identical cases for every text template", async ct =>
                {
                    foreach (string d in new string[] { "reasoning", "output", "instructions", "context" })
                    {
                        string a = JsonSerializer.Serialize(await TextCases.GenerateAsync(d, 2, 314, 200000, ct).ConfigureAwait(false), WaffleJsonContext.Default.ListCaseInstance);
                        string b = JsonSerializer.Serialize(await TextCases.GenerateAsync(d, 2, 314, 200000, ct).ConfigureAwait(false), WaffleJsonContext.Default.ListCaseInstance);
                        CoreAssert.True(a == b, d + " is stable");
                        string c2 = JsonSerializer.Serialize(await TextCases.GenerateAsync(d, 2, 315, 200000, ct).ConfigureAwait(false), WaffleJsonContext.Default.ListCaseInstance);
                        CoreAssert.True(a != c2, d + " changes with the seed");
                    }
                })
            });
        }

        private static async Task HintsFail(string dimension, string model, double max, CancellationToken token)
        {
            List<CaseInstance> cases = await TextCases.GenerateAsync(dimension, 2, 17, 32768, token).ConfigureAwait(false);
            foreach (CaseInstance c in cases)
            {
                string? hint;
                CoreAssert.True(c.Sessions[0].Turns[0].Hints.TryGetValue("flaw." + model, out hint), c.CaseId + " has a " + model + " hint");
                GradeResult r = await TextCases.GradeAsync(c, hint!, token).ConfigureAwait(false);
                CoreAssert.True(r.Score <= max, c.CaseId + " " + model + " scores " + r.Score.ToString("0.00", CultureInfo.InvariantCulture));
            }
        }
    }
}

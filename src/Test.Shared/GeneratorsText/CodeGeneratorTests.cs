namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Code;
    using Waffle.Graders;
    using Waffle.Hashing;
    using Waffle.Serialization;

    /// <summary>
    /// The code dimension: generated cases grade their own references, flaw hints fail, cases vary, trace outputs
    /// and complexity counts agree with values worked out by hand or by independent formulas, and the regexSpec and
    /// complexityClass checkers behave (including a catastrophic pattern that must time out without hanging).
    /// </summary>
    public static class CodeGeneratorTests
    {
        private const string _Suite = "Generators-Code";

        private static readonly string[] _Templates = new string[] { "code.trace", "code.complexity", "code.bug", "code.bug.none", "code.regex", "code.edit" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Code generators and checkers", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every code template's reference passes all of its checks", async ct =>
                {
                    foreach (string id in _Templates)
                    {
                        List<CaseInstance> cases = await TextCases.GenerateAsync(id, 40, 77, 200000, ct).ConfigureAwait(false);
                        CoreAssert.True(cases.Count == 40 && cases.All(c => c.TemplateId == id && c.Dimension == "code"), id + " generates 40 code cases");
                        foreach (CaseInstance c in cases)
                        {
                            GradeResult g = await TextCases.GradeAsync(c, c.Sessions[0].Turns[0].Reference.Text, ct).ConfigureAwait(false);
                            CoreAssert.True(g.Score >= 0.999, c.CaseId + " reference scored " + g.Score + ": " + String.Join("; ", g.Failed));
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "FlawHintsFail", "Every CodeGuesser hint fails its case; trace, bug and complexity hints fail every check", async ct =>
                {
                    foreach (string id in _Templates)
                    {
                        foreach (CaseInstance c in await TextCases.GenerateAsync(id, 25, 78, 200000, ct).ConfigureAwait(false))
                        {
                            string? hint;
                            CoreAssert.True(c.Sessions[0].Turns[0].Hints.TryGetValue("flaw." + CodeGuesserHint.Name, out hint), c.CaseId + " has a CodeGuesser hint");
                            GradeResult g = await TextCases.GradeAsync(c, hint!, ct).ConfigureAwait(false);
                            CoreAssert.True(g.Score < 0.999, c.CaseId + " flaw hint passed");
                            if (id != "code.regex" && id != "code.edit") CoreAssert.True(g.Score == 0, c.CaseId + " flaw hint scored " + g.Score);
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives the same cases", async ct =>
                {
                    foreach (string id in _Templates)
                    {
                        List<CaseInstance> a = await TextCases.GenerateAsync(id, 5, 9, 200000, ct).ConfigureAwait(false);
                        List<CaseInstance> b = await TextCases.GenerateAsync(id, 5, 9, 200000, ct).ConfigureAwait(false);
                        CoreAssert.Equal(String.Join("\n", a.Select(Key)), String.Join("\n", b.Select(Key)), id + " is deterministic");
                    }
                }),
                new TestCaseDescriptor(_Suite, "Variety", "Each code template yields at least 300 distinct cases in 320 variants, and both languages", async ct =>
                {
                    foreach (string id in _Templates)
                    {
                        List<CaseInstance> cases = await TextCases.GenerateAsync(id, 320, 3, 200000, ct).ConfigureAwait(false);
                        int distinct = cases.Select(Key).Distinct(StringComparer.Ordinal).Count();
                        CoreAssert.True(distinct >= 300, id + " has " + distinct + " distinct cases in 320 variants");
                        if (id != "code.regex")
                        {
                            CoreAssert.True(cases.Any(c => c.Parameters["language"] == "python") && cases.Any(c => c.Parameters["language"] == "javascript"), id + " uses both languages");
                            CoreAssert.True(cases.Select(c => c.Parameters["shape"]).Distinct().Count() >= 5, id + " uses at least 5 shapes");
                        }
                        else CoreAssert.Equal(CodeRegexFamilies.Count + 1, cases.Select(c => c.Parameters["family"]).Distinct().Count(), "regex families");
                    }
                }),
                Case("TraceByHand", "Trace programs print the values worked out by hand", () =>
                {
                    Expect(CodeTracePrograms.LoopMod(CodeLanguageEnum.Python, "total", 0, 0, 5, 2, 0, 1, 1), "8", "9");
                    Expect(CodeTracePrograms.LoopMod(CodeLanguageEnum.JavaScript, "acc", 10, 2, 7, 3, 1, 4, 2), "34", "48");
                    Expect(CodeTracePrograms.Digits(CodeLanguageEnum.JavaScript, "acc", 4721, 10, 0)!, "14", "10");
                    Expect(CodeTracePrograms.Digits(CodeLanguageEnum.Python, "acc", 4721, 10, 1)!, "7", "7");
                    Expect(CodeTracePrograms.Digits(CodeLanguageEnum.Python, "acc", 4721, 10, 2)!, "1274", "127");
                    Expect(CodeTracePrograms.Digits(CodeLanguageEnum.Python, "acc", 13, 2, 0)!, "3", "2");
                    Expect(CodeTracePrograms.Slice(CodeLanguageEnum.Python, "lanterns", 1, 4, 5, true), "a", "ae");
                    Expect(CodeTracePrograms.Slice(CodeLanguageEnum.JavaScript, "lanterns", 1, 4, 5, false), "rnsnt", "rnsnt");
                    Expect(CodeTracePrograms.Counts(CodeLanguageEnum.JavaScript, "abcabca", 3), "a12", "a15");
                    Expect(CodeTracePrograms.Counts(CodeLanguageEnum.Python, "bbaac", 5), "b13", "b18");
                    Expect(CodeTracePrograms.Calls(CodeLanguageEnum.Python, "scale", "halve", 3, 1, 5, 10, 0), "-20", "1");
                    Expect(CodeTracePrograms.Calls(CodeLanguageEnum.JavaScript, "grow", "fold", 2, 3, 4, 7, 1), "32", "18");
                    Expect(CodeTracePrograms.Calls(CodeLanguageEnum.Python, "lift", "trim", 2, 1, 3, 4, 2), "21", "9");
                    Expect(CodeTracePrograms.Pairs(CodeLanguageEnum.Python, "count", 5, 3, 0, true), "3", "5");
                    Expect(CodeTracePrograms.Pairs(CodeLanguageEnum.JavaScript, "hits", 4, 2, 0, false), "5", "7");
                    Expect(CodeTracePrograms.Rotate(CodeLanguageEnum.JavaScript, "items", new List<long> { 1, 2, 3, 4, 5 }, 2, 0), "5", "7");
                    Expect(CodeTracePrograms.Filter(CodeLanguageEnum.Python, new List<long> { 3, 10, 12, 45, 7, 30 }, 3, 20, true), "34", "27");
                }),
                Case("TraceLineCounts", "Trace programs are 6 to 15 lines in both languages", () =>
                {
                    for (int i = 0; i < 400; i++)
                    {
                        CodeSnippet s = CodeTracePrograms.Random(SeededRandom.From(i, "lines"), i % 2 == 0 ? CodeLanguageEnum.Python : CodeLanguageEnum.JavaScript);
                        CoreAssert.True(s.Lines.Count >= 6 && s.Lines.Count <= 15, s.Shape + " has " + s.Lines.Count + " lines");
                    }
                }),
                Case("FunctionsByHand", "Function shapes return the values worked out by hand, correct and mutated", () =>
                {
                    MeanAboveShape mean = new MeanAboveShape();
                    CodeInput input = new CodeInput { Values = new List<long> { 12, 40, 7, 33 }, Argument = 10 };
                    CoreAssert.Equal("28", mean.Run(input, null).Render(CodeLanguageEnum.Python), "mean above 10");
                    CoreAssert.Equal("26", mean.Run(input, "obo").Render(CodeLanguageEnum.Python), "last value skipped");
                    CoreAssert.Equal("28.333333333333332", mean.Run(input, "div").Render(CodeLanguageEnum.JavaScript), "true division");
                    CoreAssert.Equal("None", mean.Run(input, "ret").Render(CodeLanguageEnum.Python), "missing return in Python");
                    CoreAssert.Equal("undefined", mean.Run(input, "ret").Render(CodeLanguageEnum.JavaScript), "missing return in JavaScript");
                    CoreAssert.Equal("1", mean.Run(input, "var").Render(CodeLanguageEnum.Python), "indexes 0, 1, 3 summed");
                    CodeInput pairs = new CodeInput { Values = new List<long> { 1, 4, 3, 2, 2 }, Argument = 4 };
                    CoreAssert.Equal("2", new CountPairsShape().Run(pairs, null).Render(CodeLanguageEnum.Python), "pairs summing to 4: (1,3) and (2,2)");
                    CoreAssert.Equal("4", new CountPairsShape().Run(pairs, "obo").Render(CodeLanguageEnum.Python), "self pairs of each 2 added");
                    CodeInput prices = new CodeInput { Values = new List<long> { 30, 20, 50, 10, 25 } };
                    CoreAssert.Equal("30", new MaxGainShape().Run(prices, null).Render(CodeLanguageEnum.Python), "20 to 50");
                    CoreAssert.Equal("50", new MaxGainShape().Run(prices, "init").Render(CodeLanguageEnum.Python), "lowest starts at 0");
                    CodeInput windows = new CodeInput { Values = new List<long> { 1, 9, 2, 8, 8 }, Argument = 2 };
                    CoreAssert.Equal("8", new BestWindowShape().Run(windows, null).Render(CodeLanguageEnum.Python), "best pair 8 + 8");
                    CoreAssert.Equal("5", new BestWindowShape().Run(windows, "obo").Render(CodeLanguageEnum.Python), "last window skipped: 1 + 9 or 2 + 8");
                    CodeInput capped = new CodeInput { Values = new List<long> { 5, 30, 12 }, Argument = 10 };
                    CoreAssert.Equal("25", new CappedSumShape().Run(capped, null).Render(CodeLanguageEnum.Python), "5 + 10 + 10");
                    CoreAssert.Equal("15.0", CodeValue.Float(15).Render(CodeLanguageEnum.Python), "Python float repr");
                    CoreAssert.Equal("15", CodeValue.Float(15).Render(CodeLanguageEnum.JavaScript), "JavaScript number");
                }),
                Case("FunctionSites", "Function shapes are 10 to 20 lines and every mutation changes only its own site line", () =>
                {
                    foreach (ICodeFunctionShape shape in CodeFunctionShapes.All)
                    {
                        foreach (CodeLanguageEnum lang in new CodeLanguageEnum[] { CodeLanguageEnum.Python, CodeLanguageEnum.JavaScript })
                        {
                            CodeFunction good = shape.Write(lang, "f", null);
                            CoreAssert.True(good.Lines.Count >= 10 && good.Lines.Count <= 20, shape.Id + " " + lang + " has " + good.Lines.Count + " lines");
                            foreach (CodeMutation m in shape.Mutations)
                            {
                                CodeFunction bad = shape.Write(lang, "f", m.Key);
                                CoreAssert.Equal(good.Lines.Count, bad.Lines.Count, shape.Id + "/" + m.Key + " line count");
                                List<int> changed = Enumerable.Range(0, good.Lines.Count).Where(i => good.Lines[i] != bad.Lines[i]).ToList();
                                CoreAssert.True(changed.Count == 1 && changed[0] + 1 == bad.Sites[m.Key], shape.Id + "/" + m.Key + " " + lang + " changes only line " + bad.Sites[m.Key]);
                            }
                        }
                    }
                }),
                Case("ComplexityCounts", "Complexity counts agree with closed-form formulas", () =>
                {
                    int checkedCount = 0;
                    for (int i = 0; i < 600; i++)
                    {
                        CodeLanguageEnum lang = i % 2 == 0 ? CodeLanguageEnum.Python : CodeLanguageEnum.JavaScript;
                        ComplexityProgram p = CodeComplexityPrograms.Random(SeededRandom.From(i, "count"), lang);
                        string code = p.Text();
                        long n = Int64.Parse(Regex.Match(p.Call, @"\((\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
                        long? expected = null;
                        switch (p.Shape)
                        {
                            case "constLoop":
                                expected = Num(code, lang == CodeLanguageEnum.Python ? @"range\((\d+)\)" : @"i < (\d+)");
                                break;
                            case "fixedInner":
                                expected = n * Num(code, lang == CodeLanguageEnum.Python ? @"range\((\d+)\)" : @"j < (\d+)");
                                break;
                            case "triangle":
                                expected = n * (n - 1) / 2;
                                break;
                            case "sequential":
                                expected = n;
                                break;
                            case "halving":
                                expected = HalvingSteps(n, Num(code, lang == CodeLanguageEnum.Python ? @"n //= (\d)" : @"n / (\d)"));
                                break;
                            case "exponential":
                                expected = code.Contains("(n - 2)", StringComparison.Ordinal) ? 2 * Fib(n + 1) - 1 : (1L << (int)n) - 1;
                                break;
                            case "memo":
                                expected = code.Contains("(n - 3, memo)", StringComparison.Ordinal) ? 3 * n - 5 : 2 * n - 1;
                                break;
                        }
                        if (expected == null) continue;
                        checkedCount++;
                        CoreAssert.Equal(expected.Value, p.Count, p.Shape + " " + p.Call);
                    }
                    CoreAssert.True(checkedCount > 200, "checked " + checkedCount + " programs");
                }),
                Case("ComplexityCanonical", "complexityClass accepts the usual spellings and rejects others", () =>
                {
                    string[][] pairs = new string[][]
                    {
                        new string[] { "O(n^2)", "n^2" }, new string[] { "O(n²)", "n^2" }, new string[] { "O(n*n)", "n^2" }, new string[] { "O(N^2)", "n^2" },
                        new string[] { "O(n**2)", "n^2" }, new string[] { "**O(n^2)**", "n^2" }, new string[] { "quadratic", "n^2" }, new string[] { "O(n log n)", "n log n" },
                        new string[] { "O(nlogn)", "n log n" }, new string[] { "O(n * log(n))", "n log n" }, new string[] { "O(log n)", "log n" }, new string[] { "O(lg n)", "log n" },
                        new string[] { "O(log2(n))", "log n" }, new string[] { "Θ(n)", "n" }, new string[] { "O(1)", "1" }, new string[] { "O(2^n)", "2^n" },
                        new string[] { "O(n³)", "n^3" }, new string[] { "O(n) time", "n" }
                    };
                    foreach (string[] p in pairs) CoreAssert.Equal(p[1], ComplexityClassChecker.Canonical(p[0]), p[0]);
                    foreach (string bad in new string[] { "O(n^4)", "n", "fast", "O(sqrt n)", "" }) CoreAssert.True(ComplexityClassChecker.Canonical(bad) == null, bad + " is not a class");
                    Dictionary<string, string> args = new Dictionary<string, string> { ["expected"] = "n log n" };
                    CoreAssert.True(Pass(new ComplexityClassChecker(), args, "Outer loop n, inner log n.\nANSWER: O(n log n)\nCOUNT: 12"), "passes");
                    CoreAssert.True(!Pass(new ComplexityClassChecker(), args, "ANSWER: O(n^2)"), "wrong class fails");
                    CoreAssert.True(!Pass(new ComplexityClassChecker(), args, "It is n log n."), "no answer line fails");
                }),
                Case("RegexChecker", "regexSpec extracts the pattern from backticks and scores compiles, positives and negatives", () =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string> { ["positives"] = "AB-1234\nZZ-0000", ["negatives"] = "A-1234\nAB-123\nab-1234" };
                    CoreAssert.True(Pass(new RegexSpecChecker(), args, "ANSWER: `[A-Z]{2}-[0-9]{4}`"), "exact pattern");
                    CoreAssert.True(Pass(new RegexSpecChecker(), args, "ANSWER: `^[A-Z]{2}-\\d{4}$`"), "anchors allowed");
                    CoreAssert.True(Pass(new RegexSpecChecker(), args, "ANSWER: [A-Z][A-Z]-[0-9]{4}"), "no backticks");
                    CoreAssert.True(Pass(new RegexSpecChecker(), new Dictionary<string, string> { ["positives"] = "aaa\n", ["negatives"] = "b" }, "ANSWER: `a*`"), "a trailing star is kept");
                    List<CheckResult> loose = Run(new RegexSpecChecker(), args, "ANSWER: `[A-Za-z]+-[0-9]+`");
                    CoreAssert.Equal("c.compiles:Passed,c.positives:Passed,c.negatives:Failed", String.Join(",", loose.Select(r => r.Id + ":" + r.Status)), "loose pattern");
                    List<CheckResult> broken = Run(new RegexSpecChecker(), args, "ANSWER: `[A-Z{2`");
                    CoreAssert.True(broken.All(r => r.Status == CheckStatusEnum.Failed) && broken[0].Evidence!.Contains("does not compile", StringComparison.Ordinal), "broken pattern");
                    CoreAssert.True(Run(new RegexSpecChecker(), args, "no answer").All(r => r.Status == CheckStatusEnum.Failed), "no answer line");
                }),
                Case("RegexCatastrophic", "regexSpec stops a catastrophic pattern by timeout instead of hanging", () =>
                {
                    string evil = new string('a', 40) + "!";
                    Dictionary<string, string> args = new Dictionary<string, string> { ["positives"] = "ab\n" + evil + "\n" + evil + "\n" + evil, ["negatives"] = evil + "\n" + evil };
                    Stopwatch sw = Stopwatch.StartNew();
                    List<CheckResult> r = Run(new RegexSpecChecker(), args, "ANSWER: `(a+)+b`");
                    sw.Stop();
                    CoreAssert.True(sw.Elapsed < TimeSpan.FromSeconds(5), "took " + sw.ElapsedMilliseconds + " ms");
                    CheckResult pos = r.Single(x => x.Id == "c.positives");
                    CoreAssert.True(pos.Status == CheckStatusEnum.Failed && pos.Evidence!.Contains("timed out", StringComparison.Ordinal), "positives time out: " + pos.Evidence);
                    CoreAssert.True(r.Single(x => x.Id == "c.negatives").Status == CheckStatusEnum.Failed, "negatives fail");
                    List<CheckResult> neg = Run(new RegexSpecChecker(), new Dictionary<string, string> { ["positives"] = "ab", ["negatives"] = evil }, "ANSWER: `(a+)+b`");
                    CoreAssert.True(neg.Single(x => x.Id == "c.positives").Status == CheckStatusEnum.Passed, "positive matches");
                    CoreAssert.True(neg.Single(x => x.Id == "c.negatives").Evidence!.Contains("timed out", StringComparison.Ordinal), "negatives time out");
                }),
                Case("RegexFamilies", "Every regex family's reference separates its strings and its loose pattern does not, over many seeds", () =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        RegexSpec spec = CodeRegexFamilies.Build(SeededRandom.From(i, "families"), i % CodeRegexFamilies.Count);
                        List<string> pos = Enumerable.Range(0, 20).Select(_ => spec.Positive()).ToList();
                        List<string> neg = spec.Negatives.SelectMany(n => Enumerable.Range(0, 3).Select(_ => n())).ToList();
                        CodeRegexGenerator.Verify(spec, pos, neg);
                    }
                })
            });
        }

        private static void Expect(CodeSnippet s, string output, string misread)
        {
            CoreAssert.Equal(output, s.Output, s.Shape + " output of\n" + s.Text());
            CoreAssert.Equal(misread, s.Misread, s.Shape + " misreading of\n" + s.Text());
        }

        private static long Num(string code, string pattern)
        {
            return Int64.Parse(Regex.Match(code, pattern).Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static long HalvingSteps(long n, long b)
        {
            // floor(n / b^k) <= 1 exactly when n < 2 * b^k, so the loop runs for the smallest such k.
            long k = 0;
            long power = 1;
            while (2 * power <= n)
            {
                power *= b;
                k++;
            }
            return k;
        }

        private static long Fib(long n)
        {
            long a = 0;
            long b = 1;
            for (long i = 0; i < n; i++)
            {
                long t = a + b;
                a = b;
                b = t;
            }
            return a;
        }

        private static string Key(CaseInstance c)
        {
            return JsonSerializer.Serialize(c.Sessions, WaffleJsonContext.Default.ListSessionScript) + "\n" + JsonSerializer.Serialize(c.Graders, WaffleJsonContext.Default.ListGraderSpec);
        }

        private static bool Pass(ICaseChecker checker, Dictionary<string, string> args, string response)
        {
            return Run(checker, args, response).All(r => r.Status == CheckStatusEnum.Passed);
        }

        private static List<CheckResult> Run(ICaseChecker checker, Dictionary<string, string> args, string response)
        {
            CheckerContext ctx = new CheckerContext { Check = new CheckSpec { Id = "c", Checker = checker.Name, Args = args }, Response = response };
            return checker.Check(ctx);
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }
    }
}

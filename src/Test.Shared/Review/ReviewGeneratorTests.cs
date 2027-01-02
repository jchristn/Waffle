namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators;
    using Waffle.Generators.Review;
    using Waffle.Generators.Review.Security;
    using Waffle.Graders;
    using Waffle.Hashing;
    using Waffle.Suites;

    /// <summary>
    /// The parts that make changes: marked source, seeding, diffs, scenarios, the fixed changes and the generator options.
    /// </summary>
    public static class ReviewGeneratorTests
    {
        private const string _Suite = "Generators-Review";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Review generators", new List<TestCaseDescriptor>
            {
                ReviewKit.Sync(_Suite, "MarkedSource", "Marked source gives the file before and after, and helpers fill the slots", () =>
                {
                    ReviewFile f = File(" |a\n~|\n-|old\n+x|new\n+x|more\n |z", "h1\nh2");
                    CoreAssert.Equal("a,h1,h2,old,z", String.Join(",", f.Before()), "before");
                    CoreAssert.Equal("a,h1,h2,new,more,z", String.Join(",", f.After()), "after");
                    CoreAssert.Equal(4, f.NumberAfter(4), "number of the first added line");
                    CoreAssert.Equal("a,z", String.Join(",", File(" |a\n~|\n |z").After()), "an empty slot adds nothing");
                    CoreAssert.Throws<FormatException>(() => File("no mark"), "no mark");
                    CoreAssert.Throws<FormatException>(() => File("?|x"), "unknown mark");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewSource.Parse(null!, new List<string>()), "null source");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewSource.Parse(" |a", null!), "null helpers");
                    CoreAssert.Throws<ArgumentOutOfRangeException>(() => f.NumberAfter(-1), "index -1");
                    CoreAssert.Throws<ArgumentOutOfRangeException>(() => f.NumberAfter(f.Lines.Count), "index past the end");
                }),
                ReviewKit.Sync(_Suite, "Seeding", "Edited, removed and nearby parts get the right lines after the change", () =>
                {
                    const string source = " |one\n+a|two\n+a|three\n+b|four\n+c|five\n |six";
                    ReviewFile f = File(source);
                    List<ReviewSeed> s = ReviewSource.Seed(f, new List<ReviewDefect> { new ReviewDefect("d1", "text", "k").Edit("a", "TWO\nEXTRA\nTHREE"), new ReviewDefect("d2", "text", "k").Edit("b", ""), new ReviewDefect("d3", "text", "k").Near("c") });
                    CoreAssert.Equal("one,TWO,EXTRA,THREE,five,six", String.Join(",", f.After()), "after");
                    CoreAssert.Equal("d1:2-4 d2:4-5 d3:5-5", String.Join(" ", s.Select(x => x.Item.Id + ":" + x.Item.Locations![0].StartLine + "-" + x.Item.Locations![0].EndLine)), "places");
                    CoreAssert.Throws<InvalidOperationException>(() => ReviewSource.Seed(File(source), new List<ReviewDefect> { new ReviewDefect("d", "t", "k").Edit("zz", "x") }), "unknown part");
                    CoreAssert.Throws<InvalidOperationException>(() => ReviewSource.Seed(File(source), new List<ReviewDefect> { new ReviewDefect("d", "t", "k").Edit("a", "x"), new ReviewDefect("e", "t", "k").Edit("a", "y") }), "overlapping defects");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewSource.Seed(null!, new List<ReviewDefect>()), "null file");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewSource.Seed(f, null!), "null defects");
                }),
                ReviewKit.Sync(_Suite, "ShortestDiff", "A line removed and added again unchanged is context, and places stay right", () =>
                {
                    ReviewFile f = File(" |a\n-|if old\n-|  same\n+g|if skip\n+c|if new\n+s|  same\n |z\n+t|tail");
                    List<ReviewSeed> s = ReviewSource.Seed(f, new List<ReviewDefect> { new ReviewDefect("d", "t", "k").Edit("c", "if bad"), new ReviewDefect("e", "t", "k").Edit("t", "") });
                    CoreAssert.Equal(1, f.Diff().Split('\n').Count(l => l.EndsWith("  same", StringComparison.Ordinal)), "shown once");
                    CoreAssert.True(f.Diff().Contains("\n   same\n", StringComparison.Ordinal), "as context");
                    CoreAssert.Equal("a,if skip,if bad,  same,z", String.Join(",", f.After()), "after");
                    CoreAssert.Equal(3, s[0].Item.Locations![0].StartLine, "place of the edited line");
                    CoreAssert.Equal("5-5", s[1].Item.Locations![0].StartLine + "-" + s[1].Item.Locations![0].EndLine, "place of the line missing at the end");
                }),
                ReviewKit.Sync(_Suite, "RandomDiffs", "3000 random files: the diff applies to the file before and gives the file after", () =>
                {
                    SeededRandom random = SeededRandom.From(21, "diffs");
                    for (int n = 0; n < 3000; n++)
                    {
                        ReviewFile f = new ReviewFile { Path = "f.txt", Lines = Enumerable.Range(0, random.Range(1, 40)).Select(i => new ReviewLine { Text = "t" + random.Next(6), Kind = random.Next(5) == 0 ? ReviewLineEnum.Added : random.Next(6) == 0 ? ReviewLineEnum.Removed : ReviewLineEnum.Context }).ToList() };
                        ReviewFile same = new ReviewFile { Path = "f.txt", Lines = f.Lines };
                        ReviewSource.Seed(same, new List<ReviewDefect>());
                        CoreAssert.True(f.Before().SequenceEqual(same.Before()) && f.After().SequenceEqual(same.After()), "seeding nothing keeps both sides");
                        foreach (ReviewFile x in new ReviewFile[] { f, same })
                        {
                            string diff = x.Diff();
                            if (diff.Length == 0)
                            {
                                CoreAssert.True(x.Before().SequenceEqual(x.After()), "no diff, no change");
                                continue;
                            }
                            CoreAssert.True(DiffReader.Apply(x.Before(), DiffReader.Files(diff)["f.txt"]).SequenceEqual(x.After()), "diff " + n + "\n" + diff);
                        }
                    }
                }),
                ReviewKit.Sync(_Suite, "DiffReaderCanFail", "The reader used by these tests refuses wrong numbers, counts and lines", () =>
                {
                    ReviewFile f = File(" |a\n |b\n |c\n |d\n |e\n+x|n\n |f");
                    List<string> hunks = DiffReader.Files(f.Diff())["f.txt"];
                    CoreAssert.True(DiffReader.Apply(f.Before(), hunks).SequenceEqual(f.After()), "the right diff applies");
                    foreach (string header in new string[] { "@@ -2,4 +3,5 @@", "@@ -3,4 +4,5 @@", "@@ -3,5 +3,5 @@", "@@ -3,4 +3,4 @@", "@@ broken @@" })
                        CoreAssert.Throws<InvalidOperationException>(() => DiffReader.Apply(f.Before(), hunks.Skip(1).Prepend(header).ToList()), header);
                    CoreAssert.Throws<InvalidOperationException>(() => DiffReader.Apply(f.Before(), hunks.Select(l => l == " d" ? " D" : l).ToList()), "other context");
                }),
                ReviewKit.Sync(_Suite, "Scenarios", "Every scenario has several languages and defects; every language has scenarios enough for three tasks", () =>
                {
                    CoreAssert.Equal(5, ReviewSecurityScenarios.All.Count, "scenarios about security");
                    CoreAssert.Equal(10, ReviewScenarios.All.Count, "scenarios");
                    CoreAssert.Equal(10, ReviewScenarios.All.Select(s => s.Id).Distinct().Count(), "ids");
                    foreach (ReviewScenario s in ReviewScenarios.All.Concat(ReviewSecurityScenarios.All))
                    {
                        CoreAssert.True(s.Snippets.Count >= 2 && s.Snippets.Select(x => x.Language).Distinct().Count() == s.Snippets.Count, s.Id + " languages");
                        foreach (ReviewSnippet x in s.Snippets)
                        {
                            CoreAssert.True(x.Defects.Count >= 3 && x.Defects.Select(d => d.Id).Distinct().Count() == x.Defects.Count, s.Id + " " + x.Language + " defects");
                            List<ReviewLine> clean = ReviewSource.Parse(x.Source, new List<string>());
                            foreach (ReviewDefect d in x.Defects)
                                foreach (KeyValuePair<string, string> e in d.Edits)
                                {
                                    string was = String.Join("\n", clean.Where(l => l.Region == e.Key).Select(l => l.Text));
                                    CoreAssert.True(was.Length > 0 && was != e.Value, s.Id + " " + x.Language + " " + d.Id + " must change " + e.Key);
                                }
                        }
                    }
                    foreach (ReviewLanguageEnum l in Enum.GetValues<ReviewLanguageEnum>()) CoreAssert.True(ReviewScenarios.All.Count(s => s.Snippets.Any(x => x.Language == l)) >= 3, l.ToString());
                }),
                ReviewKit.Sync(_Suite, "EveryDefectDistinct", "Every defect in every scenario is found by its own description and by no other defect's", () =>
                {
                    HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < 6000; i++)
                    {
                        SeededRandom random = SeededRandom.From(3, "defects", i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        ReviewChange c = i % 4 == 3 ? ReviewBuilder.Build(random, ReviewSecurityScenarios.All, 1 + i % 3, 1 + i % 3) : ReviewBuilder.Build(random, 1 + i % 3, 1 + i % 3);
                        CoreAssert.True(c.Seeds.Count >= 1 && c.Seeds.Count <= 1 + i % 3, "count of defects");
                        CoreAssert.Equal(c.Seeds.Count, c.Seeds.Select(s => s.Item.Id).Distinct().Count(), c.Id + " item ids");
                        CheckSpec spec = new CheckSpec { Id = "r", Items = c.Seeds.Select(s => s.Item).ToList(), Distractors = ReviewUnrelated.For(c), Review = new ReviewSpec { MaxUnrelated = 0 } };
                        ReviewKit.Expect(spec, ReviewWriter.Reply(i % 2 == 0, "REQUEST_CHANGES", c.Seeds), String.Join(" ", c.Seeds.Select(s => s.Item.Id + "+ at." + s.Item.Id + "+")) + " precision+ verdict+", c.Language + " " + c.Id);
                        foreach (ReviewSeed s in c.Seeds)
                        {
                            seen.Add(c.Language + "/" + s.Item.Id);
                            CoreAssert.True(!s.Description.Contains('$') && !c.Diff().Contains("$noun", StringComparison.Ordinal), "names are filled in");
                            List<string> others = c.Seeds.Where(o => o != s && o.Item.Keywords.Any(k => ResponseText.ContainsKeyword(s.Description, k))).Select(o => o.Item.Id).ToList();
                            CoreAssert.True(others.Count == 0, c.Language + " " + s.Item.Id + " is also found as " + String.Join(", ", others));
                        }
                    }
                    int all = ReviewScenarios.All.Concat(ReviewSecurityScenarios.All).Sum(s => s.Snippets.Sum(x => x.Defects.Count));
                    CoreAssert.True(seen.Count >= all, "all " + all + " defects appear, saw " + seen.Count);
                }),
                ReviewKit.Sync(_Suite, "LabeledFindings", "Findings worded by hand are credited at the right place, and vague remarks there are not", () =>
                {
                    List<ReviewChange> changes = ReviewFixedChanges.All(true);
                    for (int i = 0; i < 4000; i++) changes.Add(ReviewBuilder.Build(SeededRandom.From(8, "labeled", i.ToString(System.Globalization.CultureInfo.InvariantCulture)), 1, 1));
                    for (int i = 0; i < 1000; i++) changes.Add(ReviewBuilder.Build(SeededRandom.From(9, "labeled", i.ToString(System.Globalization.CultureInfo.InvariantCulture)), ReviewSecurityScenarios.All, 1, 1));
                    HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (ReviewChange c in changes)
                        foreach (ReviewSeed s in c.Seeds.Where(x => seen.Add(c.Language + c.Id + x.Item.Id)))
                        {
                            CoreAssert.True(LabeledFindings.Right.ContainsKey(s.Item.Id), "no labeled findings for " + s.Item.Id);
                            foreach (string text in LabeledFindings.Right[s.Item.Id]) CoreAssert.Equal(1, FoundAtPlace(s.Item, text), c.Language + " " + s.Item.Id + ": " + text);
                            foreach (string text in LabeledFindings.Vague) CoreAssert.Equal(0, FoundAtPlace(s.Item, text), c.Language + " " + s.Item.Id + ": " + text);
                        }
                    CoreAssert.True(seen.Count >= 90, "defects looked at: " + seen.Count);
                    CoreAssert.True(ReviewPlaceWords.For("no such defect") == null, "unknown defect");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewPlaceWords.For(null!), "null defect");
                }),
                ReviewKit.Sync(_Suite, "CleanIsClean", "A clean change is the verified source of its scenario: no defect's text is in it", () =>
                {
                    for (int i = 0; i < 2000; i++)
                    {
                        ReviewChange c = ReviewBuilder.Build(SeededRandom.From(4, "clean", i.ToString(System.Globalization.CultureInfo.InvariantCulture)), 1 + i % 3, 0);
                        CoreAssert.Equal(0, c.Seeds.Count, "seeds");
                        CoreAssert.True(c.Diff().Length > 0, "it changes something");
                        foreach (ReviewFile f in c.Files.Where(x => x.Path != "CHANGELOG.md")) CoreAssert.True(IsClean(f, c.Language), "the changed lines of " + f.Path + " are those of a scenario:\n" + f.Diff());
                        ReviewChange bad = ReviewBuilder.Build(SeededRandom.From(4, "bad", i.ToString(System.Globalization.CultureInfo.InvariantCulture)), 1, 1);
                        CoreAssert.True(!IsClean(bad.Files[0], bad.Language), "a defect is noticed: " + bad.Seeds[0].Item.Id);
                    }
                }),
                ReviewKit.Sync(_Suite, "FixedChanges", "Eight fixed changes, each once with defects and once done right, for the same request", () =>
                {
                    List<ReviewChange> bad = ReviewFixedChanges.All(true);
                    List<ReviewChange> good = ReviewFixedChanges.All(false);
                    CoreAssert.Equal(8, bad.Count, "defective");
                    CoreAssert.Equal(8, good.Count, "clean");
                    for (int i = 0; i < 8; i++)
                    {
                        CoreAssert.True(bad[i].Seeds.Count >= 1 && good[i].Seeds.Count == 0, bad[i].Id + " seeds");
                        CoreAssert.Equal(bad[i].Request, good[i].Request, "request");
                        CoreAssert.True(bad[i].Files[0].Before().SequenceEqual(good[i].Files[0].Before()), bad[i].Id + " starts from the same file");
                        CoreAssert.True(!bad[i].Files[0].After().SequenceEqual(good[i].Files[0].After()), bad[i].Id + " differs");
                        foreach (ReviewSeed s in bad[i].Seeds) CoreAssert.True(s.Item.Locations!.Count > 0 && s.Item.Keywords.Any(k => ResponseText.ContainsKeyword(s.Description, k)), bad[i].Id + " " + s.Item.Id);
                    }
                }),
                ReviewKit.Sync(_Suite, "FixedNames", "The names of a ledger change vary together: defects are found by their descriptions, and no old name is left", () =>
                {
                    HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                    List<ReviewChange> plain = ReviewFixedChanges.All(true);
                    for (int i = 0; i < 500; i++)
                    {
                        List<ReviewChange> bad = ReviewFixedChanges.Varied(true, SeededRandom.From(5, "names", i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                        List<ReviewChange> good = ReviewFixedChanges.Varied(false, SeededRandom.From(5, "names", i.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                        for (int k = 0; k < 8; k++)
                        {
                            ReviewChange c = bad[k];
                            seen.Add(c.Request + String.Join("\n", c.Files[0].After()));
                            CoreAssert.Equal(plain[k].Id + String.Join(",", plain[k].Seeds.Select(s => s.Item.Id)), c.Id + String.Join(",", c.Seeds.Select(s => s.Item.Id)), "the same defects");
                            CoreAssert.Equal(c.Request, good[k].Request, "request");
                            CoreAssert.True(c.Files[0].Before().SequenceEqual(good[k].Files[0].Before()), c.Id + " starts from the same file");
                            string all = c.Request + String.Join("\n", c.Files[0].After()) + String.Join("\n", c.Seeds.Select(s => s.Description + String.Join("\n", s.Item.Keywords)));
                            CoreAssert.True(!System.Text.RegularExpressions.Regex.IsMatch(all, @"\b(?:an|An) (?:wallet|purse|budget|fund)|\b(?:a|A) (?:account|auditor|inspector|observer|examiner|assessor)"), "articles: " + all);
                            CoreAssert.True(c.Request.Contains(c.Files[0].Path, StringComparison.Ordinal), "the request names the file");
                            CheckSpec spec = new CheckSpec { Id = "r", Items = c.Seeds.Select(s => s.Item).ToList(), Distractors = ReviewUnrelated.For(c), Review = new ReviewSpec { MaxUnrelated = 0 } };
                            ReviewKit.Expect(spec, ReviewWriter.Reply(i % 2 == 0, "REQUEST_CHANGES", c.Seeds), String.Join(" ", c.Seeds.Select(s => s.Item.Id + "+ at." + s.Item.Id + "+")) + " precision+ verdict+", c.Id);
                        }
                    }
                    CoreAssert.True(seen.Count > 2000, "different changes: " + seen.Count);
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewFixedChanges.Varied(true, null!), "null");
                }),
                ReviewKit.Sync(_Suite, "Unrelated", "Unrelated kinds never name what a change is about", () =>
                {
                    ReviewChange sql = ReviewFixedChanges.All(true).Single(c => c.Id == "ledger-search");
                    CoreAssert.True(!ReviewUnrelated.For(sql).Any(i => i.Id == "injection"), "injection is related to the search");
                    CoreAssert.True(ReviewUnrelated.For(sql).Count >= 8, "enough kinds remain");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewUnrelated.For(null!), "null");
                }),
                ReviewKit.Sync(_Suite, "ChangelogSaysWhatChanged", "An entry of the changelog describes its change, so reporting a poor entry is a false finding", () =>
                {
                    int entries = 0;
                    for (int seed = 0; seed < 600; seed++)
                    {
                        ReviewChange change = ReviewBuilder.Build(SeededRandom.From(seed, "review-notes"), 1 + seed % 3, seed % 4);
                        ReviewFile? log = change.Files.FirstOrDefault(f => f.Path == "CHANGELOG.md");
                        if (log == null) continue;
                        List<string> added = log.After().Except(log.Before()).ToList();
                        CoreAssert.Equal(change.Files.Count - 1, added.Count, "one entry for each task, seed " + seed);
                        foreach (string entry in added)
                        {
                            entries++;
                            string text = entry.Substring(entry.IndexOf("`: ", StringComparison.Ordinal) + 3);
                            CoreAssert.True(text.Length >= 40 && text.EndsWith('.'), "a sentence: " + entry);
                            CoreAssert.True(!entry.Contains("see the request", StringComparison.OrdinalIgnoreCase) && !entry.Contains('$'), "a placeholder: " + entry);
                        }
                    }
                    CoreAssert.True(entries > 200, "entries looked at: " + entries);
                    CoreAssert.Throws<ArgumentException>(() => new ReviewScenario("id", "request", " ", "name"), "blank note");
                }),
                ReviewKit.Sync(_Suite, "BuilderArguments", "The builder refuses counts outside its range", () =>
                {
                    SeededRandom r = SeededRandom.From(1, "x");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewBuilder.Build(null!, 1, 0), "null");
                    foreach (int tasks in new int[] { -1, 0, 4 }) CoreAssert.Throws<ArgumentOutOfRangeException>(() => ReviewBuilder.Build(r, tasks, 0), "tasks " + tasks);
                    foreach (int defects in new int[] { -1, 4 }) CoreAssert.Throws<ArgumentOutOfRangeException>(() => ReviewBuilder.Build(r, 1, defects), "defects " + defects);
                    CoreAssert.Throws<ArgumentException>(() => ReviewWriter.Prompt(new ReviewChange(), true, "", "NO", 0), "blank word");
                    CoreAssert.Throws<ArgumentOutOfRangeException>(() => ReviewWriter.Prompt(new ReviewChange(), true, "YES", "NO", -1), "opening");
                    CoreAssert.Throws<ArgumentException>(() => ReviewWriter.Reply(true, "NO", new List<ReviewSeed> { new ReviewSeed() }), "no place");
                    CoreAssert.Throws<WaffleConfigurationException>(() => new ReviewChange { Language = (ReviewLanguageEnum)9 }, "language");
                    CoreAssert.Throws<WaffleConfigurationException>(() => new ReviewLine { Kind = (ReviewLineEnum)9 }, "kind");
                }),
                ReviewKit.Sync(_Suite, "Options", "Unknown options are errors", () =>
                {
                    CoreAssert.Equal(1, Generate("{}").Count, "defaults work");
                    foreach (string bad in new string[] { "{\"format\":\"xml\"}", "{\"score\":\"speed\"}", "{\"tasks\":4}", "{\"tasks\":-1}", "{\"family\":\"other\"}" })
                        CoreAssert.Throws<SuiteValidationException>(() => Generate(bad), bad);
                    CoreAssert.Throws<ArgumentNullException>(() => new ReviewGenerator().Generate(null!), "null");
                })
            });
        }

        internal static int FoundAtPlace(SeededItem item, string text)
        {
            ReviewFinding f = new ReviewFinding { Text = text, File = item.Locations![0].File, StartLine = item.Locations[0].StartLine };
            return ReviewMatcher.Match(new ReviewReply { Findings = new List<ReviewFinding> { f } }, new List<SeededItem> { item }, new List<SeededItem>(), new ReviewSpec()).Found;
        }

        private static List<CaseInstance> Generate(string options)
        {
            CaseTemplate t = new CaseTemplate { Id = "review.test", SubDimension = "review.detection", Generator = "review", Options = System.Text.Json.JsonSerializer.Deserialize(options, Waffle.Serialization.WaffleJsonContext.Default.DictionaryStringJsonElement) };
            return new ReviewGenerator().Generate(new GeneratorContext { Template = t, Dimension = "review", Random = SeededRandom.From(1, "options") });
        }

        private static bool IsClean(ReviewFile file, ReviewLanguageEnum language)
        {
            List<string> changed = file.Lines.Where(l => l.Region.Length > 0).Select(l => l.Text).ToList();
            foreach (ReviewSnippet x in ReviewScenarios.All.Concat(ReviewSecurityScenarios.All).SelectMany(s => s.Snippets).Where(x => x.Language == language))
            {
                List<string> expected = ReviewSource.Parse(x.Source, new List<string>()).Where(l => l.Region.Length > 0).Select(l => l.Text).ToList();
                if (expected.Count == changed.Count && expected.Zip(changed).All(p => Fits(p.First, p.Second))) return true;
            }
            return false;
        }

        private static bool Fits(string template, string text)
        {
            string pattern = String.Join(".+", System.Text.RegularExpressions.Regex.Split(template, @"\$[A-Za-z]+\$").Select(System.Text.RegularExpressions.Regex.Escape));
            return System.Text.RegularExpressions.Regex.IsMatch(text, "^" + pattern + "$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        }

        private static ReviewFile File(string source, params string[] helpers)
        {
            return new ReviewFile { Path = "f.txt", Fence = "text", Lines = ReviewSource.Parse(source, helpers) };
        }
    }
}

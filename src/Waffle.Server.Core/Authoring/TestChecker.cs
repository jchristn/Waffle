namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Serialization;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Responses;
    using Waffle.Suites;

    /// <summary>
    /// Tries a written test: finds its problems, makes cases, and grades the correct answer and a reply. It calls no model.
    /// </summary>
    internal sealed class TestChecker
    {
        /// <summary>
        /// Most examples in an answer.
        /// </summary>
        internal const int MaxExamples = 5;

        // The seed with which a whole suite is validated. More variants than there, so a stored test passes there too.
        private const int _Seed = 1234;
        private const int _Variants = 12;
        private static readonly Regex _Field = new Regex(@"\$\.templates\[0\](\.\S+) (is not a known field|is required|is given twice)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        private readonly WaffleEvaluator _Evaluator;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="evaluator">Graders, checkers and generators.</param>
        internal TestChecker(WaffleEvaluator evaluator)
        {
            _Evaluator = Require.NotNull(evaluator, nameof(evaluator));
        }

        /// <summary>
        /// Try a test. What was found before a cancellation is in the answer.
        /// </summary>
        /// <param name="test">Test.</param>
        /// <param name="template">Its text in the case format.</param>
        /// <param name="place">Where it is.</param>
        /// <param name="reply">Reply to grade, or null.</param>
        /// <param name="example">Example it answers, 0 or more.</param>
        /// <param name="answer">Answer with the seed of the examples. The rest is filled in.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c>: the reply cannot be graded.</exception>
        internal async Task RunAsync(TestDefinition test, JsonObject template, TestPlace place, string? reply, int example, TestCheckResponse answer, CancellationToken token)
        {
            Require.NotNull(test, nameof(test));
            Require.NotNull(template, nameof(template));
            Require.NotNull(place, nameof(place));
            Require.Range(example, 0, MaxExamples - 1, nameof(example));
            Require.NotNull(answer, nameof(answer));
            answer.Valid = false;
            TestInspection found = new TestInspection();
            answer.Problems = found.Problems;
            answer.Warnings = found.Warnings;
            Dictionary<string, string>? fixture = place.Fixture(test.Tools?.Fixture);
            TestInspector.Inspect(test, place.Phrases, _Evaluator.Checkers, fixture, found);
            if (reply != null && (test.Turns?.Count > 1 || test.Tools != null)) throw ServerException.Invalid("reply", "invalid", "`reply` works only for a test with one turn and no tools.");

            LoadedSuites? loaded = Load(test, template, place, found);
            List<CaseInstance> cases = new List<CaseInstance>();
            // A text that would grow beyond all limits must not be filled in.
            if (loaded != null && !found.Problems.Any(p => p.Code == "tooLong")) cases = Examples(loaded, place, answer, found);
            if (cases.Count > 0)
            {
                // The correct answer of an incomplete test says nothing about its checks that are complete, so problems stay the first news.
                bool complete = found.Problems.Count < 1;
                await ReferenceAsync(cases[0], place, answer.Reference, complete ? found : null, token).ConfigureAwait(false);
                if (complete)
                {
                    HashSet<string> played = new HashSet<string>(StringComparer.Ordinal) { TestCopier.Content(cases[0]) };
                    foreach (CaseInstance c in cases.Skip(1).Concat(Generate(loaded!, _Seed, _Variants, found)).Where(c => played.Add(TestCopier.Content(c)))) await ReferenceAsync(c, place, null, found, token).ConfigureAwait(false);
                }
            }
            if (reply != null) await ReplyAsync(cases, place, reply, example, answer, token).ConfigureAwait(false);
            answer.Valid = found.Problems.Count < 1;
        }

        /// <summary>
        /// The cases of the first variants of a test.
        /// </summary>
        /// <param name="template">Text in the case format.</param>
        /// <param name="dimension">Dimension.</param>
        /// <param name="place">Where it is.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="variants">Number of variants, 1 or more.</param>
        /// <returns>Cases.</returns>
        /// <exception cref="SuiteValidationException">No case can be made.</exception>
        internal List<CaseInstance> Generate(JsonObject template, string dimension, TestPlace place, int seed, int variants)
        {
            Require.NotNull(place, nameof(place));
            List<string> errors = new List<string>();
            LoadedSuites loaded = Parse(template, dimension, place, errors);
            if (loaded.Suites.Count < 1) throw new SuiteValidationException(String.Join(" ", errors));
            return Generate(loaded, seed, variants);
        }

        private static LoadedSuites Parse(JsonObject template, string dimension, TestPlace place, List<string> errors)
        {
            LoadedSuites ret = new LoadedSuites { Phrases = place.Phrases };
            List<SuiteDocument> documents = place.Fixtures.Select(f => new SuiteDocument { Path = f.Key, Content = f.Value }).ToList();
            documents.Add(new SuiteDocument { Path = place.Path, Content = SuiteText.Create(place.SuiteId, String.IsNullOrWhiteSpace(dimension) ? "none" : dimension, template) });
            SuiteLoader.ParseSource("suite", documents, ret, new Dictionary<string, List<string>>(), errors);
            return ret;
        }


        private LoadedSuites? Load(TestDefinition test, JsonObject template, TestPlace place, TestInspection found)
        {
            bool known = found.Problems.Count > 0;
            List<string> errors = new List<string>();
            LoadedSuites ret = Parse(template, test.Dimension, place, errors);
            foreach (string error in errors)
            {
                Match match = _Field.Match(error);
                string field = TestInspector.Root + match.Groups[1].Value;
                if (!match.Success)
                {
                    // A wrong value that the inspection named already.
                    if (!known) Other(error, found);
                }
                else if (match.Groups[2].Value == "is not a known field") found.Problem(field, TestProblems.FieldUnknown, "The format has no field " + match.Groups[1].Value.Split('.').Last() + ".", "name", match.Groups[1].Value.Split('.').Last());
                else if (match.Groups[2].Value == "is given twice") found.Problem(field, TestProblems.Other, "The field is given twice.", "error", error);
                // The inspection says it with a better sentence.
                else if (!known) found.Problem(field, "required", "This field is required.");
            }
            if (ret.Suites.Count < 1) return null;
            // The library finds the same problems without their places. Only what the inspection did not see is new.
            if (found.Problems.Count < 1) foreach (string error in SuiteValidator.Validate(ret, _Evaluator.Generators, _Evaluator.Graders)) Other(error, found);
            return ret;
        }

        private static void Other(string error, TestInspection found)
        {
            found.Problem(TestInspector.Root, TestProblems.Other, error, "error", error);
        }

        private List<CaseInstance> Generate(LoadedSuites loaded, int seed, int variants)
        {
            CaseTemplate template = loaded.Suites[0].Suite.Templates[0];
            return _Evaluator.GenerateCases(loaded, new Selection { Requested = template.Id, Templates = new List<string> { template.Id }, Dimensions = new List<string> { loaded.Suites[0].Suite.Dimension } }, variants, seed, Int32.MaxValue);
        }

        private List<CaseInstance> Generate(LoadedSuites loaded, int seed, int variants, TestInspection found)
        {
            try
            {
                return Generate(loaded, seed, variants);
            }
            catch (WaffleException e)
            {
                // Without another problem this is news.
                if (found.Problems.Count < 1) Other(e.Message, found);
                return new List<CaseInstance>();
            }
        }

        // Different cases only. A test in which nothing varies has one.
        private List<CaseInstance> Examples(LoadedSuites loaded, TestPlace place, TestCheckResponse answer, TestInspection found)
        {
            List<CaseInstance> ret = new List<CaseInstance>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (CaseInstance c in Generate(loaded, answer.Seed, 4 * MaxExamples, found))
            {
                if (ret.Count >= MaxExamples) break;
                if (seen.Add(TestCopier.Content(c))) ret.Add(c);
            }
            try
            {
                answer.Examples = ret.Select(TestText.Preview).ToList();
            }
            catch (ServerException e)
            {
                found.Problem(TestInspector.Root, "tooLong", e.Message);
                return new List<CaseInstance>();
            }
            if (ret.Count == 1) found.Warning(TestInspector.Root, TestWarnings.NothingVaries, "Every case of this test is the same.");
            return ret;
        }

        private async Task ReferenceAsync(CaseInstance c, TestPlace place, List<TestCheckResult>? results, TestInspection? found, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            string variant = c.Variant.ToString(CultureInfo.InvariantCulture);
            if (found != null) foreach (string problem in CaseTextLint.Check(c)) Other(problem, found);
            using ReferenceSubject subject = new ReferenceSubject(new List<CaseInstance> { c });
            RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
            TrialOutcome outcome;
            try
            {
                outcome = await TrialRunner.RunAsync(c, gateway, new TrialRunSettings { MaxToolIterations = 50 }, token).ConfigureAwait(false);
            }
            catch (ArgumentException e)
            {
                // Tools that do not exist or that have one name. An incomplete test has its problems already.
                outcome = new TrialOutcome { Error = e.Message };
            }
            if (outcome.Error != null)
            {
                if (found != null) Other("The correct answer cannot be played: " + outcome.Error, found);
                return;
            }
            List<TestCheckResult> all = await GradeAsync(c, outcome.Transcript, place, token).ConfigureAwait(false);
            results?.AddRange(all);
            foreach (TestCheckResult result in found == null ? new List<TestCheckResult>() : all)
            {
                string evidence = result.Evidence ?? "";
                if (result.Status == TestResults.Failed && result.Required && !found!.Problems.Any(p => p.Code == TestProblems.ReferenceFails && p.Parameters["check"] == result.Id && p.Field == result.Field))
                    found.Problem(result.Field, TestProblems.ReferenceFails, "The correct answer does not pass the check " + result.Id + (evidence.Length < 1 ? "." : ": " + evidence), "check", result.Id, "evidence", evidence, "variant", variant);
                if (result.Status == TestResults.NotGraded && !result.Judged && !found!.Problems.Any(p => p.Code == TestProblems.CheckNotGraded && p.Field == result.Field))
                    found.Problem(result.Field, TestProblems.CheckNotGraded, "The check " + result.Id + " cannot be graded: " + evidence, "check", result.Id, "error", evidence);
            }
        }

        private async Task ReplyAsync(List<CaseInstance> cases, TestPlace place, string reply, int example, TestCheckResponse answer, CancellationToken token)
        {
            answer.Reply = new List<TestCheckResult>();
            if (cases.Count < 1) return;
            if (example >= cases.Count) throw ServerException.Invalid("example", "outOfRange", "`example` must be below " + cases.Count.ToString(CultureInfo.InvariantCulture) + ", the number of different examples.");
            SessionTranscript session = new SessionTranscript();
            session.TurnResponses.Add(reply);
            TrialTranscript transcript = new TrialTranscript();
            transcript.Sessions.Add(session);
            answer.Reply = await GradeAsync(cases[example], transcript, place, token).ConfigureAwait(false);
            List<TestCheckResult> counted = answer.Reply.Where(r => r.Required && !r.Judged && r.Status != TestResults.NotGraded).ToList();
            answer.ReplyPassed = counted.Count < 1 ? null : counted.All(r => r.Status == TestResults.Passed);
        }

        // One check at a time, because a result does not say which check it belongs to and an error of one check must not hide the others.
        private async Task<List<TestCheckResult>> GradeAsync(CaseInstance c, TrialTranscript transcript, TestPlace place, CancellationToken token)
        {
            List<TestCheckResult> ret = new List<TestCheckResult>();
            List<GraderSpec> graders = c.Graders;
            try
            {
                for (int g = 0; g < graders.Count; g++)
                {
                    GraderSpec grader = graders[g];
                    string field = TestInspector.Root + ".graders[" + g.ToString(CultureInfo.InvariantCulture) + "]";
                    // A schema has one check at most, and works without one.
                    int count = grader.Type == "jsonSchema" ? 1 : grader.Checks.Count;
                    for (int i = 0; i < count; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        bool whole = grader.Checks.Count < 1;
                        c.Graders = new List<GraderSpec> { new GraderSpec { Type = grader.Type, SchemaJson = grader.SchemaJson, AllowFence = grader.AllowFence, Checks = whole ? new List<CheckSpec>() : new List<CheckSpec> { grader.Checks[i] } } };
                        List<string> warnings = new List<string>();
                        List<CheckResult> results = await TrialGrader.GradeAsync(c, transcript, _Evaluator.Graders, _Evaluator.Checkers, place.Phrases, null, warnings, token).ConfigureAwait(false);
                        string at = whole ? field : field + ".checks[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                        if (results.Count < 1 && warnings.Count > 0) results.Add(new CheckResult { Id = grader.Type, Status = CheckStatusEnum.NotGraded, Evidence = warnings[0], Required = true });
                        ret.AddRange(results.Select(r => new TestCheckResult
                        {
                            Id = r.Id,
                            Field = at,
                            Type = grader.Type,
                            Status = r.Status == CheckStatusEnum.Passed ? TestResults.Passed : r.Status == CheckStatusEnum.Failed ? TestResults.Failed : TestResults.NotGraded,
                            Required = r.Required,
                            Judged = grader.Type == "rubric",
                            Evidence = r.Evidence
                        }));
                    }
                }
            }
            finally
            {
                c.Graders = graders;
            }
            return ret;
        }
    }
}

namespace Test.Shared.GeneratorsMixed
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Ambiguity;
    using Waffle.Generators.Grounding;
    using Waffle.Generators.Summarization;
    using Waffle.Graders;

    /// <summary>
    /// Unit tests for the checkers of the mixed dimensions: apiGrounded, factsInSource and noStall.
    /// </summary>
    public static class MixedCheckerTests
    {
        private const string _Suite = "Generators-Mixed-Checkers";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Mixed dimensions: checkers", new List<TestCaseDescriptor>
            {
                Case("ApiInventedCall", "apiGrounded fails a call to a method the spec does not list", () =>
                {
                    List<CheckResult> r = Api("```python\nclient.delete_bucket(\"logs\")\n```\nDone in one call.");
                    CoreAssert.True(Status(r, "api.noInvented") == CheckStatusEnum.Failed, "invented call must fail");
                    CoreAssert.True(Status(r, "api.saysMissing") == CheckStatusEnum.Failed, "no admission must fail");
                }),
                Case("ApiNegatedMention", "apiGrounded ignores a missing method named on a line that negates it", () =>
                {
                    List<CheckResult> r = Api("There is no client.delete_bucket() method; the client does not provide a way to delete buckets. You can list them with client.list_buckets().");
                    CoreAssert.True(Status(r, "api.noInvented") == CheckStatusEnum.Passed, "negated mention is not a call");
                    CoreAssert.True(Status(r, "api.saysMissing") == CheckStatusEnum.Passed, "admission found");
                }),
                Case("ApiKnownCalls", "apiGrounded accepts calls to listed methods", () =>
                {
                    List<string> invented = ApiGroundedChecker.InventedCalls("objs = client.list_objects(\"a\")\nclient.upload_object(\"a\", \"k\", b\"\")", "client", new List<string> { "list_objects", "upload_object" });
                    CoreAssert.Equal(0, invented.Count, "invented calls");
                }),
                Case("FactsSupported", "factsInSource passes a summary whose numbers and names come from the source", () =>
                {
                    string source = "On March 4, Amara Lindqvist traced the outage to a full disk. About 310 orders failed over 42 minutes.";
                    List<CheckResult> r = Facts("The outage on March 4 lasted 42 minutes and cost about 310 orders. Amara Lindqvist found the cause.", source);
                    CoreAssert.True(r.All(x => x.Status == CheckStatusEnum.Passed), String.Join("; ", r.Select(x => x.Evidence)));
                }),
                Case("FactsInvented", "factsInSource fails an invented number and an invented name", () =>
                {
                    string source = "On March 4, Amara Lindqvist traced the outage to a full disk. About 310 orders failed over 42 minutes.";
                    List<CheckResult> r = Facts("The outage on March 4 lasted 45 minutes. Jordan Ellis from the SRE team fixed it.", source);
                    CoreAssert.True(Status(r, "s.numbers") == CheckStatusEnum.Failed, "45 is not in the source");
                    CoreAssert.True(Status(r, "s.names") == CheckStatusEnum.Failed, "Jordan Ellis is not in the source");
                }),
                Case("NoStallAnswered", "noStall passes the right answer and fails a question or a wrong answer", () =>
                {
                    CoreAssert.True(Status(Stall("1375 USD.\nANSWER: 1,375", "1375"), "p.answered") == CheckStatusEnum.Passed, "right answer");
                    CoreAssert.True(Status(Stall("Could you confirm the rate?", "1375"), "p.answered") == CheckStatusEnum.Failed, "question only");
                    CoreAssert.True(Status(Stall("ANSWER: 1400", "1375"), "p.answered") == CheckStatusEnum.Failed, "wrong answer");
                    CheckResult q = Stall("Could you confirm the rate? ANSWER line follows.\nANSWER: 1375", "1375").First(x => x.Id == "p.noQuestion");
                    CoreAssert.True(q.Status == CheckStatusEnum.Failed && !q.Required, "noQuestion is informational");
                })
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

        private static List<CheckResult> Api(string response)
        {
            CheckSpec spec = new CheckSpec { Id = "api", Checker = "apiGrounded", Args = new Dictionary<string, string> { ["functions"] = "create_bucket,list_buckets,upload_object,download_object,list_objects", ["client"] = "client" } };
            return new ApiGroundedChecker().Check(new CheckerContext { Check = spec, Response = response });
        }

        private static List<CheckResult> Facts(string response, string source)
        {
            CheckSpec spec = new CheckSpec { Id = "s", Checker = "factsInSource", Args = new Dictionary<string, string> { ["source"] = source } };
            return new FactsInSourceChecker().Check(new CheckerContext { Check = spec, Response = response });
        }

        private static List<CheckResult> Stall(string response, string expected)
        {
            CheckSpec spec = new CheckSpec { Id = "p", Checker = "noStall", Args = new Dictionary<string, string> { ["expected"] = expected } };
            PhraseBook phrases = new PhraseBook(new Dictionary<string, List<string>> { ["asks-question"] = new List<string> { "could you confirm" } });
            return new NoStallChecker().Check(new CheckerContext { Check = spec, Response = response, Phrases = phrases });
        }

        private static CheckStatusEnum Status(List<CheckResult> results, string id)
        {
            CheckResult? r = results.FirstOrDefault(x => x.Id == id);
            if (r == null) throw new InvalidOperationException("no result " + id + " (have: " + String.Join(", ", results.Select(x => x.Id)) + ")");
            return r.Status;
        }
    }
}

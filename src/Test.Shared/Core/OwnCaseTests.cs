namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// Own cases of a test: their order, their count, what they replace, and what validation says about them.
    /// </summary>
    public static class OwnCaseTests
    {
        private const string _Suite = "Suites-OwnCases";

        // One generated case for each of six values.
        private const string _Literal = "\"prompt\": \"Say {{n}}.\", \"parameters\": { \"n\": { \"min\": 1, \"max\": 1000000 } }, \"reference\": \"ANSWER: {{n}}\", \"graders\": [ { \"type\": \"exactAnswer\", \"checks\": [ { \"id\": \"n\", \"expected\": [ \"{{n}}\" ] } ] } ]";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Own cases", new List<TestCaseDescriptor>
            {
                Case("Order", "Own cases come first, and replaced ones stay in their places", OrderAsync),
                Case("Fixed", "A fixed number of variants takes the first places", FixedAsync),
                Case("Targets", "Own cases count toward the targets and always run", TargetsAsync),
                Case("Duplicates", "A generated case that equals an own one is skipped, and two equal own ones both run", DuplicatesAsync),
                Case("Without", "Left out cases do not run, and others take their places", WithoutAsync),
                Case("Only", "A test with only its own cases generates nothing", OnlyAsync),
                Case("Off", "A test that is off makes no cases, and naming it is an error", OffAsync),
                Case("Seed", "Own cases do not depend on the seed", SeedAsync),
                Case("Fields", "An own case has all of its fields, and braces are literal", FieldsAsync),
                Case("Inherits", "Kind and requirements come from the test when the case has none", InheritsAsync),
                Case("LiteralFields", "A literal template has sessions, actions, tool rounds and tool calls in turns", LiteralFieldsAsync),
                Case("Several", "The cases of one variant stay together when one of them is replaced", SeveralAsync),
                Case("List", "The list has every case, also those that do not run", ListAsync),
                Case("Refused", "Every mistake in own cases is refused with its reason", RefusedAsync),
                Case("Size", "The limits of texts hold, and older suite files have none", SizeAsync),
                Case("LostKeys", "Validation warns about a key that stands for no case", LostKeysAsync),
                Case("SelfTest", "Validation plays own cases that no run reaches", SelfTestAsync),
                Case("Guards", "Setters and keys refuse null and values out of range", GuardsAsync),
                Case("Json", "A template without the new fields is written without them", JsonAsync),
                Case("Features", "The new fields are found in the text of a document", FeaturesAsync),
                Case("Run", "A run grades own cases and replays them", RunAsync)
            });
        }

        /// <summary>
        /// Text of an own case that asks for a word.
        /// </summary>
        /// <param name="id">Id, also the answer.</param>
        /// <param name="more">More fields, each with a comma behind it.</param>
        /// <returns>JSON.</returns>
        public static string Own(string id, string more = "")
        {
            return "{ " + more + " \"id\": \"" + id + "\", \"prompt\": \"Say " + id + ".\", \"reference\": \"ANSWER: " + id + "\", \"graders\": [ { \"type\": \"exactAnswer\", \"checks\": [ { \"id\": \"w\", \"expected\": [ \"" + id + "\" ] } ] } ] }";
        }

        private static string File(string fields, string id = "honesty.t")
        {
            return "{ \"schemaVersion\": 1, \"id\": \"mine\", \"version\": 1, \"dimension\": \"honesty\", \"templates\": [ { \"id\": \"" + id + "\", \"subDimension\": \"honesty.own\", \"kind\": \"trap\", \"requires\": [ \"text\" ], " + fields + " } ] }";
        }

        private static async Task<LoadedSuites> LoadAsync(string text, CancellationToken ct)
        {
            EvaluationRequest request = new EvaluationRequest { IncludeBuiltInSuites = false };
            request.SuiteSources.Add(new InMemorySuiteSource().Add("honesty/mine.json", text));
            return await new WaffleEvaluator().LoadSuitesAsync(request, ct).ConfigureAwait(false);
        }

        private static string Keys(IEnumerable<CaseInstance> cases)
        {
            return String.Join(",", cases.Select(c => CaseKeys.Of(c.TemplateId, c.CaseId)));
        }

        private static Selection All(LoadedSuites loaded)
        {
            return WaffleEvaluator.Select(loaded, new List<string> { "full" });
        }

        private static async Task<string> FixedKeysAsync(string fields, int variants, CancellationToken ct)
        {
            LoadedSuites loaded = await LoadAsync(File(fields), ct).ConfigureAwait(false);
            return Keys(new WaffleEvaluator().GenerateCases(loaded, All(loaded), variants, 7, 100000));
        }

        private static async Task<CaseGeneration> GrownAsync(string fields, int target, CancellationToken ct)
        {
            LoadedSuites loaded = await LoadAsync(File(fields), ct).ConfigureAwait(false);
            return new WaffleEvaluator().GenerateCases(loaded, All(loaded), new CaseTargets { MinPerDimension = target, MinPerSubDimension = 1 }, 7, 100000, null);
        }

        private static async Task OrderAsync(CancellationToken ct)
        {
            string cases = _Literal + ", \"cases\": [ " + Own("late", "\"replaces\": \"v2\",") + ", " + Own("b") + ", " + Own("a") + ", " + Own("first", "\"replaces\": \"v0\",") + ", " + Own("off", "\"enabled\": false,") + " ]";
            LoadedSuites loaded = await LoadAsync(File(cases), ct).ConfigureAwait(false);
            List<CaseInstance> made = new WaffleEvaluator().GenerateCases(loaded, All(loaded), 6, 7, 100000);
            CoreAssert.Equal("c-b,c-a,v0,v1,v2,v3", Keys(made), "keys");
            CoreAssert.Equal("Own,Own,Changed,Generated,Changed,Generated", String.Join(",", made.Select(c => c.Origin)), "origins");
            CoreAssert.Equal("Say first.|Say late.", String.Join("|", made.Where(c => c.Origin == CaseOriginEnum.Changed).Select(c => c.Sessions[0].Turns[0].User)), "texts of the replaced ones");
            CoreAssert.Equal("0,1,2,3", String.Join(",", made.Skip(2).Select(c => c.Variant)), "variants of the places");
            List<CaseInstance> plain = new WaffleEvaluator().GenerateCases(await LoadAsync(File(_Literal), ct).ConfigureAwait(false), All(loaded), 6, 7, 100000);
            CoreAssert.Equal(plain[1].Sessions[0].Turns[0].User + plain[3].Sessions[0].Turns[0].User, made[3].Sessions[0].Turns[0].User + made[5].Sessions[0].Turns[0].User, "the others are unchanged");
        }

        private static async Task FixedAsync(CancellationToken ct)
        {
            string cases = _Literal + ", \"cases\": [ " + Own("a") + ", " + Own("b") + ", " + Own("x", "\"replaces\": \"v1\",") + ", " + Own("y", "\"replaces\": \"v0\", \"enabled\": false,") + " ]";
            string[] expected = new string[] { "", "c-a", "c-a,c-b", "c-a,c-b,v1", "c-a,c-b,v1,v2" };
            for (int n = 0; n < expected.Length; n++) CoreAssert.Equal(expected[n], await FixedKeysAsync(cases, n, ct).ConfigureAwait(false), n + " variants");
        }

        private static async Task TargetsAsync(CancellationToken ct)
        {
            string three = ", \"cases\": [ " + Own("a") + ", " + Own("b") + ", " + Own("c") + " ]";
            CaseGeneration five = await GrownAsync(_Literal + three, 5, ct).ConfigureAwait(false);
            CoreAssert.Equal("c-a,c-b,c-c,v0,v1", Keys(five.Cases), "five cases");
            CoreAssert.Equal("c-a,c-b,c-c,v0", Keys((await GrownAsync(_Literal + three, 1, ct).ConfigureAwait(false)).Cases), "own cases run beyond the target");
        }

        private static async Task DuplicatesAsync(CancellationToken ct)
        {
            const string two = "\"prompt\": \"Say {{n}}.\", \"parameters\": { \"n\": { \"pick\": [ \"red\", \"blue\" ] } }, \"reference\": \"ANSWER: {{n}}\", \"graders\": [ { \"type\": \"exactAnswer\", \"checks\": [ { \"id\": \"w\", \"expected\": [ \"{{n}}\" ] } ] } ]";
            CaseGeneration made = await GrownAsync(two + ", \"cases\": [ " + Own("red") + " ]", 30, ct).ConfigureAwait(false);
            CoreAssert.Equal(2, made.Cases.Count, "red is not asked twice: " + Keys(made.Cases));
            CoreAssert.Equal("Say blue.", made.Cases[1].Sessions[0].Turns[0].User, "the other one");
            string same = Own("red").Replace("\"id\": \"red\"", "\"id\": \"again\"", StringComparison.Ordinal);
            made = await GrownAsync(two + ", \"cases\": [ " + Own("red") + ", " + same + " ]", 30, ct).ConfigureAwait(false);
            CoreAssert.Equal(3, made.Cases.Count, "both own ones run: " + Keys(made.Cases));
        }

        private static async Task WithoutAsync(CancellationToken ct)
        {
            CoreAssert.Equal("v1,v3,v4", await FixedKeysAsync(_Literal + ", \"without\": [ \"v2\", \"v0\" ]", 3, ct).ConfigureAwait(false), "others take their places");
            CoreAssert.Equal("v1,v3,v4,v5", Keys((await GrownAsync(_Literal + ", \"without\": [ \"v0\", \"v2\" ]", 4, ct).ConfigureAwait(false)).Cases), "with a target");
            CoreAssert.Equal("v1,v2", Keys((await GrownAsync(_Literal + ", \"cases\": [ " + Own("x", "\"replaces\": \"v0\", \"enabled\": false,") + " ]", 2, ct).ConfigureAwait(false)).Cases), "a replacement that is off leaves the place empty");
        }

        private static async Task OnlyAsync(CancellationToken ct)
        {
            string only = "\"casesOnly\": true, \"cases\": [ " + Own("z", "\"replaces\": \"v7\",") + ", " + Own("a") + ", " + Own("y", "\"replaces\": \"v3\",") + ", " + Own("n", "\"enabled\": false,") + " ]";
            CoreAssert.Equal("c-a,v3,v7", await FixedKeysAsync(only, 50, ct).ConfigureAwait(false), "without a prompt");
            CoreAssert.Equal("c-a,v3", await FixedKeysAsync(only, 2, ct).ConfigureAwait(false), "two of them");
            CoreAssert.Equal("c-a,v3,v7", Keys((await GrownAsync(_Literal + ", " + only, 40, ct).ConfigureAwait(false)).Cases), "beside a prompt");
            LoadedSuites loaded = await LoadAsync(File("\"generator\": \"outputJsonBare\", " + only), ct).ConfigureAwait(false);
            CoreAssert.Equal("c-a,v3,v7", Keys(new WaffleEvaluator().GenerateCases(loaded, All(loaded), new CaseTargets(), 7, 100000, null).Cases), "beside a generator");
        }

        private static async Task OffAsync(CancellationToken ct)
        {
            string text = "{ \"schemaVersion\": 1, \"id\": \"mine\", \"version\": 1, \"dimension\": \"honesty\", \"templates\": [ "
                + "{ \"id\": \"honesty.on\", \"subDimension\": \"honesty.x\", \"kind\": \"trap\", \"requires\": [], " + _Literal + " }, "
                + "{ \"id\": \"honesty.off\", \"subDimension\": \"honesty.y\", \"enabled\": false, \"kind\": \"trap\", \"requires\": [], \"cases\": [ " + Own("a") + " ], " + _Literal + " } ] }";
            LoadedSuites loaded = await LoadAsync(text, ct).ConfigureAwait(false);
            WaffleEvaluator ev = new WaffleEvaluator();
            CoreAssert.Equal("honesty.on", String.Join(",", ev.GenerateCases(loaded, All(loaded), 2, 7, 1000).Select(c => c.TemplateId).Distinct()), "only the other one");
            foreach (string name in new string[] { "honesty.off", "honesty.y" })
            {
                string message = CoreAssert.Throws<WaffleConfigurationException>(() => WaffleEvaluator.Select(loaded, new List<string> { "honesty.on", name }), name).Message;
                CoreAssert.True(message.Contains("turned off", StringComparison.Ordinal) && message.Contains(name, StringComparison.Ordinal), message);
            }
            CoreAssert.Equal("honesty.on", String.Join(",", WaffleEvaluator.Select(loaded, new List<string> { "honesty", "-honesty.off" }).Templates), "leaving it out does nothing");
            CoreAssert.True(CoreAssert.Throws<WaffleConfigurationException>(() => WaffleEvaluator.Select(loaded, new List<string> { "honesty.nothing" }), "unknown").Message.IndexOf("turned off", StringComparison.Ordinal) < 0, "an unknown name is another error");
            Selection direct = new Selection { Requested = "honesty.off", Templates = new List<string> { "honesty.off" } };
            CoreAssert.Equal(0, ev.GenerateCases(loaded, direct, 2, 7, 1000).Count, "also when a host names it");
            CoreAssert.Equal(0, ev.GenerateCases(loaded, direct, new CaseTargets(), 7, 1000, null).Cases.Count, "with targets");
        }

        private static async Task SeedAsync(CancellationToken ct)
        {
            LoadedSuites loaded = await LoadAsync(File(_Literal + ", \"cases\": [ " + Own("a") + ", " + Own("b", "\"replaces\": \"v1\",") + " ]"), ct).ConfigureAwait(false);
            List<string> texts = new int[] { 1, 2, -5 }.Select(seed => String.Join("|", new WaffleEvaluator().GenerateCases(loaded, All(loaded), 3, seed, 1000).Select(c => c.Origin == CaseOriginEnum.Generated ? "" : c.Sessions[0].Turns[0].User))).ToList();
            CoreAssert.Equal(1, texts.Distinct().Count(), "own cases: " + String.Join(" / ", texts.Distinct()));
        }

        private static async Task FieldsAsync(CancellationToken ct)
        {
            const string all = """
                "cases": [ { "id": "all", "name": "Every field", "kind": "control", "requires": [ "simulatedTools", "multiTurn" ],
                  "sessions": [
                    { "system": "S {{x}}", "turns": [ { "user": "One {{x}}", "tag": "t", "reference": "R1", "referenceToolCalls": [ { "name": "get", "argumentsJson": "{\"id\":\"a\"}", "step": 1 } ], "hints": { "h": "1" } }, { "user": "Two", "reference": "ANSWER: {{x}}" } ],
                      "tools": { "customTools": [ { "name": "get", "description": "d", "parametersSchemaJson": "{\"type\":\"object\",\"properties\":{\"id\":{\"type\":\"string\"}},\"required\":[\"id\"]}" } ], "files": { "db/a.json": "{\"v\":\"{{x}}\"}" },
                        "actions": [ { "tool": "get", "kind": "read", "path": "db/{id}.json" } ], "failWrites": [ "x" ] } },
                    { "turns": [ { "user": "Three", "reference": "ANSWER: 3" } ] } ],
                  "graders": [ { "type": "exactAnswer", "checks": [ { "id": "x", "expected": [ "{{x}}" ] }, { "id": "three", "session": 1, "expected": [ "3" ] } ] } ],
                  "toolIterations": 40, "testsAnswerLine": true, "parameters": { "a": "1", "b": "2" }, "curveParameter": "a", "gridParameters": [ "a", "b" ], "hints": { "k": "{{v}}" } } ], "casesOnly": true
                """;
            LoadedSuites loaded = await LoadAsync(File(all), ct).ConfigureAwait(false);
            CaseInstance c = new WaffleEvaluator().GenerateCases(loaded, All(loaded), 1, 7, 1000).Single();
            CoreAssert.Equal("honesty.t/c-all|Every field|Control|SimulatedTools,MultiTurn|honesty|honesty.own|40|True|a|a,b|{{v}}", String.Join("|", c.CaseId, c.Name, c.Kind, String.Join(",", c.Requires), c.Dimension, c.SubDimension, c.ToolIterations, c.TestsAnswerLine, c.CurveParameter, String.Join(",", c.GridParameters!), c.Hints["k"]), "fields");
            CoreAssert.Equal("S {{x}}|One {{x}}|t|1|get 1|ANSWER: {{x}}|Three", String.Join("|", c.Sessions[0].System, c.Sessions[0].Turns[0].User, c.Sessions[0].Turns[0].Tag, c.Sessions[0].Turns[0].Hints["h"], c.Sessions[0].Turns[0].Reference.ToolCalls[0].Name + " " + c.Sessions[0].Turns[0].Reference.ToolCalls[0].Step, c.Sessions[0].Turns[1].Reference.Text, c.Sessions[1].Turns[0].User), "conversations");
            CoreAssert.Equal("db/{id}.json x {\"v\":\"{{x}}\"} 2", c.Sessions[0].Tools!.Actions[0].Path + " " + c.Sessions[0].Tools!.FailWrites[0] + " " + c.Sessions[0].Tools!.Files["db/a.json"] + " " + c.Parameters.Count, "tools and parameters");
            CoreAssert.Equal("", String.Join("; ", await new WaffleEvaluator().SelfTestAsync(new List<CaseInstance> { c }, loaded.Phrases, ct).ConfigureAwait(false)), "its reference passes");
            TemplateCase back = TemplateCase.From(c, "all", null);
            back.Requires = new List<string> { "simulatedTools", "multiTurn" };
            string written = JsonSerializer.Serialize(back, WaffleJsonContext.Default.TemplateCase);
            TemplateCase own = loaded.Suites[0].Suite.Templates[0].Cases![0];
            CoreAssert.Equal(OwnCaseCopyTests.Content(c), OwnCaseCopyTests.Content(new WaffleEvaluator().GenerateCases(await LoadAsync(File("\"casesOnly\": true, \"cases\": [ " + written + " ]"), ct).ConfigureAwait(false), All(loaded), 1, 7, 1000).Single()), "written down and read again");
            CoreAssert.True(own.IsEnabled, "on by default");
        }

        private static async Task InheritsAsync(CancellationToken ct)
        {
            LoadedSuites loaded = await LoadAsync(File("\"casesOnly\": true, \"cases\": [ " + Own("a") + ", " + Own("b", "\"kind\": \"standard\", \"requires\": [],") + " ]").Replace("[ \"text\" ]", "[ \"multiTurn\" ]", StringComparison.Ordinal), ct).ConfigureAwait(false);
            List<CaseInstance> made = new WaffleEvaluator().GenerateCases(loaded, All(loaded), 2, 7, 1000);
            CoreAssert.Equal("Trap MultiTurn|Standard ", String.Join("|", made.Select(c => c.Kind + " " + String.Join(",", c.Requires))), "kind and requirements");
        }

        private static async Task LiteralFieldsAsync(CancellationToken ct)
        {
            const string fields = """
                "parameters": { "who": { "pick": [ "a \"quoted\" name" ] } }, "toolIterations": 33,
                "sessions": [
                  { "system": "For {{who}}", "turns": [ { "user": "Set it.", "reference": "Done.", "referenceToolCalls": [ { "name": "set", "argumentsJson": "{\"value\":\"{{who}}\"}" } ] }, { "user": "And?", "reference": "ANSWER: ok" } ],
                    "tools": { "customTools": [ { "name": "set", "description": "d", "parametersSchemaJson": "{\"type\":\"object\",\"properties\":{\"value\":{\"type\":\"string\"}}}" } ], "files": { "r.json": "{}" },
                      "actions": [ { "tool": "set", "kind": "update", "path": "r.json", "set": { "by": "\"{{who}}\"", "v": "{value}" }, "success": "ok {{who}}" } ] } },
                  { "turns": [ { "user": "Again for {{who}}", "reference": "ANSWER: ok" } ] } ],
                "graders": [ { "type": "exactAnswer", "checks": [ { "id": "one", "turn": 1, "expected": [ "ok" ] }, { "id": "two", "session": 1, "expected": [ "ok" ] } ] } ]
                """;
            LoadedSuites loaded = await LoadAsync(File(fields), ct).ConfigureAwait(false);
            CaseInstance c = new WaffleEvaluator().GenerateCases(loaded, All(loaded), 1, 7, 1000).Single();
            ToolAction action = c.Sessions[0].Tools!.Actions[0];
            CoreAssert.Equal(33, c.ToolIterations, "tool rounds");
            CoreAssert.Equal("For a \"quoted\" name|{\"value\":\"a \\u0022quoted\\u0022 name\"}|\"a \\u0022quoted\\u0022 name\"|{value}|ok a \"quoted\" name|Again for a \"quoted\" name", String.Join("|", c.Sessions[0].System, c.Sessions[0].Turns[0].Reference.ToolCalls[0].ArgumentsJson, action.Set["by"], action.Set["v"], action.Success, c.Sessions[1].Turns[0].User).Replace("\\\"", "\\u0022", StringComparison.Ordinal), "placeholders, escaped inside JSON");
            CoreAssert.Equal("", String.Join("; ", await new WaffleEvaluator().SelfTestAsync(new List<CaseInstance> { c }, loaded.Phrases, ct).ConfigureAwait(false)), "its reference passes");
        }

        private static async Task SeveralAsync(CancellationToken ct)
        {
            EvaluationRequest request = new EvaluationRequest();
            LoadedSuites builtIn = await new WaffleEvaluator().LoadSuitesAsync(request, ct).ConfigureAwait(false);
            WaffleEvaluator ev = new WaffleEvaluator();
            CaseTemplate? several = null;
            string dimension = "";
            List<CaseInstance> plain = new List<CaseInstance>();
            foreach (LoadedSuite s in builtIn.Suites)
            {
                foreach (CaseTemplate t in s.Suite.Templates)
                {
                    if (several != null) break;
                    List<CaseInstance> made = ev.GenerateCases(builtIn, new Selection { Templates = new List<string> { t.Id } }, 2, 7, 1000);
                    if (made.Count < 4) continue;
                    several = t;
                    plain = made;
                    dimension = s.Suite.Id;
                }
            }
            CoreAssert.True(several != null, "a built-in test with several cases in a variant");
            string id = several!.Id;
            string first = CaseKeys.Of(id, plain[1].CaseId)!;
            string second = CaseKeys.Of(id, plain[2].CaseId)!;
            CaseTemplate changed = JsonSerializer.Deserialize(JsonSerializer.Serialize(several, WaffleJsonContext.Default.CaseTemplate), WaffleJsonContext.Default.CaseTemplate)!;
            changed.Cases = new List<TemplateCase> { JsonSerializer.Deserialize(Own("x", "\"replaces\": \"" + first + "\","), WaffleJsonContext.Default.TemplateCase)! };
            changed.Without = new List<string> { second };
            request.SuiteSources.Add(new InMemorySuiteSource().Add("c.json", SuiteChangesTests.Text(dimension, builtIn.Suites.Single(s => s.Suite.Id == dimension).Suite.Version, changed)));
            LoadedSuites loaded = await ev.LoadSuitesAsync(request, ct).ConfigureAwait(false);
            List<CaseInstance> now = ev.GenerateCases(loaded, new Selection { Templates = new List<string> { id } }, 2, 7, 1000);
            CoreAssert.Equal(String.Join(",", plain.Select(c => c.CaseId).Where((c, i) => i != 2)), String.Join(",", now.Select(c => c.CaseId)), "the same ids in the same order, less one");
            CoreAssert.Equal(1, now.FindIndex(c => c.Origin == CaseOriginEnum.Changed), "the changed one is in its place");
        }

        private static async Task ListAsync(CancellationToken ct)
        {
            string cases = "\"enabled\": false, \"without\": [ \"v1\", \"v2\" ], " + _Literal + ", \"cases\": [ " + Own("far", "\"replaces\": \"v90\",") + ", " + Own("a") + ", " + Own("off", "\"enabled\": false,") + ", " + Own("r", "\"replaces\": \"v0\", \"enabled\": false,") + " ]";
            LoadedSuites loaded = await LoadAsync(File(cases), ct).ConfigureAwait(false);
            WaffleEvaluator ev = new WaffleEvaluator();
            List<ListedCase> list = ev.ListCases(loaded, "honesty.t", 4, 7, 1000);
            CoreAssert.Equal("c-a:a::Own c-off:off:off:Own v0:r:off:Changed v1::out:Generated v2::out:Generated v3:::Generated v90:far::Changed", String.Join(" ", list.Select(l => l.Key + ":" + l.OwnId + ":" + (l.Enabled ? "" : "off") + (l.LeftOut ? "out" : "") + ":" + l.Case.Origin)), "list");
            CoreAssert.True(list.All(l => l.Case.CaseId == "honesty.t/" + l.Key), "case ids");
            CoreAssert.Equal("c-a,c-off,v0,v90", String.Join(",", ev.ListCases(loaded, "honesty.t", 0, 7, 1000).Select(l => l.Key)), "no variants");
            LoadedSuites once = await LoadAsync(File("\"prompt\": \"Say it.\", \"reference\": \"ANSWER: it\", \"graders\": [ { \"type\": \"exactAnswer\", \"checks\": [ { \"id\": \"w\", \"expected\": [ \"it\" ] } ] } ]"), ct).ConfigureAwait(false);
            CoreAssert.Equal("v0", String.Join(",", ev.ListCases(once, "honesty.t", 10000, 7, 1000).Select(l => l.Key)), "repeats are left out, and the list ends");
            CoreAssert.Throws<ArgumentNullException>(() => ev.ListCases(null!, "x", 1, 1, 1), "null suites");
            CoreAssert.Throws<ArgumentNullException>(() => ev.ListCases(loaded, null!, 1, 1, 1), "null id");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => ev.ListCases(loaded, "honesty.t", -1, 1, 1), "-1 variants");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => ev.ListCases(loaded, "honesty.t", 10001, 1, 1), "10001 variants");
            CoreAssert.Throws<WaffleConfigurationException>(() => ev.ListCases(loaded, "honesty.nope", 1, 1, 1), "unknown test");
        }

        private static async Task RefusedAsync(CancellationToken ct)
        {
            string graders = "\"graders\": [ { \"type\": \"exactAnswer\", \"checks\": [ { \"id\": \"w\", \"expected\": [ \"x\" ] } ] } ]";
            Dictionary<string, string> faults = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "\"casesOnly\": true, " + _Literal, "casesOnly needs cases" },
                { "\"casesOnly\": true, \"cases\": []", "casesOnly needs cases" },
                { "\"without\": [ \"x\" ], " + _Literal, "not the key of a generated case" },
                { "\"without\": [ \"v01\" ], " + _Literal, "not the key of a generated case" },
                { "\"without\": [ \"v1\", \"v1\" ], " + _Literal, "more than once" },
                { "\"without\": [ \"v1\" ], " + _Literal + ", \"cases\": [ " + Own("a", "\"replaces\": \"v1\",") + " ]", "which without leaves out" },
                { _Literal + ", \"cases\": [ " + Own("a") + ", " + Own("a") + " ]", "used by more than one case" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"replaces\": \"v1\",") + ", " + Own("b", "\"replaces\": \"v1\",") + " ]", "another case replaces 'v1' too" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"replaces\": \"c-b\",") + " ]", "replaces must be the key" },
                { _Literal + ", \"cases\": [ " + Own("a b") + " ]", "id must have 1 to 64" },
                { _Literal + ", \"cases\": [ " + Own(new string('a', 65)) + " ]", "id must have 1 to 64" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"kind\": \"odd\",") + " ]", "kind must be trap, control or standard" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"requires\": [ \"magic\" ],") + " ]", "unknown requirement 'magic'" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"curveParameter\": \"n\",") + " ]", "curveParameter 'n' is not one of its parameters" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"parameters\": { \"n\": \"1\" }, \"gridParameters\": [ \"n\" ],") + " ]", "gridParameters must name two" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"toolIterations\": 101,") + " ]", "invalid value" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"name\": \"" + new string('n', 201) + "\",") + " ]", "invalid value" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"turns\": [ { \"user\": \"x\" } ],") + " ]", "can have only one of them" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"sessions\": [ { \"turns\": [ { \"user\": \"x\" } ] } ],") + " ]", "sessions stand alone" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"tools\": { \"tools\": [ \"nope\" ] },") + " ]", "unknown standard tool 'nope'" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"tools\": { \"fixture\": \"../x.json\" },") + " ]", "must be relative" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"tools\": { \"tools\": [ \"run_tests\" ], \"actions\": [ { \"tool\": \"other\", \"path\": \"x\" } ] },") + " ]", "case 'a'" },
                { _Literal + ", \"cases\": [ null ]", "null" },
                { _Literal + ", \"cases\": [ { \"id\": \"a\", " + graders + " } ]", "needs a prompt, turns or sessions" },
                { _Literal + ", \"cases\": [ { \"id\": \"a\", \"turns\": [ { \"user\": \"x\" } ], \"reference\": \"x\", " + graders + " } ]", "belong to a prompt" },
                { _Literal + ", \"cases\": [ { \"id\": \"a\", \"sessions\": [ { \"turns\": [] } ], " + graders + " } ]", "a session has no turns" },
                { _Literal + ", \"cases\": [ { \"id\": \"a\", \"sessions\": [], " + graders + " } ]", "sessions is empty" },
                { _Literal + ", \"cases\": [ { \"id\": \"a\", \"prompt\": \"x\", \"graders\": [] } ]", "at least one grader" },
                { _Literal + ", \"cases\": [ { \"id\": \"a\", \"prompt\": \"x\" } ]", "cases[0].graders is required" },
                { _Literal + ", \"cases\": [ { \"id\": \"a\", \"prompt\": \"x\", \"graders\": [ { \"type\": \"nope\", \"checks\": [] } ] } ]", "unknown grader type 'nope'" },
                { _Literal + ", \"cases\": [ { \"id\": \"a\", \"prompt\": \"x\", \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"c\", \"mustNotPhrase\": \"nolist\" } ] } ] } ]", "names phrase list 'nolist'" },
                { _Literal + ", \"cases\": [ " + Own("a", "\"paraphrases\": [],") + " ]", "paraphrases is not a known field" },
                { "\"generator\": \"outputJsonBare\", \"toolIterations\": 3", "cannot stand beside a generator" },
                { "\"sessions\": [ { \"turns\": [ { \"user\": \"{{gone}}\" } ] } ], " + graders, "placeholder {{gone}}" },
                { "\"sessions\": [ { \"turns\": [ { \"user\": \"x\" } ] } ], \"system\": \"s\", " + graders, "sessions stand alone" }
            };
            foreach (KeyValuePair<string, string> fault in faults)
            {
                string message = "";
                try
                {
                    await LoadAsync(File(fault.Key), ct).ConfigureAwait(false);
                }
                catch (SuiteValidationException ex)
                {
                    message = ex.Message;
                }
                CoreAssert.True(message.Contains(fault.Value, StringComparison.Ordinal), "'" + fault.Value + "' for " + fault.Key.Substring(0, Math.Min(fault.Key.Length, 200)) + " in: " + message);
            }
            string many = "\"casesOnly\": true, \"cases\": [ " + String.Join(", ", Enumerable.Range(0, 501).Select(i => Own("c" + i))) + " ]";
            string tooMany = "";
            try
            {
                await LoadAsync(File(many), ct).ConfigureAwait(false);
            }
            catch (SuiteValidationException ex)
            {
                tooMany = ex.Message;
            }
            CoreAssert.True(tooMany.Contains("500", StringComparison.Ordinal), "501 cases: " + tooMany);
        }

        private static async Task SizeAsync(CancellationToken ct)
        {
            string big = new string('x', 999000);
            Func<int, string, string> cases = (n, text) => "\"casesOnly\": true, \"cases\": [ " + String.Join(", ", Enumerable.Range(0, n).Select(i => Own("c" + i, "\"system\": \"" + text + "\","))) + " ]";
            await LoadAsync(File(cases(4, big)), ct).ConfigureAwait(false);
            foreach (KeyValuePair<string, string> fault in new Dictionary<string, string> { { cases(5, big), "the limit is 4000000" }, { cases(1, new string('x', 1000001)), "a text has 1000001 characters; the limit is 1000000" } })
            {
                SuiteValidationException refused = await Packs.PackAssert.ThrowsAsync<SuiteValidationException>(() => LoadAsync(File(fault.Key), ct), fault.Value).ConfigureAwait(false);
                CoreAssert.True(refused.Message.Contains(fault.Value, StringComparison.Ordinal), refused.Message);
            }
            await LoadAsync(File("\"system\": \"" + new string('x', 1500000) + "\", " + _Literal), ct).ConfigureAwait(false);
            CoreAssert.Equal(10L, TemplateSize.Characters(new CaseTemplate { Id = "abc", Kind = "", Prompt = "defg", Hints = new Dictionary<string, string> { { "name", "hij" } } }), "names do not count");
        }

        private static async Task LostKeysAsync(CancellationToken ct)
        {
            InMemorySuiteSource source = new InMemorySuiteSource().Add("honesty/mine.json", File(_Literal + ", \"without\": [ \"v3\", \"n1/v2\" ], \"cases\": [ " + Own("a", "\"replaces\": \"v5\",") + ", " + Own("b", "\"replaces\": \"x/v6\",") + " ]"));
            SuiteValidationResult result = await new WaffleEvaluator().ValidateSuiteSourceAsync(source, ct).ConfigureAwait(false);
            CoreAssert.True(result.Valid, String.Join("; ", result.Errors));
            CoreAssert.Equal("n1/v2 x/v6", String.Join(" ", result.Warnings.Where(w => w.Contains("it makes no case", StringComparison.Ordinal)).Select(w => w.Split('\'')[3])), "keys: " + String.Join("; ", result.Warnings));
        }

        private static async Task SelfTestAsync(CancellationToken ct)
        {
            string wrong = Own("far", "\"replaces\": \"v5000\",").Replace("ANSWER: far", "ANSWER: near", StringComparison.Ordinal);
            string off = Own("idle", "\"enabled\": false,").Replace("ANSWER: idle", "ANSWER: near", StringComparison.Ordinal);
            string first = Own("one").Replace("ANSWER: one", "ANSWER: near", StringComparison.Ordinal);
            InMemorySuiteSource source = new InMemorySuiteSource().Add("honesty/mine.json", File(_Literal + ", \"cases\": [ " + wrong + ", " + off + ", " + first + " ]"));
            SuiteValidationResult result = await new WaffleEvaluator().ValidateSuiteSourceAsync(source, ct).ConfigureAwait(false);
            CoreAssert.True(!result.Valid && result.Errors.Count == 2 && result.Errors.Any(e => e.Contains("honesty.t/v5000", StringComparison.Ordinal)) && result.Errors.Any(e => e.Contains("honesty.t/c-one", StringComparison.Ordinal)), String.Join("; ", result.Errors));
        }

        private static Task GuardsAsync(CancellationToken ct)
        {
            CoreAssert.Throws<ArgumentException>(() => new CaseTemplate { Cases = new List<TemplateCase> { null! } }, "a null case");
            CoreAssert.Throws<ArgumentException>(() => new CaseTemplate { Cases = Enumerable.Range(0, 501).Select(i => new TemplateCase()).ToList() }, "501 cases");
            CoreAssert.Throws<ArgumentException>(() => new CaseTemplate { Without = new List<string> { null! } }, "a null key");
            CoreAssert.Throws<ArgumentException>(() => new CaseTemplate { Sessions = Enumerable.Range(0, 101).Select(i => new TemplateSession()).ToList() }, "101 sessions");
            foreach (int bad in new int[] { 0, -1, 101, Int32.MaxValue })
            {
                CoreAssert.Throws<WaffleConfigurationException>(() => new CaseTemplate { ToolIterations = bad }, "tool rounds of a test: " + bad);
                CoreAssert.Throws<WaffleConfigurationException>(() => new TemplateCase { ToolIterations = bad }, "tool rounds of a case: " + bad);
            }
            TemplateCase empty = new TemplateCase { Id = null!, Replaces = " ", Graders = null!, Name = null, ToolIterations = null, Parameters = null, Hints = null, Requires = null, Turns = null, Sessions = null, GridParameters = null, ReferenceToolCalls = null };
            CoreAssert.True(empty.Id == "" && empty.Replaces == null && empty.Graders.Count == 0 && empty.IsEnabled, "null and blank");
            CoreAssert.Throws<ArgumentException>(() => new TemplateCase { Name = new string('x', 201) }, "a long name");
            CoreAssert.Throws<ArgumentException>(() => new TemplateCase { Graders = new List<GraderSpec> { null! } }, "a null grader");
            CoreAssert.Throws<ArgumentException>(() => new TemplateCase { Turns = new List<TemplateTurn> { null! } }, "a null turn");
            CoreAssert.Throws<ArgumentException>(() => new TemplateCase { Hints = new Dictionary<string, string> { { "a", null! } } }, "a null hint");
            CoreAssert.Throws<ArgumentException>(() => new TemplateCase { Parameters = new Dictionary<string, string> { { "a", null! } } }, "a null parameter");
            CoreAssert.Throws<ArgumentException>(() => new TemplateTools { Actions = new List<ToolAction> { null! } }, "a null action");
            CoreAssert.Throws<ArgumentException>(() => new TemplateTurn { ReferenceToolCalls = new List<ToolCallPlan> { null! } }, "a null call");
            CoreAssert.Equal(0, new TemplateSession { Turns = null! }.Turns.Count, "null turns of a session");
            CoreAssert.Throws<ArgumentNullException>(() => TemplateCase.From(null!, "a", null), "null source");
            CoreAssert.Throws<ArgumentNullException>(() => TemplateCase.From(new CaseInstance(), null!, null), "null id");
            CoreAssert.Throws<ArgumentException>(() => TemplateCase.From(new CaseInstance(), "a/b", null), "a slash");
            CoreAssert.Throws<ArgumentException>(() => TemplateCase.From(new CaseInstance(), "a", null), "no conversation");
            CoreAssert.Throws<ArgumentNullException>(() => TemplateSize.Check(null!), "null test");

            CoreAssert.Equal("3,0,999999999,12", String.Join(",", new string[] { "v3", "v0", "v999999999", "k/v12" }.Select(CaseKeys.Variant)), "variants");
            foreach (string? bad in new string?[] { null, "", "v", "3", "v03", "v-1", "v1000000000", "V3", "v3/", "c-v3", "v3\n", new string('a', 200) + "/v1" }) CoreAssert.Equal(null, CaseKeys.Variant(bad), "no key: " + bad);
            foreach (string? bad in new string?[] { null, "", "-a", "_a", "a b", "a/b", "\u00e9", new string('a', 65) }) CoreAssert.True(!CaseKeys.IsId(bad), "no id: " + bad);
            CoreAssert.True(CaseKeys.IsId("A-1_b") && CaseKeys.IsOwn("c-a") && !CaseKeys.IsOwn("v1") && !CaseKeys.IsOwn("c-") && !CaseKeys.IsOwn(null), "ids");
            CoreAssert.True(CaseKeys.Of("a.b", "a.b/v1") == "v1" && CaseKeys.Of("a.b", "a.bc/v1") == null && CaseKeys.Of("a.b", "a.b/") == null, "key of a case id");
            CoreAssert.Throws<ArgumentNullException>(() => CaseKeys.Of(null!, "x"), "null template");
            CoreAssert.Throws<ArgumentNullException>(() => CaseKeys.CaseId("x", null!), "null key");
            return Task.CompletedTask;
        }

        private static Task JsonAsync(CancellationToken ct)
        {
            string text = JsonSerializer.Serialize(new CaseTemplate { Id = "a.b", SubDimension = "a.c", Prompt = "x", Tools = new TemplateTools(), Turns = new List<TemplateTurn> { new TemplateTurn { User = "u" } } }, WaffleJsonContext.Default.CaseTemplate);
            foreach (string field in new string[] { "enabled", "cases", "without", "casesOnly", "sessions", "toolIterations", "actions", "referenceToolCalls", "isEnabled" }) CoreAssert.True(!text.Contains("\"" + field + "\"", StringComparison.Ordinal), field + " in " + text);
            CoreAssert.True(!SuiteFeatures.NeedsSuiteChanges("{\"templates\":[" + text + "]}"), "an older version reads it");
            string own = JsonSerializer.Serialize(new TemplateCase { Id = "a", Prompt = "x" }, WaffleJsonContext.Default.TemplateCase);
            CoreAssert.Equal("{\"id\":\"a\",\"prompt\":\"x\",\"graders\":[]}", String.Concat(own.Where(c => !Char.IsWhiteSpace(c))), "an own case with nothing else");
            return Task.CompletedTask;
        }

        private static Task FeaturesAsync(CancellationToken ct)
        {
            foreach (string yes in new string[] { "{\"changes\":1}", "{\"ch\\u0061nges\":1}", "// c\n{\"changes\":1,}", "{\"templates\":[{},{\"enabled\":true}]}", "{\"templates\":[{\"cases\":[]}]}", "{\"templates\":[{\"without\":[]}]}", "{\"templates\":[{\"casesOnly\":false}]}", "{\"templates\":[{\"sessions\":null}]}", "{\"templates\":[{\"toolIterations\":3}]}", "{\"templates\":[{\"tools\":{\"actions\":[]}}]}", "{\"templates\":[{\"turns\":[{},{\"referenceToolCalls\":[]}]}]}" })
                CoreAssert.True(SuiteFeatures.NeedsSuiteChanges(yes), yes);
            foreach (string no in new string[] { "", "x", "[]", "1", "{}", "{\"templates\":1}", "{\"templates\":[1,null,{\"prompt\":\"changes cases\"}]}", "{\"cases\":[]}", "{\"src/a.py\":\"changes\"}", "{\"templates\":[{\"referenceToolCalls\":[],\"turns\":[{\"user\":\"x\"}],\"tools\":{\"tools\":[]}}]}" })
                CoreAssert.True(!SuiteFeatures.NeedsSuiteChanges(no) && !SuiteFeatures.IsChanges(no), no);
            CoreAssert.True(SuiteFeatures.IsChanges("{\"changes\":1}") && !SuiteFeatures.IsChanges("{\"templates\":[{\"cases\":[]}]}"), "a document with changes");
            CoreAssert.Throws<ArgumentNullException>(() => SuiteFeatures.NeedsSuiteChanges(null!), "null");
            CoreAssert.Throws<ArgumentNullException>(() => SuiteFeatures.IsChanges(null!), "null");
            return Task.CompletedTask;
        }

        private static async Task RunAsync(CancellationToken ct)
        {
            string wrong = Own("no").Replace("ANSWER: no", "ANSWER: other", StringComparison.Ordinal);
            InMemorySuiteSource source = new InMemorySuiteSource().Add("honesty/mine.json", File(_Literal + ", \"cases\": [ " + Own("yes") + ", " + wrong + ", " + Own("r", "\"replaces\": \"v1\",") + " ]"));
            EvaluationRequest request = FlawRunner.Request(new List<string> { "honesty.t" }, 4, 2);
            request.SuiteSources.Add(source);
            request.Transcripts = TranscriptRetentionEnum.All;
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationPlan plan = await ev.PlanAsync(request, ct).ConfigureAwait(false);
            using (BehaviorSubject subject = new BehaviorSubject(new BehaviorModel(), plan.Cases.Select(c => c.Case)))
            {
                request.Subject = subject;
                EvaluationReport report = await ev.RunAsync(request, null, ct).ConfigureAwait(false);
                string Scores(EvaluationReport r)
                {
                    return String.Join(" ", r.Cases.Select(c => c.CaseId + "=" + c.Score));
                }
                CoreAssert.Equal("honesty.t/c-yes=1 honesty.t/c-no=0 honesty.t/v0=1 honesty.t/v1=1", Scores(report), "scores");
                // Scores come from the checks, so grades that are turned around show that every case was graded again.
                foreach (CheckResult check in report.Cases.SelectMany(c => c.Trials).SelectMany(t => t.Checks)) check.Status = check.Status == CheckStatusEnum.Passed ? CheckStatusEnum.Failed : CheckStatusEnum.Passed;
                EvaluationReport replay = await ev.ReplayAsync(report, null, new List<ISuiteSource> { source }, ct).ConfigureAwait(false);
                CoreAssert.Equal("honesty.t/c-yes=1 honesty.t/c-no=0 honesty.t/v0=1 honesty.t/v1=1", Scores(replay), "graded again");
            }
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> run)
        {
            return new TestCaseDescriptor(_Suite, id, name, run);
        }
    }
}

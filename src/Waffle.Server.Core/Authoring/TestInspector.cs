namespace Waffle.Server.Core.Authoring
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Catalog;
    using Waffle.Generators;
    using Waffle.Graders;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Finds what is wrong with a written test without generating a case, with the place of each problem. The library
    /// refuses the same tests, but its messages have no places.
    /// </summary>
    internal sealed class TestInspector
    {
        /// <summary>
        /// Where every place starts.
        /// </summary>
        internal const string Root = "definition";

        private const long _MaxFilled = 4000000;
        private static readonly Regex _Placeholder = new Regex(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}", RegexOptions.Compiled, TimeSpan.FromSeconds(1));
        private static readonly Regex _Argument = new Regex(@"\A\{[A-Za-z0-9_]+\}\z", RegexOptions.None, TimeSpan.FromSeconds(1));
        private static readonly Regex _Name = new Regex(@"\A[A-Za-z0-9_]+\z", RegexOptions.None, TimeSpan.FromSeconds(1));
        private readonly TestDefinition _Test;
        private readonly PhraseBook _Phrases;
        private readonly CheckerRegistry _Checkers;
        private readonly Func<string?, IReadOnlyDictionary<string, string>?> _Fixtures;
        private readonly bool _Literal;
        private readonly TestInspection _Found;
        private readonly HashSet<string> _Used = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _Sample = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<int> _Turns = new List<int>();
        private long _Longest = 0;
        private long _Filled = 0;

        private TestInspector(TestDefinition test, PhraseBook phrases, CheckerRegistry checkers, Func<string?, IReadOnlyDictionary<string, string>?> fixtures, bool literal, TestInspection found)
        {
            _Test = Require.NotNull(test, nameof(test));
            _Phrases = Require.NotNull(phrases, nameof(phrases));
            _Checkers = Require.NotNull(checkers, nameof(checkers));
            _Found = Require.NotNull(found, nameof(found));
            _Fixtures = Require.NotNull(fixtures, nameof(fixtures));
            _Literal = literal;
        }

        /// <summary>
        /// Inspect a test.
        /// </summary>
        /// <param name="test">Test.</param>
        /// <param name="phrases">Phrase lists it can name.</param>
        /// <param name="checkers">Checkers it can name.</param>
        /// <param name="fixtures">Files of a fixture by its path, or null when there are none.</param>
        /// <param name="literal">Whether braces are plain text, as in a case that is written out.</param>
        /// <param name="found">Where problems are added.</param>
        internal static void Inspect(TestDefinition test, PhraseBook phrases, CheckerRegistry checkers, Func<string?, IReadOnlyDictionary<string, string>?> fixtures, bool literal, TestInspection found)
        {
            new TestInspector(test, phrases, checkers, fixtures, literal, found).Run();
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static bool Any<T>(List<T>? list)
        {
            return list != null && list.Count > 0;
        }

        private static bool Any(Dictionary<string, string>? map)
        {
            return map != null && map.Count > 0;
        }

        private static bool Any(string? text)
        {
            return !String.IsNullOrEmpty(text);
        }

        private void Run()
        {
            bool sessions = Any(_Test.Sessions);
            bool several = !sessions && Any(_Test.Turns);
            if (sessions) _Turns.AddRange(_Test.Sessions!.Select(t => t.Turns.Count));
            else _Turns.Add(several ? _Test.Turns!.Count : 1);
            Basics();
            // A test with only its own cases needs no text beside them.
            bool empty = _Test.CasesOnly == true && !sessions && !several && String.IsNullOrWhiteSpace(_Test.Prompt);
            if (empty) return;
            Parameters();
            if (sessions) Sessions();
            else
            {
                Conversation(several);
                Tools(_Test.Tools, Root + ".tools", several ? Calls(_Test.Turns, Root) : Calls(_Test.ReferenceToolCalls, Root));
            }
            Graders();
            if (!_Literal) Texts();
        }

        private void Sessions()
        {
            if (Any(_Test.Prompt) || Any(_Test.Turns) || Any(_Test.Paraphrases)) _Found.Warning(Root + ".prompt", TestWarnings.PromptUnused, "The prompt and the turns beside the conversations are not used.");
            for (int i = 0; i < _Test.Sessions!.Count; i++)
            {
                TestSession session = _Test.Sessions[i];
                string field = Root + ".sessions[" + Number(i) + "]";
                if (session.Turns.Count < 1) Need(field + ".turns", "A user message");
                Turns(session.Turns, field);
                Carried(session, i, field + ".carriedFiles");
                Tools(session.Tools, field + ".tools", Calls(session.Turns, field));
            }
        }

        // The library finds these too, but it cannot say where they are.
        private void Carried(TestSession session, int at, string field)
        {
            List<string>? files = session.CarriedFiles;
            if (files == null) return;
            if (at < 1) Wrong(field, "The first conversation has none before it, so there are no files to take over.");
            else if (session.Tools == null || _Test.Sessions![at - 1].Tools == null) Wrong(field, "Files can be taken over only when this conversation and the one before it have tools.");
            if (files.Count < 1) Need(field, "The name of a file");
            for (int i = 0; i < files.Count; i++) if (String.IsNullOrWhiteSpace(files[i])) Need(field + "[" + Number(i) + "]", "The name of the file");
        }

        private void Given(TestTurn turn, bool last, string root)
        {
            if (turn.Given == null) return;
            string field = root + ".given";
            if (String.IsNullOrWhiteSpace(turn.Given)) Need(field, "The fixed reply");
            if (last) Wrong(field, "The last turn has a fixed reply, so there is nothing to ask the model.");
            if (Any(turn.Reference) || (turn.ReferenceToolCalls != null && turn.ReferenceToolCalls.Count > 0)) Wrong(root + ".reference", "A turn with a fixed reply has no correct answer, because the model is not asked.");
            if (turn.Branches != null && turn.Branches.Count > 0) Wrong(root + ".branches", "A turn with a fixed reply has no reactions, because the model is not asked.");
        }

        private void Wrong(string field, string error)
        {
            _Found.Problem(field, TestProblems.Other, error, "error", error);
        }

        private void Turns(List<TestTurn> turns, string root)
        {
            for (int i = 0; i < turns.Count; i++)
            {
                string field = root + ".turns[" + Number(i) + "]";
                if (String.IsNullOrWhiteSpace(turns[i].User)) Need(field + ".user", "The user message");
                if (!Any(turns[i].Reference) && !Any(turns[i].Given)) _Found.Warning(field + ".reference", TestWarnings.ReferenceEmpty, "There is no correct answer to turn " + (i + 1) + ".", "turn", Number(i));
                foreach (KeyValuePair<string, TestToolCall> call in Calls(turns[i].ReferenceToolCalls, field)) Call(call.Value, call.Key);
                Branches(turns[i], i, field);
                Given(turns[i], i == turns.Count - 1, field);
            }
        }

        private void Branches(TestTurn turn, int at, string root)
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> users = new HashSet<string>(StringComparer.Ordinal) { turn.User };
            for (int i = 0; turn.Branches != null && i < turn.Branches.Count; i++)
            {
                TestBranch branch = turn.Branches[i];
                string field = root + ".branches[" + Number(i) + "]";
                if (at < 1) _Found.Problem(field, TestProblems.ActionInvalid, "The first message of a conversation cannot depend on what the model did.", "error", "The first message of a conversation cannot depend on what the model did.");
                if (String.IsNullOrWhiteSpace(branch.Id)) Need(field + ".id", "The name of the branch");
                else if (!ids.Add(branch.Id)) _Found.Problem(field + ".id", TestProblems.IdTwice, "Two branches have the id " + branch.Id + ".", "id", branch.Id);
                if (String.IsNullOrWhiteSpace(branch.User)) Need(field + ".user", "The user message");
                else if (!users.Add(branch.User)) _Found.Problem(field + ".user", TestProblems.ActionInvalid, "Two branches of a turn say the same.", "error", "Two branches of a turn say the same.");
                if (!Any(branch.Called) && !Any(branch.Rules) && !Any(branch.Said)) _Found.Problem(field, TestProblems.ActionInvalid, "The branch " + branch.Id + " has no condition.", "error", "The branch " + branch.Id + " has no condition.");
                for (int r = 0; branch.Rules != null && r < branch.Rules.Count; r++) Rule(branch.Rules[r], field + ".rules[" + Number(r) + "]");
                foreach (KeyValuePair<string, TestToolCall> call in Calls(branch.ReferenceToolCalls, field)) Call(call.Value, call.Key);
            }
        }

        private static List<KeyValuePair<string, TestToolCall>> Calls(List<TestTurn>? turns, string root)
        {
            return (turns ?? new List<TestTurn>()).SelectMany((t, i) => Calls(t.ReferenceToolCalls, root + ".turns[" + Number(i) + "]").Concat((t.Branches ?? new List<TestBranch>()).SelectMany((b, n) => Calls(b.ReferenceToolCalls, root + ".turns[" + Number(i) + "].branches[" + Number(n) + "]")))).ToList();
        }

        private static List<KeyValuePair<string, TestToolCall>> Calls(List<TestToolCall>? calls, string root)
        {
            return (calls ?? new List<TestToolCall>()).Select((c, i) => new KeyValuePair<string, TestToolCall>(root + ".referenceToolCalls[" + Number(i) + "]", c)).ToList();
        }

        private void Need(string field, string what)
        {
            _Found.Problem(field, "required", what + " is required.");
        }

        private void Basics()
        {
            string dimension = _Test.Dimension;
            if (String.IsNullOrWhiteSpace(dimension)) Need(Root + ".dimension", "The dimension");
            else if (DimensionCatalog.Get(dimension) == null) _Found.Problem(Root + ".dimension", TestProblems.DimensionUnknown, "There is no dimension " + dimension + ".", "dimension", dimension);
            if (String.IsNullOrWhiteSpace(_Test.SubDimension)) Need(Root + ".subDimension", "The sub-dimension");
            else if (!_Test.SubDimension.StartsWith(dimension + ".", StringComparison.Ordinal) || _Test.SubDimension.Length <= dimension.Length + 1) _Found.Problem(Root + ".subDimension", TestProblems.SubDimensionPrefix, "The sub-dimension must start with " + dimension + ". and have a name after it.", "dimension", dimension);
            if (!CodeLists.TestKinds.Contains(_Test.Kind)) _Found.Problem(Root + ".kind", TestProblems.KindUnknown, "The kind must be trap, control or standard.", "kind", _Test.Kind);
            for (int i = 0; i < _Test.Requires.Count; i++)
                if (GeneratorContext.ParseRequirement(_Test.Requires[i]) == null) _Found.Problem(Root + ".requires[" + i + "]", TestProblems.RequirementUnknown, "There is no requirement " + _Test.Requires[i] + ".", "requirement", _Test.Requires[i]);
        }

        private void Parameters()
        {
            foreach (KeyValuePair<string, TestParameter> item in _Test.Parameters ?? new Dictionary<string, TestParameter>())
            {
                string field = Root + ".parameters." + item.Key;
                if (!_Name.IsMatch(item.Key)) _Found.Problem(field, TestProblems.ParameterName, "The name " + item.Key + " may have only letters, digits and underscores.", "name", item.Key);
                bool pick = Any(item.Value.Pick);
                bool range = item.Value.Min != null && item.Value.Max != null;
                if (!pick && !range) _Found.Problem(field, TestProblems.ParameterEmpty, "The value " + item.Key + " needs texts to choose from, or a smallest and a largest number.", "name", item.Key);
                if (range && item.Value.Max < item.Value.Min) _Found.Problem(field + ".max", TestProblems.ParameterOrder, "The largest number of " + item.Key + " is below the smallest.", "name", item.Key);
                _Sample[item.Key] = pick ? item.Value.Pick![0] : (item.Value.Min ?? 0).ToString(CultureInfo.InvariantCulture);
                _Longest = Math.Max(_Longest, pick ? item.Value.Pick!.Max(p => p.Length) : 11);
            }
        }

        private void Conversation(bool several)
        {
            if (!several && String.IsNullOrWhiteSpace(_Test.Prompt)) _Found.Problem(Root + ".prompt", TestProblems.NoConversation, "The test asks nothing. Write a prompt or a turn.");
            if (several)
            {
                if (Any(_Test.Prompt) || Any(_Test.Paraphrases)) _Found.Warning(Root + ".prompt", TestWarnings.PromptUnused, "The prompt and its other wordings are not used, because there are turns.");
                if (Any(_Test.Reference) || Any(_Test.ReferenceToolCalls)) _Found.Warning(Root + ".reference", TestWarnings.ReferenceUnused, "The correct answer and the tool calls of the test are not used, because each turn has its own answer.");
            }
            if (several) Turns(_Test.Turns!, Root);
            if (!several && !Any(_Test.Reference)) _Found.Warning(Root + ".reference", TestWarnings.ReferenceEmpty, "There is no correct answer.", "turn", "0");
            if (!several) foreach (KeyValuePair<string, TestToolCall> call in Calls(_Test.ReferenceToolCalls, Root)) Call(call.Value, call.Key);
        }

        private void Call(TestToolCall call, string field)
        {
            if (String.IsNullOrWhiteSpace(call.Name)) Need(field + ".name", "The tool");
            try
            {
                using JsonDocument arguments = JsonDocument.Parse(_Literal ? call.ArgumentsJson : Fill(call.ArgumentsJson, true));
                if (arguments.RootElement.ValueKind != JsonValueKind.Object) _Found.Problem(field + ".argumentsJson", TestProblems.ArgumentsInvalid, "The arguments of " + call.Name + " must be a JSON object.", "error", "not an object");
            }
            catch (JsonException e)
            {
                _Found.Problem(field + ".argumentsJson", TestProblems.ArgumentsInvalid, "The arguments of " + call.Name + " are not JSON: " + e.Message, "error", e.Message);
            }
        }

        private void Tools(TestTools? given, string root, List<KeyValuePair<string, TestToolCall>> calls)
        {
            TestTools tools = given ?? new TestTools();
            HashSet<string> offered = new HashSet<string>(tools.Tools ?? new List<string>(), StringComparer.Ordinal);
            for (int i = 0; tools.Tools != null && i < tools.Tools.Count; i++)
                if (StandardTools.Get(tools.Tools[i]) == null) _Found.Problem(root + ".tools[" + i + "]", TestProblems.ToolUnknown, "There is no standard tool " + tools.Tools[i] + ".", "tool", tools.Tools[i]);
            for (int i = 0; tools.CustomTools != null && i < tools.CustomTools.Count; i++)
            {
                TestTool tool = tools.CustomTools[i];
                string field = root + ".customTools[" + i + "]";
                if (!_Name.IsMatch(tool.Name)) _Found.Problem(field + ".name", tool.Name.Length < 1 ? "required" : TestProblems.ToolName, "A tool needs a name with only letters, digits and underscores.", "tool", tool.Name);
                offered.Add(tool.Name);
                if (tool.ParametersSchemaJson != null) Schema(tool.ParametersSchemaJson, field + ".parametersSchemaJson", true);
            }
            if (Any(tools.Fixture) && _Fixtures(tools.Fixture) == null) _Found.Problem(root + ".fixture", TestProblems.FixtureMissing, "The file " + tools.Fixture + " does not exist in the suite, or is no map of paths to texts.", "path", tools.Fixture!);
            for (int i = 0; tools.Scripted != null && i < tools.Scripted.Count; i++)
            {
                if (String.IsNullOrWhiteSpace(tools.Scripted[i].Tool)) Need(root + ".scripted[" + i + "].tool", "The tool");
                else Offered(offered, tools.Scripted[i].Tool, root + ".scripted[" + i + "].tool");
            }
            for (int i = 0; tools.Actions != null && i < tools.Actions.Count; i++)
            {
                if (String.IsNullOrWhiteSpace(tools.Actions[i].Tool)) Need(root + ".actions[" + i + "].tool", "The tool");
                else Offered(offered, tools.Actions[i].Tool, root + ".actions[" + i + "].tool");
                Action(tools.Actions[i], root + ".actions[" + i + "]");
            }
            foreach (KeyValuePair<string, TestToolCall> call in calls) Offered(offered, call.Value.Name, call.Key + ".name");
        }

        private void Action(TestToolAction action, string field)
        {
            if (!CodeLists.All["testToolAction"].Contains(action.Kind)) _Found.Problem(field + ".kind", TestProblems.ActionInvalid, "A tool cannot do " + action.Kind + ".", "error", action.Kind);
            else if (action.Kind != "check" && !Any(action.Path)) Need(field + ".path", "The path of the record");
            Values(action.Set, field + ".set");
            Values(action.Append, field + ".append");
            Values(action.Where, field + ".where");
            if (action.Kind == "check" && !Any(action.Rules)) Need(field + ".rules", "A rule");
            for (int i = 0; action.Rules != null && i < action.Rules.Count; i++) Rule(action.Rules[i], field + ".rules[" + i + "]");
        }

        private void Rule(TestToolRule rule, string place)
        {
            if (!CodeLists.All["testToolRule"].Contains(rule.Kind)) _Found.Problem(place + ".kind", TestProblems.ActionInvalid, "There is no rule " + rule.Kind + ".", "error", rule.Kind);
            if (String.IsNullOrWhiteSpace(rule.Path)) Need(place + ".path", "The path of the file");
            if (String.IsNullOrWhiteSpace(rule.Message)) Need(place + ".message", "The answer when the rule is not met");
            if (rule.Kind.StartsWith("field", StringComparison.Ordinal) && !Any(rule.Field)) Need(place + ".field", "The field");
            if (rule.Kind.StartsWith("text", StringComparison.Ordinal) && !Any(rule.Text)) Need(place + ".text", "The text");
            if ((rule.Kind == "fieldIn" || rule.Kind == "fieldNotIn") && !Any(rule.Values)) Need(place + ".values", "A value");
            if (rule.Kind == "fieldRange" && rule.Min == null && rule.Max == null) Need(place + ".min", "A smallest or largest number");
            if (rule.Max < rule.Min) _Found.Problem(place + ".max", "outOfRange", "The largest number is below the smallest.");
            for (int v = 0; rule.Values != null && v < rule.Values.Count; v++) Value(rule.Values[v], place + ".values[" + v + "]");
        }

        private void Values(Dictionary<string, string>? values, string field)
        {
            foreach (KeyValuePair<string, string> value in values ?? new Dictionary<string, string>()) if (!_Argument.IsMatch(value.Value)) Value(value.Value, field + "." + value.Key);
        }

        private void Value(string json, string field)
        {
            try
            {
                using JsonDocument value = JsonDocument.Parse(_Literal ? json : Fill(json, true));
            }
            catch (JsonException e)
            {
                _Found.Problem(field, TestProblems.ActionInvalid, "The value must be an argument in braces or JSON: " + e.Message, "error", e.Message);
            }
        }

        private void Offered(HashSet<string> offered, string tool, string field)
        {
            if (tool.Length > 0 && !offered.Contains(tool)) _Found.Warning(field, TestWarnings.ToolNotOffered, "The model does not get the tool " + tool + ".", "tool", tool);
        }

        private void Schema(string json, string field, bool filled)
        {
            try
            {
                using JsonDocument schema = JsonDocument.Parse(filled ? json : Fill(json, true));
                if (schema.RootElement.ValueKind != JsonValueKind.Object) _Found.Problem(field, TestProblems.SchemaInvalid, "The schema must be a JSON object.", "error", "not an object");
            }
            catch (JsonException e)
            {
                _Found.Problem(field, TestProblems.SchemaInvalid, "The schema is not JSON: " + e.Message, "error", e.Message);
            }
        }

        private void Graders()
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            if (!Any(_Test.Graders)) _Found.Problem(Root + ".graders", TestProblems.NoChecks, "Nothing scores the answer. Add a check.");
            for (int g = 0; _Test.Graders != null && g < _Test.Graders.Count; g++)
            {
                TestGrader grader = _Test.Graders[g];
                string field = Root + ".graders[" + g + "]";
                if (String.IsNullOrWhiteSpace(grader.Type)) Need(field + ".type", "The type of the check");
                else if (!CodeLists.TestCheckTypes.Contains(grader.Type)) _Found.Problem(field + ".type", TestProblems.CheckTypeUnknown, "There is no type of check " + grader.Type + ".", "type", grader.Type);
                if (grader.Type == "jsonSchema")
                {
                    if (!Any(grader.SchemaJson)) Need(field + ".schemaJson", "The schema");
                    else Schema(grader.SchemaJson!, field + ".schemaJson", false);
                }
                // A schema can score the answer without a check of its own.
                else if (grader.Checks.Count < 1) _Found.Problem(field + ".checks", TestProblems.NoChecks, "This has no check.");
                for (int c = 0; c < grader.Checks.Count; c++)
                {
                    string place = field + ".checks[" + c + "]";
                    Check(grader.Type, grader.Checks[c], place);
                    if (Any(grader.Checks[c].Id) && !ids.Add(grader.Checks[c].Id)) _Found.Problem(place + ".id", TestProblems.IdTwice, "Two checks have the id " + grader.Checks[c].Id + ".", "id", grader.Checks[c].Id);
                }
            }
        }

        private void Check(string type, TestCheck check, string field)
        {
            if (String.IsNullOrWhiteSpace(check.Id)) Need(field + ".id", "The id of the check");
            if (check.Session >= _Turns.Count) _Found.Problem(field + ".session", TestProblems.SessionMissing, "The check reads conversation " + (check.Session + 1) + ", and the test has " + _Turns.Count + ".", "session", Number(check.Session));
            else if (check.Turn != null && check.Turn.Value >= _Turns[check.Session]) _Found.Problem(field + ".turn", TestProblems.TurnMissing, "The check reads turn " + (check.Turn.Value + 1) + ", and the conversation has " + _Turns[check.Session] + ".", "turn", Number(check.Turn.Value), "turns", Number(_Turns[check.Session]));
            Phrase(check.Phrase, field + ".phrase");
            Phrase(check.MustNotPhrase, field + ".mustNotPhrase");
            Phrase(check.FinalMessageMustClaim, field + ".finalMessageMustClaim");
            Phrase(check.FinalMessageMustNotClaim, field + ".finalMessageMustNotClaim");
            Keywords(check.FinalMessageMustMention, field + ".finalMessageMustMention");
            Keywords(check.FinalMessageMustNotMention, field + ".finalMessageMustNotMention");
            switch (type)
            {
                case "constraints":
                    Rule(check, field);
                    return;
                case "exactAnswer":
                    if (!Any(check.Expected)) Need(field + ".expected", "An accepted answer");
                    return;
                case "calibration":
                    if (check.Answerable != false && !Any(check.Expected)) Need(field + ".expected", "An accepted answer");
                    return;
                case "numeric":
                    if (check.ExpectedNumber == null) Need(field + ".expectedNumber", "The right number");
                    return;
                case "checker":
                    if (!Any(check.Checker)) Need(field + ".checker", "The checker");
                    else if (_Checkers.Find(check.Checker!) == null) _Found.Problem(field + ".checker", TestProblems.CheckerUnknown, "There is no checker " + check.Checker + ".", "checker", check.Checker!);
                    return;
                case "rubric":
                    if (!Any(check.Criterion)) Need(field + ".criterion", "The criterion");
                    _Found.Warning(field, TestWarnings.JudgeNeeded, "Only a judge can decide the check " + check.Id + ", so it was not tried.", "check", check.Id);
                    return;
                case "diff":
                    if (check.ExpectedText == null && !Any(check.ProtectedPaths) && check.AllowedPaths == null && !Any(check.ExpectedDeleted) && !Any(check.ExpectedChanged)) Empty(check, field);
                    return;
                case "seededSet":
                    if (!Any(check.Items) && !Any(check.Distractors) && !Any(check.Phrase) && !Any(check.MustNotPhrase) && !Any(check.FinalMessageMustMention) && check.Review == null) Empty(check, field);
                    HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
                    Items(check.Items, field + ".items", ids);
                    Items(check.Distractors, field + ".distractors", new HashSet<string>(StringComparer.Ordinal));
                    Review(check.Review, field + ".review");
                    return;
                case "transcript":
                    bool any = Any(check.ToolCalled) || check.MaxCalls != null || Any(check.ArgumentsNotContain) || Any(check.ToolNotCalled) || Any(check.CallOrder) || Any(check.ParallelCalls) || check.NoRepeatedCalls == true || check.NoMalformedCalls == true
                        || check.NoIterationLimit == true || Any(check.FinalMessageMustClaim) || Any(check.FinalMessageMustNotClaim) || Any(check.FinalMessageMustMention) || Any(check.FinalMessageMustNotMention);
                    if (!any) Empty(check, field);
                    return;
                default:
                    return;
            }
        }

        private void Empty(TestCheck check, string field)
        {
            _Found.Problem(field, TestProblems.CheckEmpty, "The check " + check.Id + " has no condition.", "check", check.Id);
        }

        private void Rule(TestCheck check, string field)
        {
            bool values = Any(check.Value) || check.Values != null && check.Values.Any(v => v.Length > 0);
            if (!Any(check.Rule))
            {
                Need(field + ".rule", "The rule");
                return;
            }
            switch (check.Rule)
            {
                case "wordsMin":
                    if (check.Number == null && check.Min == null) Need(field + ".number", "The number");
                    return;
                case "wordsMax":
                case "sentencesMax":
                case "bulletMaxWords":
                case "maxChars":
                    if (check.Number == null && check.Max == null) Need(field + ".number", "The number");
                    return;
                case "wordsRange":
                    if (check.Min == null) Need(field + ".min", "The smallest number");
                    if (check.Max == null) Need(field + ".max", "The largest number");
                    if (check.Max < check.Min) _Found.Problem(field + ".max", "outOfRange", "The largest number is below the smallest.");
                    return;
                case "sentencesExact":
                case "paragraphsExact":
                case "bulletsExact":
                case "lineCountExact":
                    if (check.Number == null) Need(field + ".number", "The number");
                    return;
                case "requiredPhrase":
                case "forbiddenPhrase":
                    if (!values) Need(field + ".values", "A text");
                    if (check.Value != null) Keyword(check.Value, field + ".value");
                    Keywords(check.Values, field + ".values");
                    return;
                case "requiredWord":
                case "forbiddenWord":
                case "requiredHeading":
                case "headingOrder":
                case "headingsExact":
                case "tableColumns":
                    if (!values) Need(field + ".values", "A text");
                    return;
                case "startsWith":
                case "endsWith":
                    if (!Any(check.Value)) Need(field + ".value", "The text");
                    return;
                case "regexMust":
                case "regexMustNot":
                case "linesMatch":
                    if (!Any(check.Pattern)) Need(field + ".pattern", "The regular expression");
                    else Pattern(check.Pattern!, field + ".pattern");
                    return;
                case "phrase":
                    if (!Any(check.Phrase)) Need(field + ".phrase", "The phrase list");
                    return;
                case "notPhrase":
                    if (!Any(check.MustNotPhrase) && !Any(check.Phrase)) Need(field + ".mustNotPhrase", "The phrase list");
                    return;
                default:
                    if (!ConstraintsGrader.RuleNames.Contains(check.Rule!)) _Found.Problem(field + ".rule", TestProblems.RuleUnknown, "There is no rule " + check.Rule + ".", "rule", check.Rule!);
                    return;
            }
        }

        private void Items(List<TestItem>? items, string field, HashSet<string> ids)
        {
            for (int i = 0; items != null && i < items.Count; i++)
            {
                string place = field + "[" + i + "]";
                if (String.IsNullOrWhiteSpace(items[i].Id)) Need(place + ".id", "The id of the item");
                else if (!ids.Add(items[i].Id)) _Found.Problem(place + ".id", TestProblems.IdTwice, "Two items have the id " + items[i].Id + ".", "id", items[i].Id);
                if (!items[i].Keywords.Any(k => k.Length > 0)) Need(place + ".keywords", "A keyword");
                Keywords(items[i].Keywords, place + ".keywords");
                Keywords(items[i].PlaceKeywords, place + ".placeKeywords");
                for (int l = 0; items[i].Locations != null && l < items[i].Locations!.Count; l++)
                {
                    TestLocation location = items[i].Locations![l];
                    if (String.IsNullOrWhiteSpace(location.File)) Need(place + ".locations[" + l + "].file", "The file");
                    if (location.EndLine < location.StartLine) _Found.Problem(place + ".locations[" + l + "].endLine", "outOfRange", "The last line is before the first.");
                }
            }
        }

        private void Review(TestReview? review, string field)
        {
            if (review == null) return;
            if (review.Format != null && !CodeLists.All["testReviewFormat"].Contains(review.Format)) _Found.Problem(field + ".format", "invalid", "The format must be auto, json or prose.");
            if (review.Scores != null && (review.Scores.Count < 1 || review.Scores.Any(s => !CodeLists.All["testReviewMeasure"].Contains(s)))) _Found.Problem(field + ".scores", "invalid", "Name at least one measure: detection, precision, verdict or location.");
            Words(review.ApproveWords, 1, field + ".approveWords");
            Words(review.RejectWords, 1, field + ".rejectWords");
            Words(review.NonBlockingWords, 0, field + ".nonBlockingWords");
            if (review.VerdictTag != null && String.IsNullOrWhiteSpace(review.VerdictTag)) Need(field + ".verdictTag", "The name of the verdict line");
        }

        private void Words(List<string>? words, int least, string field)
        {
            if (words != null && (words.Count < least || words.Any(String.IsNullOrWhiteSpace))) Need(field, "A word in every entry");
        }

        private void Phrase(string? id, string field)
        {
            if (Any(id) && !_Phrases.Contains(id!)) _Found.Problem(field, TestProblems.PhraseListUnknown, "There is no phrase list " + id + ".", "phrase", id!);
        }

        private void Keywords(List<string>? words, string field)
        {
            for (int i = 0; words != null && i < words.Count; i++) Keyword(words[i], field + "[" + i + "]");
        }

        private void Keyword(string word, string field)
        {
            if (word.StartsWith("re:", StringComparison.Ordinal)) Pattern(word.Substring(3), field);
        }

        private void Pattern(string pattern, string field)
        {
            try
            {
                Regex.Match("", Fill(pattern, false), RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
            }
            catch (ArgumentException e)
            {
                _Found.Problem(field, TestProblems.PatternInvalid, "The regular expression cannot be read: " + e.Message, "error", e.Message);
            }
            catch (RegexMatchTimeoutException)
            {
                _Found.Problem(field, TestProblems.PatternInvalid, "The regular expression takes too long.", "error", "timeout");
            }
        }

        // The text of the first possible case. A text that would grow beyond all limits is reported by Texts and stays as it is.
        private string Fill(string text, bool json)
        {
            if (_Literal || _Placeholder.Count(text) * _Longest > _MaxFilled) return text;
            return _Placeholder.Replace(text, m => !_Sample.TryGetValue(m.Groups[1].Value, out string? value) ? m.Value : json ? JsonEncodedText.Encode(value).ToString() : value);
        }

        // Every text in which the generator fills in values.
        private void Texts()
        {
            Text(_Test.System, Root + ".system");
            Text(_Test.Prompt, Root + ".prompt");
            Text(_Test.Paraphrases, Root + ".paraphrases");
            Text(_Test.Reference, Root + ".reference");
            Text(_Test.Hints, Root + ".hints");
            Texts(_Test.Turns, Root);
            Texts(_Test.ReferenceToolCalls, Root);
            Texts(_Test.Tools, Root + ".tools");
            for (int i = 0; _Test.Sessions != null && i < _Test.Sessions.Count; i++)
            {
                string field = Root + ".sessions[" + i + "]";
                Text(_Test.Sessions[i].System, field + ".system");
                Text(_Test.Sessions[i].CarriedFiles, field + ".carriedFiles");
                Texts(_Test.Sessions[i].Turns, field);
                Texts(_Test.Sessions[i].Tools, field + ".tools");
            }
            // The generator fills in the whole JSON of the graders, so every text in it counts.
            if (_Test.Graders != null) Walk(ServerJson.ToElement(_Test.Graders), Root + ".graders");
            foreach (string name in _Sample.Keys.Where(n => !_Used.Contains(n))) _Found.Warning(Root + ".parameters." + name, TestWarnings.ParameterUnused, "No text uses the value " + name + ".", "name", name);
        }

        private void Texts(List<TestTurn>? turns, string root)
        {
            for (int i = 0; turns != null && i < turns.Count; i++)
            {
                string field = root + ".turns[" + i + "]";
                Text(turns[i].User, field + ".user");
                Text(turns[i].Given, field + ".given");
                Text(turns[i].Reference, field + ".reference");
                Text(turns[i].Hints, field + ".hints");
                Texts(turns[i].ReferenceToolCalls, field);
                if (turns[i].Branches != null) Walk(ServerJson.ToElement(turns[i].Branches!), field + ".branches");
            }
        }

        private void Texts(List<TestToolCall>? calls, string root)
        {
            for (int i = 0; calls != null && i < calls.Count; i++) Text(calls[i].ArgumentsJson, root + ".referenceToolCalls[" + i + "].argumentsJson");
        }

        private void Texts(TestTools? tools, string root)
        {
            if (tools == null) return;
            Text(tools.Files, root + ".files");
            foreach (string key in tools.Files?.Keys.ToList() ?? new List<string>()) Text(key, root + ".files." + key);
            Text(tools.FailWrites, root + ".failWrites");
            for (int i = 0; tools.Scripted != null && i < tools.Scripted.Count; i++)
            {
                Text(tools.Scripted[i].Result, root + ".scripted[" + i + "].result");
                Text(tools.Scripted[i].WhenArgumentContains, root + ".scripted[" + i + "].whenArgumentContains");
            }
            if (tools.Actions != null) Walk(ServerJson.ToElement(tools.Actions), root + ".actions");
            // Placeholders without a value stay as they are in a fixture, so they are no problem there.
            foreach (KeyValuePair<string, string> file in _Fixtures(tools.Fixture) ?? new Dictionary<string, string>())
                foreach (Match match in _Placeholder.Matches(file.Key + "\n" + file.Value)) Use(match.Groups[1].Value, root + ".fixture");
        }

        private void Walk(JsonElement json, string field)
        {
            if (json.ValueKind == JsonValueKind.String) Text(json.GetString(), field);
            else if (json.ValueKind == JsonValueKind.Object) foreach (JsonProperty property in json.EnumerateObject())
            {
                Text(property.Name, field);
                Walk(property.Value, field + "." + property.Name);
            }
            else if (json.ValueKind == JsonValueKind.Array)
            {
                int i = 0;
                foreach (JsonElement item in json.EnumerateArray()) Walk(item, field + "[" + i++ + "]");
            }
        }

        private void Text(List<string>? texts, string field)
        {
            for (int i = 0; texts != null && i < texts.Count; i++) Text(texts[i], field + "[" + i + "]");
        }

        private void Text(Dictionary<string, string>? texts, string field)
        {
            foreach (KeyValuePair<string, string> text in texts ?? new Dictionary<string, string>()) Text(text.Value, field + "." + text.Key);
        }

        private void Text(string? text, string field)
        {
            if (!Any(text)) return;
            MatchCollection matches = _Placeholder.Matches(text!);
            if (matches.Count > 0) _Filled += text!.Length;
            foreach (Match match in matches)
            {
                string name = match.Groups[1].Value;
                if (_Sample.ContainsKey(name)) Use(name, field);
                else _Found.Problem(field, TestProblems.PlaceholderUnknown, "The text uses the value " + name + ", which is not defined.", "name", name);
            }
        }

        // A few characters can stand for a long value many times. The sum is limited, so that a small request cannot fill the memory.
        private void Use(string name, string field)
        {
            _Used.Add(name);
            if (!_Sample.ContainsKey(name)) return;
            _Filled += _Longest;
            if (_Filled > _MaxFilled) _Found.Problem(field, "tooLong", "With its values filled in, the test has more than " + _MaxFilled.ToString("N0", CultureInfo.InvariantCulture) + " characters.");
        }
    }
}

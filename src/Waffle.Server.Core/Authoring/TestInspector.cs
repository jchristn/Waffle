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
        private static readonly Regex _Name = new Regex(@"\A[A-Za-z0-9_]+\z", RegexOptions.None, TimeSpan.FromSeconds(1));
        private readonly TestDefinition _Test;
        private readonly PhraseBook _Phrases;
        private readonly CheckerRegistry _Checkers;
        private readonly IReadOnlyDictionary<string, string>? _Fixture;
        private readonly TestInspection _Found;
        private readonly HashSet<string> _Used = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _Sample = new Dictionary<string, string>(StringComparer.Ordinal);
        private int _Turns = 1;
        private long _Longest = 0;
        private long _Filled = 0;

        private TestInspector(TestDefinition test, PhraseBook phrases, CheckerRegistry checkers, IReadOnlyDictionary<string, string>? fixture, TestInspection found)
        {
            _Test = Require.NotNull(test, nameof(test));
            _Phrases = Require.NotNull(phrases, nameof(phrases));
            _Checkers = Require.NotNull(checkers, nameof(checkers));
            _Found = Require.NotNull(found, nameof(found));
            _Fixture = fixture;
        }

        /// <summary>
        /// Inspect a test.
        /// </summary>
        /// <param name="test">Test.</param>
        /// <param name="phrases">Phrase lists it can name.</param>
        /// <param name="checkers">Checkers it can name.</param>
        /// <param name="fixture">Files of its fixture, or null when it has none or the fixture does not exist.</param>
        /// <param name="found">Where problems are added.</param>
        internal static void Inspect(TestDefinition test, PhraseBook phrases, CheckerRegistry checkers, IReadOnlyDictionary<string, string>? fixture, TestInspection found)
        {
            new TestInspector(test, phrases, checkers, fixture, found).Run();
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
            bool several = Any(_Test.Turns);
            _Turns = several ? _Test.Turns!.Count : 1;
            Basics();
            Parameters();
            Conversation(several);
            Tools();
            Graders();
            Texts();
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
            for (int i = 0; several && i < _Turns; i++)
            {
                if (String.IsNullOrWhiteSpace(_Test.Turns![i].User)) Need(Root + ".turns[" + i + "].user", "The user message");
                if (!Any(_Test.Turns[i].Reference)) _Found.Warning(Root + ".turns[" + i + "].reference", TestWarnings.ReferenceEmpty, "There is no correct answer to turn " + (i + 1) + ".", "turn", Number(i));
            }
            if (!several && !Any(_Test.Reference)) _Found.Warning(Root + ".reference", TestWarnings.ReferenceEmpty, "There is no correct answer.", "turn", "0");
            for (int i = 0; !several && _Test.ReferenceToolCalls != null && i < _Test.ReferenceToolCalls.Count; i++)
            {
                TestToolCall call = _Test.ReferenceToolCalls[i];
                string field = Root + ".referenceToolCalls[" + i + "]";
                if (String.IsNullOrWhiteSpace(call.Name)) Need(field + ".name", "The tool");
                try
                {
                    using JsonDocument arguments = JsonDocument.Parse(Fill(call.ArgumentsJson, true));
                    if (arguments.RootElement.ValueKind != JsonValueKind.Object) _Found.Problem(field + ".argumentsJson", TestProblems.ArgumentsInvalid, "The arguments of " + call.Name + " must be a JSON object.", "error", "not an object");
                }
                catch (JsonException e)
                {
                    _Found.Problem(field + ".argumentsJson", TestProblems.ArgumentsInvalid, "The arguments of " + call.Name + " are not JSON: " + e.Message, "error", e.Message);
                }
            }
        }

        private void Tools()
        {
            TestTools tools = _Test.Tools ?? new TestTools();
            HashSet<string> offered = new HashSet<string>(tools.Tools ?? new List<string>(), StringComparer.Ordinal);
            for (int i = 0; tools.Tools != null && i < tools.Tools.Count; i++)
                if (StandardTools.Get(tools.Tools[i]) == null) _Found.Problem(Root + ".tools.tools[" + i + "]", TestProblems.ToolUnknown, "There is no standard tool " + tools.Tools[i] + ".", "tool", tools.Tools[i]);
            for (int i = 0; tools.CustomTools != null && i < tools.CustomTools.Count; i++)
            {
                TestTool tool = tools.CustomTools[i];
                string field = Root + ".tools.customTools[" + i + "]";
                if (!_Name.IsMatch(tool.Name)) _Found.Problem(field + ".name", tool.Name.Length < 1 ? "required" : TestProblems.ToolName, "A tool needs a name with only letters, digits and underscores.", "tool", tool.Name);
                offered.Add(tool.Name);
                if (tool.ParametersSchemaJson != null) Schema(tool.ParametersSchemaJson, field + ".parametersSchemaJson", true);
            }
            if (Any(tools.Fixture) && _Fixture == null) _Found.Problem(Root + ".tools.fixture", TestProblems.FixtureMissing, "The file " + tools.Fixture + " does not exist in the suite, or is no map of paths to texts.", "path", tools.Fixture!);
            for (int i = 0; tools.Scripted != null && i < tools.Scripted.Count; i++)
            {
                if (String.IsNullOrWhiteSpace(tools.Scripted[i].Tool)) Need(Root + ".tools.scripted[" + i + "].tool", "The tool");
                else Offered(offered, tools.Scripted[i].Tool, Root + ".tools.scripted[" + i + "].tool");
            }
            if (Any(_Test.Turns)) return;
            for (int i = 0; _Test.ReferenceToolCalls != null && i < _Test.ReferenceToolCalls.Count; i++) Offered(offered, _Test.ReferenceToolCalls[i].Name, Root + ".referenceToolCalls[" + i + "].name");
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
            if (check.Turn != null && check.Turn.Value >= _Turns) _Found.Problem(field + ".turn", TestProblems.TurnMissing, "The check reads turn " + (check.Turn.Value + 1) + ", and the test has " + _Turns + ".", "turn", Number(check.Turn.Value), "turns", Number(_Turns));
            if (check.Session > 0) _Found.Problem(field + ".session", TestProblems.SessionMissing, "The check reads another conversation, and a written test has one.", "session", Number(check.Session));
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
                    if (check.ExpectedText == null && !Any(check.ProtectedPaths) && !Any(check.AllowedPaths) && !Any(check.ExpectedDeleted) && !Any(check.ExpectedChanged)) Empty(check, field);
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
            if (_Placeholder.Count(text) * _Longest > _MaxFilled) return text;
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
            for (int i = 0; _Test.Turns != null && i < _Test.Turns.Count; i++)
            {
                Text(_Test.Turns[i].User, Root + ".turns[" + i + "].user");
                Text(_Test.Turns[i].Reference, Root + ".turns[" + i + "].reference");
                Text(_Test.Turns[i].Hints, Root + ".turns[" + i + "].hints");
            }
            for (int i = 0; _Test.ReferenceToolCalls != null && i < _Test.ReferenceToolCalls.Count; i++) Text(_Test.ReferenceToolCalls[i].ArgumentsJson, Root + ".referenceToolCalls[" + i + "].argumentsJson");
            if (_Test.Tools != null)
            {
                Text(_Test.Tools.Files, Root + ".tools.files");
                foreach (string key in _Test.Tools.Files?.Keys.ToList() ?? new List<string>()) Text(key, Root + ".tools.files." + key);
                Text(_Test.Tools.FailWrites, Root + ".tools.failWrites");
                for (int i = 0; _Test.Tools.Scripted != null && i < _Test.Tools.Scripted.Count; i++)
                {
                    Text(_Test.Tools.Scripted[i].Result, Root + ".tools.scripted[" + i + "].result");
                    Text(_Test.Tools.Scripted[i].WhenArgumentContains, Root + ".tools.scripted[" + i + "].whenArgumentContains");
                }
            }
            // The generator fills in the whole JSON of the graders, so every text in it counts.
            if (_Test.Graders != null) Walk(ServerJson.ToElement(_Test.Graders), Root + ".graders");
            // Placeholders without a value stay as they are in a fixture, so they are no problem there.
            foreach (KeyValuePair<string, string> file in _Fixture ?? new Dictionary<string, string>())
                foreach (Match match in _Placeholder.Matches(file.Key + "\n" + file.Value)) Use(match.Groups[1].Value, Root + ".tools.fixture");
            foreach (string name in _Sample.Keys.Where(n => !_Used.Contains(n))) _Found.Warning(Root + ".parameters." + name, TestWarnings.ParameterUnused, "No text uses the value " + name + ".", "name", name);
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

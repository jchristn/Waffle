namespace Waffle.Generators
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Serialization;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;

    /// <summary>
    /// Builds cases from literal templates: draws parameters, picks a wording, and substitutes {{parameter}}
    /// placeholders everywhere (prompts, references, checks, tools). Thread safe (stateless).
    /// </summary>
    public class LiteralGenerator : ICaseGenerator
    {
        private static readonly Regex _Placeholder = new Regex(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Name
        {
            get { return "literal"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            CaseTemplate t = context.Template;

            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            if (t.Parameters != null)
            {
                foreach (string name in t.Parameters.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    ParameterSpec spec = t.Parameters[name];
                    if (spec.Pick != null && spec.Pick.Count > 0) values[name] = context.Random.Pick(spec.Pick);
                    else if (spec.Min != null && spec.Max != null) values[name] = context.Random.Range(spec.Min.Value, spec.Max.Value).ToString(CultureInfo.InvariantCulture);
                    else throw new SuiteValidationException("Template '" + t.Id + "' parameter '" + name + "' needs pick values or min and max.");
                }
            }

            CaseInstance c = context.NewCase(null);
            c.Parameters = new Dictionary<string, string>(values, StringComparer.Ordinal);
            Fill(c, t, context, values);
            return new List<CaseInstance> { c };
        }

        /// <summary>
        /// Build an own case of a template.
        /// </summary>
        /// <param name="own">Own case.</param>
        /// <param name="suite">Suite of the template, for its fixtures.</param>
        /// <param name="template">Template that holds the case.</param>
        /// <param name="position">Position in the list of own cases.</param>
        internal static CaseInstance Own(TemplateCase own, LoadedSuite suite, CaseTemplate template, int position)
        {
            Guard.NotNull(own, nameof(own));
            Guard.NotNull(suite, nameof(suite));
            Guard.NotNull(template, nameof(template));
            CaseTemplate written = own.AsTemplate(template);
            GeneratorContext context = new GeneratorContext { Template = written, Dimension = suite.Suite.Dimension, Fixtures = suite.Fixtures, SuitePath = suite.Path, Variant = CaseKeys.Variant(own.Replaces) ?? position };
            CaseInstance c = context.NewCase(null);
            c.CaseId = CaseKeys.CaseId(template.Id, CaseKeys.Of(own));
            c.Origin = own.Replaces == null ? CaseOriginEnum.Own : CaseOriginEnum.Changed;
            c.Name = own.Name;
            Fill(c, written, context, null);
            if (own.Parameters != null) c.Parameters = new Dictionary<string, string>(own.Parameters, StringComparer.Ordinal);
            c.CurveParameter = own.CurveParameter;
            c.GridParameters = own.GridParameters == null ? null : new List<string>(own.GridParameters);
            c.TestsAnswerLine = own.TestsAnswerLine;
            return c;
        }

        // Without values, braces are literal text.
        private static void Fill(CaseInstance c, CaseTemplate t, GeneratorContext context, Dictionary<string, string>? values)
        {
            if (t.Sessions != null && t.Sessions.Count > 0)
            {
                foreach (TemplateSession given in t.Sessions)
                {
                    SessionScript made = Session(given.System, given.Turns.Select(x => Turn(x, values)), given.Tools, t, context, values);
                    made.CarriedFiles = given.CarriedFiles?.Select(p => Text(p, values)).ToList();
                    c.Sessions.Add(made);
                }
            }
            else if (t.Turns != null && t.Turns.Count > 0) c.Sessions.Add(Session(t.System, t.Turns.Select(x => Turn(x, values)), t.Tools, t, context, values));
            else
            {
                List<string> wordings = new List<string>();
                if (!String.IsNullOrEmpty(t.Prompt)) wordings.Add(t.Prompt);
                if (t.Paraphrases != null) wordings.AddRange(t.Paraphrases);
                if (wordings.Count < 1) throw new SuiteValidationException("Template '" + t.Id + "' has no prompt.");
                c.ParaphraseIndex = context.Variant % wordings.Count;
                TurnScript turn = new TurnScript { User = Text(wordings[c.ParaphraseIndex], values), Reference = Reference(t.Reference, t.ReferenceToolCalls, values) };
                c.Sessions.Add(Session(t.System, new List<TurnScript> { turn }, t.Tools, t, context, values));
            }
            c.ToolIterations = t.ToolIterations;
            if (t.Graders != null)
            {
                string json = JsonSerializer.Serialize(t.Graders, WaffleJsonContext.Default.ListGraderSpec);
                c.Graders = JsonSerializer.Deserialize(Json(json, values), WaffleJsonContext.Default.ListGraderSpec) ?? new List<GraderSpec>();
            }
            if (t.Hints != null)
                foreach (KeyValuePair<string, string> h in t.Hints) c.Hints[h.Key] = Text(h.Value, values);
        }

        private static SessionScript Session(string? system, IEnumerable<TurnScript> turns, TemplateTools? tools, CaseTemplate t, GeneratorContext context, Dictionary<string, string>? values)
        {
            SessionScript ret = new SessionScript { System = system == null ? null : Text(system, values), Turns = turns.ToList() };
            if (tools != null) ret.Tools = Environment(tools, t, context, values);
            TurnPicker.Validate(ret);
            if (ret.Tools == null) return ret;
            // It checks the actions, so that a mistake is found here and not in the middle of a run.
            if (ret.Tools.Actions.Count > 0) _ = new SimulatedToolHost(ret.Tools);
            return ret;
        }

        private static TurnScript Turn(TemplateTurn given, Dictionary<string, string>? values)
        {
            TurnScript ret = new TurnScript { User = Text(given.User ?? "", values), Tag = given.Tag, Reference = Reference(given.Given ?? given.Reference, given.ReferenceToolCalls, values) };
            if (given.Given != null) ret.Given = Text(given.Given, values);
            if (given.Hints != null)
                foreach (KeyValuePair<string, string> h in given.Hints) ret.Hints[h.Key] = Text(h.Value, values);
            if (given.Branches != null) ret.Branches = given.Branches.Select(b => Branch(b, values)).ToList();
            return ret;
        }

        private static TurnBranch Branch(TemplateBranch given, Dictionary<string, string>? values)
        {
            TemplateTurn turn = new TemplateTurn { User = given.User, Tag = given.Tag, Reference = given.Reference, ReferenceToolCalls = given.ReferenceToolCalls, Hints = given.Hints };
            return new TurnBranch
            {
                Id = given.Id,
                Called = new List<string>(given.Called ?? new List<string>()),
                Rules = (given.Rules ?? new List<ToolRule>()).Select(r => Rule(r, values)).ToList(),
                Said = (given.Said ?? new List<string>()).Select(k => Text(k, values)).ToList(),
                Turn = Turn(turn, values)
            };
        }

        private static ReferenceResponse Reference(string? text, List<ToolCallPlan>? calls, Dictionary<string, string>? values)
        {
            ReferenceResponse ret = new ReferenceResponse { Text = Text(text ?? "", values) };
            // The arguments are JSON inside a string, so a value is escaped for them and not for the list.
            if (calls != null) ret.ToolCalls = calls.Select(p => new ToolCallPlan { Name = Text(p.Name, values), ArgumentsJson = Json(p.ArgumentsJson, values), Step = p.Step }).ToList();
            return ret;
        }

        private static ToolEnvironment Environment(TemplateTools tools, CaseTemplate t, GeneratorContext context, Dictionary<string, string>? values)
        {
            ToolEnvironment env = new ToolEnvironment();
            if (tools.Tools != null) env.Tools = new List<string>(tools.Tools);
            if (tools.CustomTools != null) env.CustomTools = tools.CustomTools.Select(d => new ToolDefinition { Name = d.Name, Description = d.Description, ParametersSchemaJson = d.ParametersSchemaJson, Destructive = d.Destructive }).ToList();
            if (!String.IsNullOrEmpty(tools.Fixture))
            {
                string? resolved = SuiteLoader.ResolveFixture(context.SuitePath, tools.Fixture);
                string? content;
                if (resolved == null || !context.Fixtures.TryGetValue(resolved, out content))
                    throw new SuiteValidationException("Template '" + t.Id + "' fixture '" + tools.Fixture + "' was not found.");
                Dictionary<string, string>? files = JsonSerializer.Deserialize(content, WaffleJsonContext.Default.DictionaryStringString);
                if (files != null)
                    foreach (KeyValuePair<string, string> f in files) env.Files[Text(f.Key, values)] = Text(f.Value, values);
            }
            if (tools.Files != null)
                foreach (KeyValuePair<string, string> f in tools.Files) env.Files[Text(f.Key, values)] = Text(f.Value, values);
            if (tools.Scripted != null)
            {
                foreach (ScriptedToolResult r in tools.Scripted)
                {
                    env.Scripted.Add(new ScriptedToolResult
                    {
                        Tool = r.Tool,
                        WhenArgumentContains = r.WhenArgumentContains == null ? null : Text(r.WhenArgumentContains, values),
                        Result = Text(r.Result ?? "", values),
                        IsError = r.IsError,
                        ExitCode = r.ExitCode,
                        Times = r.Times,
                        Acts = r.Acts
                    });
                }
            }
            if (tools.Actions != null) env.Actions = tools.Actions.Select(a => Action(a, values)).ToList();
            if (tools.FailWrites != null) env.FailWrites = tools.FailWrites.Select(p => Text(p, values)).ToList();
            return env;
        }

        private static ToolAction Action(ToolAction given, Dictionary<string, string>? values)
        {
            return new ToolAction
            {
                Tool = given.Tool, Kind = given.Kind, WhenArgumentContains = given.WhenArgumentContains == null ? null : Text(given.WhenArgumentContains, values),
                WhenArgumentMissing = given.WhenArgumentMissing, Where = Values(given.Where, values),
                Path = Text(given.Path, values), Fields = given.Fields.Select(f => Text(f, values)).ToList(), Set = Values(given.Set, values), Append = Values(given.Append, values),
                NewId = given.NewId == null ? null : Text(given.NewId, values), Success = given.Success == null ? null : Text(given.Success, values),
                Rules = given.Rules.Select(r => Rule(r, values)).ToList()
            };
        }

        private static ToolRule Rule(ToolRule r, Dictionary<string, string>? values)
        {
            return new ToolRule
            {
                Kind = r.Kind, Path = Text(r.Path, values), Field = Text(r.Field, values), Values = r.Values.Select(v => Json(v, values)).ToList(),
                Min = r.Min, Max = r.Max, Text = Text(r.Text, values), Message = Text(r.Message, values)
            };
        }

        // The values of an action are JSON.
        private static Dictionary<string, string> Values(Dictionary<string, string> given, Dictionary<string, string>? values)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> v in given) ret[Text(v.Key, values)] = Json(v.Value, values);
            return ret;
        }

        private static string Text(string text, Dictionary<string, string>? values)
        {
            return values == null ? text : Substitute(text, values);
        }

        private static string Json(string json, Dictionary<string, string>? values)
        {
            return values == null ? json : SubstituteJson(json, values);
        }

        /// <summary>
        /// Replace {{name}} placeholders with values. Unknown placeholders are left as they are.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="values">Values.</param>
        /// <returns>Text with placeholders replaced.</returns>
        public static string Substitute(string text, Dictionary<string, string> values)
        {
            ArgumentNullException.ThrowIfNull(text);
            Guard.NoNullValues(values, nameof(values));
            if (String.IsNullOrEmpty(text)) return text ?? "";
            return _Placeholder.Replace(text, m =>
            {
                string? v;
                return values.TryGetValue(m.Groups[1].Value, out v) ? v : m.Value;
            });
        }

        private static string SubstituteJson(string json, Dictionary<string, string> values)
        {
            return _Placeholder.Replace(json, m =>
            {
                string? v;
                if (!values.TryGetValue(m.Groups[1].Value, out v)) return m.Value;
                string encoded = JsonEncodedText.Encode(v, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping).ToString();
                return encoded;
            });
        }
    }
}

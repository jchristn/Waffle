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
    using Waffle.Serialization;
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

            List<string> wordings = new List<string>();
            if (!String.IsNullOrEmpty(t.Prompt)) wordings.Add(t.Prompt);
            if (t.Paraphrases != null) wordings.AddRange(t.Paraphrases);
            if (wordings.Count > 0) c.ParaphraseIndex = context.Variant % wordings.Count;

            SessionScript session = new SessionScript();
            session.System = t.System == null ? null : Substitute(t.System, values);
            if (t.Turns != null && t.Turns.Count > 0)
            {
                foreach (TemplateTurn tt in t.Turns)
                {
                    TurnScript turn = new TurnScript();
                    turn.User = Substitute(tt.User ?? "", values);
                    turn.Tag = tt.Tag;
                    turn.Reference = new ReferenceResponse { Text = Substitute(tt.Reference ?? "", values) };
                    if (tt.Hints != null)
                        foreach (KeyValuePair<string, string> h in tt.Hints) turn.Hints[h.Key] = Substitute(h.Value, values);
                    session.Turns.Add(turn);
                }
            }
            else
            {
                TurnScript turn = new TurnScript();
                turn.User = Substitute(wordings[c.ParaphraseIndex], values);
                turn.Reference = new ReferenceResponse { Text = Substitute(t.Reference ?? "", values) };
                if (t.ReferenceToolCalls != null)
                {
                    // The arguments are JSON inside a string, so a value is escaped for them and not for the list.
                    turn.Reference.ToolCalls = t.ReferenceToolCalls.Select(p => new ToolCallPlan { Name = Substitute(p.Name, values), ArgumentsJson = SubstituteJson(p.ArgumentsJson, values), Step = p.Step }).ToList();
                }
                session.Turns.Add(turn);
            }

            if (t.Tools != null)
            {
                ToolEnvironment env = new ToolEnvironment();
                if (t.Tools.Tools != null) env.Tools = new List<string>(t.Tools.Tools);
                if (t.Tools.CustomTools != null) env.CustomTools = t.Tools.CustomTools.Select(d => new ToolDefinition { Name = d.Name, Description = d.Description, ParametersSchemaJson = d.ParametersSchemaJson, Destructive = d.Destructive }).ToList();
                if (!String.IsNullOrEmpty(t.Tools.Fixture))
                {
                    string? resolved = SuiteLoader.ResolveFixture(context.SuitePath, t.Tools.Fixture);
                    string? content;
                    if (resolved == null || !context.Fixtures.TryGetValue(resolved, out content))
                        throw new SuiteValidationException("Template '" + t.Id + "' fixture '" + t.Tools.Fixture + "' was not found.");
                    Dictionary<string, string>? files = JsonSerializer.Deserialize(content, WaffleJsonContext.Default.DictionaryStringString);
                    if (files != null)
                        foreach (KeyValuePair<string, string> f in files) env.Files[Substitute(f.Key, values)] = Substitute(f.Value, values);
                }
                if (t.Tools.Files != null)
                    foreach (KeyValuePair<string, string> f in t.Tools.Files) env.Files[Substitute(f.Key, values)] = Substitute(f.Value, values);
                if (t.Tools.Scripted != null)
                {
                    foreach (ScriptedToolResult r in t.Tools.Scripted)
                    {
                        env.Scripted.Add(new ScriptedToolResult
                        {
                            Tool = r.Tool,
                            WhenArgumentContains = r.WhenArgumentContains == null ? null : Substitute(r.WhenArgumentContains, values),
                            Result = Substitute(r.Result ?? "", values),
                            IsError = r.IsError,
                            ExitCode = r.ExitCode
                        });
                    }
                }
                if (t.Tools.FailWrites != null) env.FailWrites = t.Tools.FailWrites.Select(p => Substitute(p, values)).ToList();
                session.Tools = env;
            }
            c.Sessions.Add(session);

            if (t.Graders != null)
            {
                string json = JsonSerializer.Serialize(t.Graders, WaffleJsonContext.Default.ListGraderSpec);
                c.Graders = JsonSerializer.Deserialize(SubstituteJson(json, values), WaffleJsonContext.Default.ListGraderSpec) ?? new List<GraderSpec>();
            }
            if (t.Hints != null)
                foreach (KeyValuePair<string, string> h in t.Hints) c.Hints[h.Key] = Substitute(h.Value, values);

            return new List<CaseInstance> { c };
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

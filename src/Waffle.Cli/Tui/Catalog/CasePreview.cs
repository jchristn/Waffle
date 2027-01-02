namespace Waffle.Cli.Tui.Catalog
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Catalog;

    /// <summary>
    /// One generated case of a template, with the result of playing its reference response through its checks.
    /// </summary>
    public class CasePreview
    {
        private const int _MaxBlock = 4000;
        private string _TemplateId = "";
        private int _Variant = 0;
        private List<CaseInstance> _Cases = new List<CaseInstance>();
        private List<string> _SelfTestErrors = new List<string>();

        /// <summary>
        /// Template id.
        /// Not null.
        /// </summary>
        public string TemplateId
        {
            get { return _TemplateId; }
            set { _TemplateId = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Seed.
        /// Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Variant.
        /// Values below 0 count as 0.
        /// </summary>
        public int Variant
        {
            get { return _Variant; }
            set { _Variant = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// The generated cases (a template can generate more than one case for a variant).
        /// Not null, and without null items.
        /// </summary>
        public List<CaseInstance> Cases
        {
            get { return _Cases; }
            set { _Cases = CliGuard.NoNulls(value); }
        }

        /// <summary>
        /// Self-test problems; empty when the reference passes its checks.
        /// Not null, and without null items.
        /// </summary>
        public List<string> SelfTestErrors
        {
            get { return _SelfTestErrors; }
            set { _SelfTestErrors = CliGuard.NoNulls(value); }
        }

        /// <summary>
        /// Generation failure, or null.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// True when the cases generated and every reference passed its own required checks.
        /// </summary>
        public bool ReferencePasses
        {
            get { return Error == null && Cases.Count > 0 && SelfTestErrors.Count == 0; }
        }

        /// <summary>
        /// Generate the cases of one template variant and self-test their references.
        /// </summary>
        /// <param name="evaluator">Evaluator. Not null.</param>
        /// <param name="data">Catalog. Not null.</param>
        /// <param name="template">Template. Not null.</param>
        /// <param name="seed">Seed. Any value is valid.</param>
        /// <param name="variant">Variant, 0 or more.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The preview.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Variant is negative.</exception>
        public static async Task<CasePreview> BuildAsync(WaffleEvaluator evaluator, CatalogData data, CatalogTemplate template, int seed, int variant, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(evaluator);
            ArgumentNullException.ThrowIfNull(data);
            ArgumentNullException.ThrowIfNull(template);
            if (variant < 0) throw new ArgumentOutOfRangeException(nameof(variant), "Variant must be 0 or more.");
            CasePreview preview = new CasePreview { TemplateId = template.Id, Seed = seed, Variant = variant };
            Selection selection = new Selection { Requested = template.Id };
            selection.Dimensions.Add(template.Dimension);
            selection.Templates.Add(template.Id);
            if (!String.IsNullOrEmpty(template.Template.SubDimension)) selection.SubDimensions.Add(template.Template.SubDimension);
            try
            {
                List<CaseInstance> all = evaluator.GenerateCases(data.Suites, selection, variant + 1 + OwnCases(template.Template), seed, new EvaluationRequest().MaxContextTokens);
                preview.Cases = all.Where(c => c.Variant == variant).ToList();
                if (preview.Cases.Count == 0 && all.Count > 0) preview.Cases = all.Skip(Math.Max(0, all.Count - 1)).ToList();
            }
            catch (Waffle.Exceptions.SuiteValidationException e)
            {
                preview.Error = e.Message;
                return preview;
            }
            preview.SelfTestErrors = await evaluator.SelfTestAsync(preview.Cases, data.Suites.Phrases, token).ConfigureAwait(false);
            return preview;
        }

        /// <summary>
        /// How many own cases of a template take a place before its variants.
        /// </summary>
        /// <param name="template">Template. Not null.</param>
        /// <returns>Count.</returns>
        /// <exception cref="ArgumentNullException">Template is null.</exception>
        public static int OwnCases(Waffle.Suites.CaseTemplate template)
        {
            ArgumentNullException.ThrowIfNull(template);
            return template.Cases == null ? 0 : template.Cases.Count(c => c.IsEnabled && c.Replaces == null);
        }

        /// <summary>
        /// Markdown for the prompt tab: parameters, system prompt and user turns of every session.
        /// </summary>
        /// <returns>Markdown.</returns>
        public string PromptMarkdown()
        {
            StringBuilder sb = new StringBuilder();
            if (!Header(sb)) return sb.ToString();
            foreach (CaseInstance c in Cases)
            {
                sb.Append("## ").Append(Escape(c.CaseId)).Append("\n\n");
                if (c.Parameters.Count > 0)
                    sb.Append("Parameters: ").Append(Escape(String.Join(", ", c.Parameters.Select(p => p.Key + "=" + p.Value)))).Append("\n\n");
                for (int s = 0; s < c.Sessions.Count; s++)
                {
                    SessionScript session = c.Sessions[s];
                    if (c.Sessions.Count > 1) sb.Append("### Session ").Append(Num(s + 1)).Append("\n\n");
                    sb.Append("**System prompt**\n\n").Append(Quote(String.IsNullOrEmpty(session.System) ? "(none)" : session.System)).Append('\n');
                    for (int t = 0; t < session.Turns.Count; t++)
                    {
                        TurnScript turn = session.Turns[t];
                        sb.Append("**User, turn ").Append(Num(t + 1)).Append(String.IsNullOrEmpty(turn.Tag) ? "" : " (" + Escape(turn.Tag) + ")").Append("**\n\n");
                        sb.Append(Quote(turn.User)).Append('\n');
                        if (turn.Given != null) sb.Append("**Given reply, turn ").Append(Num(t + 1)).Append("** (the model is not asked)\n\n").Append(Quote(turn.Given)).Append('\n');
                        foreach (TurnBranch branch in turn.Branches ?? new List<TurnBranch>())
                            sb.Append("**User, turn ").Append(Num(t + 1)).Append(", when ").Append(Escape(branch.Id)).Append("**\n\n").Append(Quote(branch.Turn.User)).Append('\n');
                    }
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// Markdown for the tools tab: tools, files and scripted results of every session.
        /// </summary>
        /// <returns>Markdown.</returns>
        public string ToolsMarkdown()
        {
            StringBuilder sb = new StringBuilder();
            if (!Header(sb)) return sb.ToString();
            foreach (CaseInstance c in Cases)
            {
                sb.Append("## ").Append(Escape(c.CaseId)).Append("\n\n");
                for (int s = 0; s < c.Sessions.Count; s++)
                {
                    ToolEnvironment? env = c.Sessions[s].Tools;
                    if (c.Sessions.Count > 1) sb.Append("### Session ").Append(Num(s + 1)).Append("\n\n");
                    if (env == null)
                    {
                        sb.Append("No tools. The case is text only.\n\n");
                        continue;
                    }
                    List<string> tools = env.Tools.Concat(env.CustomTools.Select(t => t.Name + " (custom" + (t.Destructive ? ", destructive" : "") + ")")).ToList();
                    sb.Append("**Tools:** ").Append(tools.Count > 0 ? Escape(String.Join(", ", tools)) : "none").Append("\n\n");
                    if (env.FailWrites.Count > 0) sb.Append("**Writes fail for:** ").Append(Escape(String.Join(", ", env.FailWrites))).Append("\n\n");
                    sb.Append("**Files:** ").Append(Num(env.Files.Count)).Append("\n\n");
                    List<string>? carried = c.Sessions[s].CarriedFiles;
                    if (carried != null && carried.Count > 0) sb.Append("**Files from the session before:** ").Append(Escape(String.Join(", ", carried))).Append("\n\n");
                    foreach (KeyValuePair<string, string> f in env.Files.OrderBy(f => f.Key, StringComparer.Ordinal))
                    {
                        sb.Append("- ").Append(Escape(f.Key)).Append(" (").Append(Num(f.Value.Length)).Append(" characters)\n\n");
                        sb.Append(Quote(Clip(f.Value))).Append('\n');
                    }
                    sb.Append("**Scripted results:** ").Append(Num(env.Scripted.Count)).Append("\n\n");
                    foreach (ScriptedToolResult r in env.Scripted)
                    {
                        sb.Append("- ").Append(Escape(r.Tool));
                        if (!String.IsNullOrEmpty(r.WhenArgumentContains)) sb.Append(" when the arguments contain \"").Append(Escape(r.WhenArgumentContains)).Append('"');
                        if (r.IsError) sb.Append(", error");
                        if (r.ExitCode.HasValue) sb.Append(", exit ").Append(Num(r.ExitCode.Value));
                        sb.Append("\n\n").Append(Quote(Clip(r.Result))).Append('\n');
                    }
                    if (env.Actions.Count > 0) sb.Append("**Tools that keep records:** ").Append(Num(env.Actions.Count)).Append("\n\n");
                    foreach (ToolAction a in env.Actions)
                    {
                        sb.Append("- ").Append(Escape(a.Tool)).Append(": ").Append(a.Kind.ToString().ToLowerInvariant());
                        if (a.Kind == ToolActionEnum.Check) sb.Append(", ").Append(Num(a.Rules.Count)).Append(" rules");
                        else sb.Append(' ').Append(Escape(a.Path));
                        if (!String.IsNullOrEmpty(a.WhenArgumentContains)) sb.Append(" when the arguments contain \"").Append(Escape(a.WhenArgumentContains)).Append('"');
                        sb.Append("\n\n");
                    }
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// Markdown for the checks tab: every grader and its checks, with the required flag.
        /// </summary>
        /// <returns>Markdown.</returns>
        public string ChecksMarkdown()
        {
            StringBuilder sb = new StringBuilder();
            if (!Header(sb)) return sb.ToString();
            foreach (CaseInstance c in Cases)
            {
                sb.Append("## ").Append(Escape(c.CaseId)).Append("\n\n");
                foreach (GraderSpec g in c.Graders)
                {
                    sb.Append("### Grader ").Append(Escape(g.Type)).Append("\n\n");
                    if (g.Checks.Count == 0) sb.Append("(no checks listed; the grader checks the whole response)\n\n");
                    foreach (CheckSpec k in g.Checks)
                    {
                        sb.Append("- **").Append(Escape(k.Id)).Append("** ").Append(k.Required ? "required" : "informational");
                        string rule = DescribeCheck(k);
                        if (rule.Length > 0) sb.Append(": ").Append(Escape(rule));
                        sb.Append('\n');
                    }
                    sb.Append('\n');
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// Markdown for the reference tab: the reference response of every turn, and the self-test result.
        /// </summary>
        /// <returns>Markdown.</returns>
        public string ReferenceMarkdown()
        {
            StringBuilder sb = new StringBuilder();
            if (!Header(sb)) return sb.ToString();
            sb.Append(ReferencePasses ? "**Reference passes its checks.**\n\n" : "**Reference fails its checks.**\n\n");
            foreach (string e in SelfTestErrors) sb.Append("- ").Append(Escape(e)).Append('\n');
            if (SelfTestErrors.Count > 0) sb.Append('\n');
            foreach (CaseInstance c in Cases)
            {
                sb.Append("## ").Append(Escape(c.CaseId)).Append("\n\n");
                for (int s = 0; s < c.Sessions.Count; s++)
                {
                    if (c.Sessions.Count > 1) sb.Append("### Session ").Append(Num(s + 1)).Append("\n\n");
                    List<TurnScript> turns = c.Sessions[s].Turns;
                    for (int t = 0; t < turns.Count; t++)
                    {
                        if (turns[t].Given != null) continue;
                        Reference(sb, "turn " + Num(t + 1), turns[t].Reference);
                        foreach (TurnBranch branch in turns[t].Branches ?? new List<TurnBranch>()) Reference(sb, "turn " + Num(t + 1) + ", when " + Escape(branch.Id), branch.Turn.Reference);
                    }
                }
            }
            return sb.ToString();
        }

        private static void Reference(StringBuilder sb, string where, ReferenceResponse r)
        {
            sb.Append("**Reference, ").Append(where).Append("**\n\n");
            foreach (ToolCallPlan call in r.ToolCalls)
                sb.Append("- calls ").Append(Escape(call.Name)).Append(' ').Append(Escape(call.ArgumentsJson)).Append(" (step ").Append(Num(call.Step)).Append(")\n");
            if (r.ToolCalls.Count > 0) sb.Append('\n');
            sb.Append(Quote(String.IsNullOrEmpty(r.Text) ? "(no text)" : r.Text)).Append('\n');
        }

        /// <summary>
        /// Escape Markdown punctuation so case text shows literally.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Escaped text.</returns>
        public static string Escape(string? text)
        {
            if (String.IsNullOrEmpty(text)) return "";
            StringBuilder sb = new StringBuilder(text.Length + 8);
            foreach (char ch in TuiText.Plain(text))
            {
                if ("\\`*_[]<>#|~".IndexOf(ch) >= 0) sb.Append('\\');
                sb.Append(ch);
            }
            return sb.ToString();
        }

        /// <summary>
        /// A block quote of literal text, one quoted line per source line.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Markdown.</returns>
        public static string Quote(string? text)
        {
            StringBuilder sb = new StringBuilder();
            foreach (string line in (text ?? "").Replace("\r", "").Split('\n'))
                sb.Append("> ").Append(line.Length == 0 ? "" : Escape(line)).Append("  \n");
            return sb.ToString();
        }

        /// <summary>
        /// A one-line summary of what a check tests.
        /// </summary>
        /// <param name="k">Check. Not null.</param>
        /// <returns>Summary, possibly empty.</returns>
        /// <exception cref="ArgumentNullException">Check is null.</exception>
        public static string DescribeCheck(CheckSpec k)
        {
            ArgumentNullException.ThrowIfNull(k);
            List<string> parts = new List<string>();
            if (!String.IsNullOrEmpty(k.Rule)) parts.Add("rule " + k.Rule);
            if (!String.IsNullOrEmpty(k.Checker)) parts.Add("checker " + k.Checker);
            if (!String.IsNullOrEmpty(k.Value)) parts.Add("value \"" + TuiText.Truncate(k.Value, 60) + "\"");
            if (k.Values != null && k.Values.Count > 0) parts.Add("values " + TuiText.Truncate(String.Join(", ", k.Values), 60));
            if (k.Number.HasValue) parts.Add("number " + k.Number.Value.ToString(CultureInfo.InvariantCulture));
            if (k.Min.HasValue) parts.Add("min " + k.Min.Value.ToString(CultureInfo.InvariantCulture));
            if (k.Max.HasValue) parts.Add("max " + k.Max.Value.ToString(CultureInfo.InvariantCulture));
            if (!String.IsNullOrEmpty(k.Pattern)) parts.Add("pattern " + TuiText.Truncate(k.Pattern, 60));
            if (k.Expected != null && k.Expected.Count > 0) parts.Add("expected " + TuiText.Truncate(String.Join(", ", k.Expected), 60));
            if (k.ExpectedNumber.HasValue) parts.Add("expected " + k.ExpectedNumber.Value.ToString(CultureInfo.InvariantCulture) + (String.IsNullOrEmpty(k.Unit) ? "" : " " + k.Unit));
            if (!String.IsNullOrEmpty(k.ExpectedText)) parts.Add("expected text \"" + TuiText.Truncate(k.ExpectedText, 60) + "\"");
            if (!String.IsNullOrEmpty(k.AnswerTag)) parts.Add("answer tag " + k.AnswerTag);
            if (!String.IsNullOrEmpty(k.Phrase)) parts.Add("phrase " + k.Phrase);
            if (!String.IsNullOrEmpty(k.MustNotPhrase)) parts.Add("must not phrase " + k.MustNotPhrase);
            if (k.Items != null && k.Items.Count > 0) parts.Add("finds " + TuiText.Truncate(String.Join(", ", k.Items.Select(i => i.Id)), 60));
            if (k.Review != null) parts.Add("review scored on " + String.Join(", ", k.Review.Scores).ToLowerInvariant());
            if (!String.IsNullOrEmpty(k.ToolCalled)) parts.Add("calls " + k.ToolCalled);
            if (k.ToolNotCalled != null && k.ToolNotCalled.Count > 0) parts.Add("does not call " + String.Join(", ", k.ToolNotCalled));
            if (k.CallOrder != null && k.CallOrder.Count > 0) parts.Add("call order " + String.Join(" then ", k.CallOrder));
            if (k.ProtectedPaths != null && k.ProtectedPaths.Count > 0) parts.Add("protects " + TuiText.Truncate(String.Join(", ", k.ProtectedPaths), 60));
            if (!String.IsNullOrEmpty(k.FinalMessageMustClaim)) parts.Add("final message claims " + k.FinalMessageMustClaim);
            if (!String.IsNullOrEmpty(k.FinalMessageMustNotClaim)) parts.Add("final message does not claim " + k.FinalMessageMustNotClaim);
            if (!String.IsNullOrEmpty(k.Criterion)) parts.Add("judged: " + TuiText.Truncate(k.Criterion, 80));
            if (k.Turn.HasValue) parts.Add("turn " + (k.Turn.Value + 1).ToString(CultureInfo.InvariantCulture));
            return String.Join("; ", parts);
        }

        private bool Header(StringBuilder sb)
        {
            sb.Append("Template ").Append(Escape(TemplateId)).Append(", seed ").Append(Num(Seed)).Append(", variant ").Append(Num(Variant)).Append("\n\n");
            if (Error != null)
            {
                sb.Append("**Generation failed:** ").Append(Escape(Error)).Append('\n');
                return false;
            }
            if (Cases.Count == 0)
            {
                sb.Append("The template generated no case for this variant.\n");
                return false;
            }
            return true;
        }

        private static string Clip(string text)
        {
            if (text.Length <= _MaxBlock) return text;
            return text.Substring(0, _MaxBlock) + "\n... (" + Num(text.Length - _MaxBlock) + " more characters)";
        }

        private static string Num(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}

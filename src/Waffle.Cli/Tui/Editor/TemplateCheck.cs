namespace Waffle.Cli.Tui.Editor
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Suites;

    /// <summary>
    /// The result of checking a template draft the way <c>waffle validate</c> checks a suite folder: the text must be
    /// one JSON object, the suite file with the template in it must load and pass the structural checks, and every
    /// generated variant's reference response must pass its own checks. Also holds the preview of one variant.
    /// </summary>
    public class TemplateCheck
    {
        private int _DistinctCases = 0;
        private List<TemplateProblem> _Problems = new List<TemplateProblem>();
        private int _Cases = 0;
        private string _FileContent = "";

        /// <summary>
        /// Variants generated and self-tested, as <c>waffle validate</c> does.
        /// </summary>
        public const int Variants = 3;

        /// <summary>
        /// Distinct cases a template should be able to give before the check warns that it repeats.
        /// </summary>
        public const int VarietyTarget = 30;

        /// <summary>
        /// Distinct cases the template can give, up to VarietyTarget; 0 before the variety check runs.
        /// Values below 0 count as 0.
        /// </summary>
        public int DistinctCases
        {
            get { return _DistinctCases; }
            set { _DistinctCases = CliGuard.AtLeast(value, 0); }
        }

        private static readonly Regex _Quoted = new Regex("'([^']+)'", RegexOptions.CultureInvariant);
        private static readonly Regex _Placeholder = new Regex("\\{\\{\\s*([A-Za-z0-9_]+)\\s*\\}\\}", RegexOptions.CultureInvariant);
        private static readonly Regex _Word = new Regex("[A-Za-z][A-Za-z0-9_]{2,}", RegexOptions.CultureInvariant);

        /// <summary>
        /// The template id in the text, or null.
        /// </summary>
        public string? TemplateId { get; set; } = null;

        /// <summary>
        /// Problems, blocking ones first.
        /// Not null, and without null items.
        /// </summary>
        public List<TemplateProblem> Problems
        {
            get { return _Problems; }
            set { _Problems = CliGuard.NoNulls(value); }
        }

        /// <summary>
        /// Cases generated over every checked variant.
        /// Values below 0 count as 0.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Preview of the chosen variant, or null when the template did not load.
        /// </summary>
        public CasePreview? Preview { get; set; } = null;

        /// <summary>
        /// The suite file text the check loaded.
        /// Not null.
        /// </summary>
        public string FileContent
        {
            get { return _FileContent; }
            set { _FileContent = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// True when the text is one JSON object.
        /// </summary>
        public bool ParsesAsJson { get; set; } = false;

        /// <summary>
        /// True when nothing blocks the template: it loads, generates, and its references pass.
        /// </summary>
        public bool Passed
        {
            get { return ParsesAsJson && Cases > 0 && !Problems.Any(p => p.Blocking); }
        }

        /// <summary>
        /// The 1-based editor lines that have a problem.
        /// </summary>
        public HashSet<int> ProblemLines
        {
            get { return new HashSet<int>(Problems.Where(p => p.Line > 0).Select(p => p.Line)); }
        }

        /// <summary>
        /// Check a draft.
        /// </summary>
        /// <param name="evaluator">Evaluator. Not null.</param>
        /// <param name="folders">Suite folders, full paths. Not null.</param>
        /// <param name="draft">Draft. Not null.</param>
        /// <param name="text">Template text. Not null.</param>
        /// <param name="fileContent">The suite file's current text, or null when it does not exist.</param>
        /// <param name="seed">Seed. Any value is valid.</param>
        /// <param name="variant">Variant to preview, 0 or more.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The check.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static async Task<TemplateCheck> RunAsync(WaffleEvaluator evaluator, IEnumerable<string> folders, TemplateDraft draft, string text, string? fileContent, int seed, int variant, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(evaluator);
            ArgumentNullException.ThrowIfNull(folders);
            ArgumentNullException.ThrowIfNull(draft);
            ArgumentNullException.ThrowIfNull(text);
            TemplateCheck check = new TemplateCheck();

            // 1. One JSON object, with line and column of a syntax error.
            JsonDocumentOptions options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(text, options))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object)
                    {
                        check.Problems.Add(new TemplateProblem { Scope = "json", Message = "A template is one JSON object: start with { and end with }.", Line = 1, Column = 1 });
                        return check;
                    }
                    JsonElement id;
                    if (doc.RootElement.TryGetProperty("id", out id) && id.ValueKind == JsonValueKind.String) check.TemplateId = id.GetString();
                }
            }
            catch (JsonException e)
            {
                int line = e.LineNumber.HasValue ? (int)e.LineNumber.Value + 1 : 0;
                int column = e.BytePositionInLine.HasValue ? (int)e.BytePositionInLine.Value + 1 : 0;
                check.Problems.Add(new TemplateProblem { Scope = "json", Message = JsonMessage(e), Line = line, Column = column });
                return check;
            }
            check.ParsesAsJson = true;
            if (String.IsNullOrWhiteSpace(check.TemplateId))
            {
                check.Problems.Add(new TemplateProblem { Scope = "template", Message = "The template needs a string \"id\", for example \"" + draft.Dimension + ".custom.example\".", Line = 1 });
                return check;
            }

            // 2. The suite file with the template in it, loaded with every other suite.
            check.FileContent = draft.Compose(fileContent, text);
            OverlaySuiteSource overlay = new OverlaySuiteSource(draft.Folder, draft.RelativePath, check.FileContent);
            List<string> folderList = folders.ToList();
            if (!folderList.Any(f => String.Equals(System.IO.Path.GetFullPath(f), overlay.Name, StringComparison.Ordinal))) folderList.Add(draft.Folder);
            WorkspaceLoad load = await SuiteWorkspace.LoadAsync(evaluator, folderList, overlay, token).ConfigureAwait(false);
            string filePrefix = overlay.Name + ": " + draft.RelativePath.Replace('\\', '/') + ": ";
            string templatePrefix = filePrefix + "template '" + check.TemplateId + "': ";
            foreach (string error in load.Errors)
            {
                if (error.StartsWith(templatePrefix, StringComparison.Ordinal))
                    check.Add("template", error.Substring(templatePrefix.Length), text, check.TemplateId);
                else if (error.StartsWith(filePrefix + "template '", StringComparison.Ordinal))
                    check.Add("folder", error.Substring(filePrefix.Length), text, check.TemplateId);
                else if (error.StartsWith(filePrefix, StringComparison.Ordinal))
                    check.Add("suite file", error.Substring(filePrefix.Length), text, check.TemplateId);
                else
                    check.Add("folder", error, text, check.TemplateId);
            }
            if (check.Problems.Any(p => p.Blocking)) return Sorted(check);

            LoadedSuite? suite = load.Suites.Suites.FirstOrDefault(s => String.Equals(s.Source, overlay.Name, StringComparison.Ordinal)
                && String.Equals(s.Path, draft.RelativePath.Replace('\\', '/'), StringComparison.Ordinal));
            CaseTemplate? template = suite?.Suite.Templates.FirstOrDefault(t => String.Equals(t.Id, check.TemplateId, StringComparison.Ordinal));
            if (suite == null || template == null)
            {
                check.Problems.Add(new TemplateProblem { Scope = "suite file", Message = "The template did not load from the suite file." });
                return Sorted(check);
            }

            // A template that is off makes no cases, and that is what its author wants.
            if (!template.IsEnabled) return Sorted(check);

            // 3. Generate the variants and play their references, as waffle validate does.
            Selection selection = new Selection { Requested = template.Id };
            selection.Dimensions.Add(suite.Suite.Dimension);
            selection.Templates.Add(template.Id);
            if (!String.IsNullOrEmpty(template.SubDimension)) selection.SubDimensions.Add(template.SubDimension);
            int variants = Math.Max(Variants, variant + 1) + CasePreview.OwnCases(template);
            List<CaseInstance> cases;
            try
            {
                cases = evaluator.GenerateCases(load.Suites, selection, variants, seed, Int32.MaxValue);
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                // Generators run on text the user is typing; any failure is a problem to show, never a crash.
                check.Problems.Add(new TemplateProblem { Scope = "template", Message = "Generation failed: " + e.Message, Line = LineOf(text, e.Message, check.TemplateId) });
                return Sorted(check);
            }
            check.Cases = cases.Count;
            if (cases.Count == 0) check.Problems.Add(new TemplateProblem { Scope = "template", Message = "The template generated no case." });
            List<string> selfTest;
            try
            {
                selfTest = await evaluator.SelfTestAsync(cases, load.Suites.Phrases, token).ConfigureAwait(false);
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                selfTest = new List<string> { "the self-test failed: " + e.Message };
            }
            foreach (string error in selfTest) check.Add("self-test", error.StartsWith("self-test: ", StringComparison.Ordinal) ? error.Substring(11) : error, text, check.TemplateId);

            // 4. Variety: a run skips repeated cases, so a template that cannot vary adds only a few cases.
            try
            {
                CaseGeneration variety = evaluator.GenerateCases(load.Suites, selection, new CaseTargets { MinPerDimension = VarietyTarget, MaxVariantsPerTemplate = 200 }, seed, Int32.MaxValue, null);
                check.DistinctCases = variety.Cases.Count;
                if (variety.Cases.Count < VarietyTarget)
                {
                    check.Problems.Add(new TemplateProblem
                    {
                        Scope = "variety",
                        Message = "Only " + variety.Cases.Count + " distinct " + (variety.Cases.Count == 1 ? "case" : "cases") + " can be generated; after that the variants repeat. "
                            + "A run skips repeated cases, so this template adds at most that many to its dimension's case target. "
                            + "Vary it with {{parameters}} (pick or range), paraphrases, or generator options."
                    });
                }
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                check.DistinctCases = 0;
            }

            CasePreview preview = new CasePreview { TemplateId = template.Id, Seed = seed, Variant = variant };
            preview.Cases = cases.Where(c => c.Variant == variant).ToList();
            preview.SelfTestErrors = selfTest.Where(e => preview.Cases.Any(c => e.Contains(c.CaseId, StringComparison.Ordinal))).ToList();
            check.Preview = preview;
            return Sorted(check);
        }

        /// <summary>
        /// A short message for a JSON syntax error, without the reader's internal path details.
        /// </summary>
        /// <param name="e">Exception. Not null.</param>
        /// <returns>Message.</returns>
        public static string JsonMessage(JsonException e)
        {
            ArgumentNullException.ThrowIfNull(e);
            string message = e.Message;
            int cut = message.IndexOf(" LineNumber:", StringComparison.Ordinal);
            if (cut > 0) message = message.Substring(0, cut);
            return message.Trim();
        }

        /// <summary>
        /// The 1-based line a message most likely points at: a quoted name, a placeholder or a field name from the
        /// message, found in the text as a JSON string; 0 when nothing matches.
        /// </summary>
        /// <param name="text">Template text.</param>
        /// <param name="message">Message.</param>
        /// <param name="templateId">The template id, which is not used as a hint.</param>
        /// <returns>Line or 0.</returns>
        public static int LineOf(string? text, string? message, string? templateId)
        {
            if (String.IsNullOrEmpty(text) || String.IsNullOrEmpty(message)) return 0;
            List<string> needles = new List<string>();
            foreach (Match m in _Placeholder.Matches(message)) needles.Add(m.Value);
            foreach (Match m in _Quoted.Matches(message))
                if (!String.Equals(m.Groups[1].Value, templateId, StringComparison.Ordinal)) needles.Add("\"" + m.Groups[1].Value + "\"");
            foreach (Match m in _Word.Matches(message)) needles.Add("\"" + m.Value + "\"");
            foreach (string needle in needles)
            {
                int at = text.IndexOf(needle, StringComparison.Ordinal);
                if (at >= 0) return 1 + text.Take(at).Count(c => c == '\n');
            }
            return 0;
        }

        private void Add(string scope, string message, string text, string? templateId)
        {
            Problems.Add(new TemplateProblem { Scope = scope, Message = message, Line = String.Equals(scope, "folder", StringComparison.Ordinal) ? 0 : LineOf(text, message, templateId) });
        }

        private static TemplateCheck Sorted(TemplateCheck check)
        {
            check.Problems = check.Problems.OrderBy(p => p.Blocking ? 0 : 1).ToList();
            return check;
        }
    }
}

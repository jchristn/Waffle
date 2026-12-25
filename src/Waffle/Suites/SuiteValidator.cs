namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Generators;
    using Waffle.Graders;
    using Waffle.Serialization;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Structural validation of loaded suites: format, ids, references and placeholders. The reference self-test
    /// (every case's reference response passes its own checks) is run by WaffleEvaluator.ValidateSuitesAsync.
    /// Thread safe (stateless).
    /// </summary>
    public static class SuiteValidator
    {
        private static readonly Regex _Placeholder = new Regex(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}", RegexOptions.Compiled, TimeSpan.FromSeconds(1));
        private static readonly HashSet<string> _Kinds = new HashSet<string>(StringComparer.Ordinal) { "trap", "control", "standard" };

        /// <summary>
        /// Validate loaded suites.
        /// </summary>
        /// <param name="loaded">Loaded suites. Not null.</param>
        /// <param name="generators">Generator registry.</param>
        /// <param name="graders">Grader registry.</param>
        /// <returns>Errors, each naming the suite file and template. Empty when valid.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static List<string> Validate(LoadedSuites loaded, GeneratorRegistry generators, GraderRegistry graders)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            ArgumentNullException.ThrowIfNull(generators);
            ArgumentNullException.ThrowIfNull(graders);

            List<string> errors = new List<string>();
            HashSet<string> suiteIds = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, string> templateIds = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (LoadedSuite ls in loaded.Suites)
            {
                SuiteFile s = ls.Suite;
                string where = ls.Source + ": " + ls.Path;
                if (s.SchemaVersion != 1) errors.Add(where + ": schemaVersion must be 1 (found " + s.SchemaVersion + ").");
                if (String.IsNullOrWhiteSpace(s.Id)) errors.Add(where + ": id is missing.");
                else if (!suiteIds.Add(s.Id)) errors.Add(where + ": suite id '" + s.Id + "' is used by more than one suite file.");
                if (s.Version < 1) errors.Add(where + ": version is missing or below 1. Raise it whenever a prompt, parameter or check changes.");
                if (String.IsNullOrWhiteSpace(s.Dimension) || DimensionCatalog.Get(s.Dimension) == null)
                    errors.Add(where + ": dimension '" + s.Dimension + "' is not one of " + String.Join(", ", DimensionCatalog.Dimensions.Select(d => d.Id)) + ".");
                if (s.Templates == null || s.Templates.Count < 1)
                {
                    errors.Add(where + ": no templates.");
                    continue;
                }

                foreach (CaseTemplate? t in s.Templates)
                {
                    if (t == null)
                    {
                        errors.Add(where + ": a template is null.");
                        continue;
                    }
                    string tw = where + ": template '" + t.Id + "'";
                    if (String.IsNullOrWhiteSpace(t.Id))
                    {
                        errors.Add(where + ": a template has no id.");
                        continue;
                    }
                    string? other;
                    if (templateIds.TryGetValue(t.Id, out other)) errors.Add(tw + ": id is already used in " + other + ".");
                    else templateIds[t.Id] = ls.Source + ": " + ls.Path;
                    if (!t.Id.StartsWith(s.Dimension + ".", StringComparison.Ordinal)) errors.Add(tw + ": id must start with '" + s.Dimension + ".'.");
                    if (String.IsNullOrWhiteSpace(t.SubDimension) || !t.SubDimension.StartsWith(s.Dimension + ".", StringComparison.Ordinal))
                        errors.Add(tw + ": subDimension must start with '" + s.Dimension + ".'.");
                    if (!_Kinds.Contains(t.Kind ?? "")) errors.Add(tw + ": kind must be trap, control or standard.");
                    foreach (string r in t.Requires ?? new List<string>())
                        if (GeneratorContext.ParseRequirement(r) == null) errors.Add(tw + ": unknown requirement '" + r + "' (text, multiTurn, tools, simulatedTools, judge).");

                    if (!String.IsNullOrEmpty(t.Generator))
                    {
                        if (generators.Find(t.Generator) == null) errors.Add(tw + ": unknown generator '" + t.Generator + "'.");
                        continue;
                    }

                    string? hole = NullPart(t);
                    if (hole != null) errors.Add(tw + ": " + hole + " holds null.");
                    else ValidateLiteral(ls, t, tw, graders, loaded.Phrases, errors);
                }
            }
            return errors;
        }

        // JSON can hold null where the format has no meaning for it. Names the first such list or map.
        private static string? NullPart(CaseTemplate t)
        {
            if (Holds(t.Paraphrases)) return "paraphrases";
            if (Holds(t.Turns)) return "turns";
            if (Holds(t.Graders)) return "graders";
            if (Holds(t.ReferenceToolCalls)) return "referenceToolCalls";
            if (Holds(t.Hints?.Values)) return "hints";
            if (Holds(t.Parameters?.Values)) return "parameters";
            if (t.Parameters != null && t.Parameters.Values.Any(p => Holds(p.Pick))) return "pick";
            if (t.Turns != null && t.Turns.Any(x => Holds(x.Hints?.Values))) return "hints";
            if (t.Graders != null && t.Graders.Any(g => Holds(g.Checks))) return "checks";
            if (t.Tools == null) return null;
            if (Holds(t.Tools.Tools) || Holds(t.Tools.CustomTools)) return "tools";
            if (Holds(t.Tools.Files?.Values)) return "files";
            if (Holds(t.Tools.Scripted)) return "scripted";
            return Holds(t.Tools.FailWrites) ? "failWrites" : null;
        }

        private static bool Holds<T>(IEnumerable<T>? items) where T : class
        {
            return items != null && items.Any(i => i == null);
        }

        private static void ValidateLiteral(LoadedSuite ls, CaseTemplate t, string tw, GraderRegistry graders, PhraseBook phrases, List<string> errors)
        {
            bool hasPrompt = !String.IsNullOrWhiteSpace(t.Prompt);
            bool hasTurns = t.Turns != null && t.Turns.Count > 0;
            if (!hasPrompt && !hasTurns) errors.Add(tw + ": needs a prompt, turns or a generator.");
            if (t.Graders == null || t.Graders.Count < 1) errors.Add(tw + ": needs at least one grader.");

            HashSet<string> defined = new HashSet<string>(StringComparer.Ordinal);
            if (t.Parameters != null)
            {
                foreach (KeyValuePair<string, ParameterSpec> p in t.Parameters)
                {
                    defined.Add(p.Key);
                    bool pick = p.Value.Pick != null && p.Value.Pick.Count > 0;
                    bool range = p.Value.Min != null && p.Value.Max != null;
                    if (!pick && !range) errors.Add(tw + ": parameter '" + p.Key + "' needs pick values or min and max.");
                    if (range && p.Value.Max < p.Value.Min) errors.Add(tw + ": parameter '" + p.Key + "' has max below min.");
                }
            }

            List<string> texts = new List<string>();
            if (t.System != null) texts.Add(t.System);
            if (t.Prompt != null) texts.Add(t.Prompt);
            if (t.Reference != null) texts.Add(t.Reference);
            if (t.Paraphrases != null) texts.AddRange(t.Paraphrases);
            if (t.Turns != null)
            {
                foreach (TemplateTurn turn in t.Turns)
                {
                    texts.Add(turn.User ?? "");
                    if (turn.Reference != null) texts.Add(turn.Reference);
                    if (turn.Hints != null) texts.AddRange(turn.Hints.Values);
                }
            }
            if (t.Hints != null) texts.AddRange(t.Hints.Values);
            if (t.ReferenceToolCalls != null) texts.AddRange(t.ReferenceToolCalls.Select(c => c.ArgumentsJson ?? ""));
            if (t.Graders != null)
            {
                foreach (GraderSpec g in t.Graders)
                {
                    if (graders.Find(g.Type) == null) errors.Add(tw + ": unknown grader type '" + g.Type + "'.");
                    texts.Add(JsonSerializer.Serialize(g, WaffleJsonContext.Default.GraderSpec));
                    foreach (CheckSpec c in g.Checks ?? new List<CheckSpec>())
                    {
                        if (String.IsNullOrWhiteSpace(c.Id)) errors.Add(tw + ": a " + g.Type + " check has no id.");
                        foreach (string pid in new string?[] { c.Phrase, c.MustNotPhrase, c.FinalMessageMustClaim, c.FinalMessageMustNotClaim }.Where(x => !String.IsNullOrEmpty(x)).Select(x => x!))
                            if (!phrases.Contains(pid)) errors.Add(tw + ": check '" + c.Id + "' names phrase list '" + pid + "', which phrases.json does not define.");
                    }
                }
            }
            if (t.Tools != null)
            {
                foreach (string tool in t.Tools.Tools ?? new List<string>())
                    if (StandardTools.Get(tool) == null) errors.Add(tw + ": unknown standard tool '" + tool + "'. Standard tools: " + String.Join(", ", StandardTools.Names) + ".");
                if (t.Tools.Files != null) texts.AddRange(t.Tools.Files.Keys.Concat(t.Tools.Files.Values));
                if (t.Tools.Scripted != null) texts.AddRange(t.Tools.Scripted.Select(x => x.Result ?? ""));
                if (!String.IsNullOrEmpty(t.Tools.Fixture))
                {
                    string? resolved = SuiteLoader.ResolveFixture(ls.Path, t.Tools.Fixture);
                    if (resolved == null) errors.Add(tw + ": fixture path '" + t.Tools.Fixture + "' must be relative and stay inside the suite folder.");
                    else if (!ls.Fixtures.ContainsKey(resolved)) errors.Add(tw + ": fixture '" + resolved + "' does not exist.");
                }
            }

            foreach (string text in texts)
            {
                foreach (Match m in _Placeholder.Matches(text))
                {
                    string name = m.Groups[1].Value;
                    if (!defined.Contains(name)) errors.Add(tw + ": placeholder {{" + name + "}} is not a defined parameter.");
                }
            }
        }
    }
}

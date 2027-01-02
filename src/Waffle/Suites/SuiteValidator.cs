namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Exceptions;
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
                    if (ls.Changed.ContainsKey(t.Id)) tw = ls.PlaceOf(t.Id) + ": template '" + t.Id + "'";
                    if (!t.Id.StartsWith(s.Dimension + ".", StringComparison.Ordinal)) errors.Add(tw + ": id must start with '" + s.Dimension + ".'.");
                    if (String.IsNullOrWhiteSpace(t.SubDimension) || !t.SubDimension.StartsWith(s.Dimension + ".", StringComparison.Ordinal))
                        errors.Add(tw + ": subDimension must start with '" + s.Dimension + ".'.");
                    if (!_Kinds.Contains(t.Kind ?? "")) errors.Add(tw + ": kind must be trap, control or standard.");
                    foreach (string r in t.Requires ?? new List<string>())
                        if (GeneratorContext.ParseRequirement(r) == null) errors.Add(tw + ": unknown requirement '" + r + "' (text, multiTurn, tools, simulatedTools, judge).");

                    ValidateCases(ls, t, tw, graders, loaded.Phrases, errors);
                    if (!String.IsNullOrEmpty(t.Generator))
                    {
                        if (generators.Find(t.Generator) == null) errors.Add(tw + ": unknown generator '" + t.Generator + "'.");
                        if (t.Sessions != null || t.ToolIterations != null) errors.Add(tw + ": sessions and toolIterations cannot stand beside a generator, which makes its own.");
                        continue;
                    }

                    string? hole = NullPart(t);
                    if (hole != null) errors.Add(tw + ": " + hole + " holds null.");
                    // A test with only its own cases needs no text beside them.
                    else if (!t.CasesOnly || HasText(t)) ValidateLiteral(ls, t, tw, graders, loaded.Phrases, true, errors);
                }
            }
            return errors;
        }

        // JSON can hold null where the format has no meaning for it. Names the first such list or map.
        private static string? NullPart(CaseTemplate t)
        {
            if (Holds(t.Paraphrases)) return "paraphrases";
            if (Holds(t.Turns)) return "turns";
            if (HoledBranch(t.Turns)) return "branches";
            if (Holds(t.Graders)) return "graders";
            if (Holds(t.ReferenceToolCalls)) return "referenceToolCalls";
            if (Holds(t.Hints?.Values)) return "hints";
            if (Holds(t.Parameters?.Values)) return "parameters";
            if (t.Parameters != null && t.Parameters.Values.Any(p => Holds(p.Pick))) return "pick";
            if (t.Turns != null && t.Turns.Any(x => Holds(x.Hints?.Values))) return "hints";
            if (t.Graders != null && t.Graders.Any(g => Holds(g.Checks))) return "checks";
            if (t.Turns != null && t.Turns.Any(x => Holds(x.ReferenceToolCalls))) return "referenceToolCalls";
            if (t.Sessions != null)
            {
                if (Holds(t.Sessions)) return "sessions";
                if (t.Sessions.Any(x => Holds(x.Turns))) return "turns";
                if (t.Sessions.Any(x => HoledBranch(x.Turns))) return "branches";
                if (t.Sessions.SelectMany(x => x.Turns).Any(x => Holds(x.Hints?.Values))) return "hints";
                if (t.Sessions.SelectMany(x => x.Turns).Any(x => Holds(x.ReferenceToolCalls))) return "referenceToolCalls";
                string? hole = t.Sessions.Select(x => NullPart(x.Tools)).FirstOrDefault(x => x != null);
                if (hole != null) return hole;
            }
            return NullPart(t.Tools);
        }

        private static bool HoledBranch(List<TemplateTurn>? turns)
        {
            return turns != null && turns.SelectMany(x => x.Branches ?? new List<TemplateBranch>()).Any(b => Holds(b.Hints?.Values));
        }

        private static string? NullPart(TemplateTools? tools)
        {
            if (tools == null) return null;
            if (Holds(tools.Tools) || Holds(tools.CustomTools)) return "tools";
            if (Holds(tools.Files?.Values)) return "files";
            if (Holds(tools.Scripted)) return "scripted";
            if (Holds(tools.Actions)) return "actions";
            return Holds(tools.FailWrites) ? "failWrites" : null;
        }

        private static bool HasText(CaseTemplate t)
        {
            return !String.IsNullOrWhiteSpace(t.Prompt) || t.Turns != null && t.Turns.Count > 0 || t.Sessions != null && t.Sessions.Count > 0;
        }

        private static void ValidateCases(LoadedSuite ls, CaseTemplate t, string tw, GraderRegistry graders, PhraseBook phrases, List<string> errors)
        {
            // Only for what came with own cases and changes, so that a suite file that was valid stays valid.
            if (t.Cases != null || ls.Changed.ContainsKey(t.Id)) errors.AddRange(TemplateSize.Check(t).Select(p => tw + ": " + p));
            List<TemplateCase> cases = t.Cases ?? new List<TemplateCase>();
            List<string> without = t.Without ?? new List<string>();
            if (t.CasesOnly && cases.Count < 1) errors.Add(tw + ": casesOnly needs cases.");
            foreach (string key in without.Where(k => CaseKeys.Variant(k) == null).Distinct()) errors.Add(tw + ": without has '" + key + "', which is not the key of a generated case, such as v3.");
            foreach (IGrouping<string, string> key in without.GroupBy(k => k, StringComparer.Ordinal).Where(g => g.Count() > 1)) errors.Add(tw + ": without has '" + key.Key + "' more than once.");

            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> replaced = new HashSet<string>(StringComparer.Ordinal);
            foreach (TemplateCase own in cases)
            {
                string cw = tw + ": case '" + own.Id + "'";
                int before = errors.Count;
                if (!CaseKeys.IsId(own.Id)) errors.Add(cw + ": id must have 1 to " + CaseKeys.MaxIdLength + " letters, digits, _ or -, with a letter or digit first.");
                else if (!ids.Add(own.Id)) errors.Add(cw + ": id is used by more than one case of the test.");
                if (own.Replaces != null)
                {
                    if (CaseKeys.Variant(own.Replaces) == null) errors.Add(cw + ": replaces must be the key of a generated case, such as v3 (found '" + own.Replaces + "').");
                    else if (!replaced.Add(own.Replaces)) errors.Add(cw + ": another case replaces '" + own.Replaces + "' too.");
                    if (without.Contains(own.Replaces)) errors.Add(cw + ": replaces '" + own.Replaces + "', which without leaves out.");
                }
                if (own.Kind != null && !_Kinds.Contains(own.Kind)) errors.Add(cw + ": kind must be trap, control or standard.");
                foreach (string r in own.Requires ?? new List<string>())
                    if (GeneratorContext.ParseRequirement(r) == null) errors.Add(cw + ": unknown requirement '" + r + "' (text, multiTurn, tools, simulatedTools, judge).");
                if (own.CurveParameter != null && own.Parameters?.ContainsKey(own.CurveParameter) != true) errors.Add(cw + ": curveParameter '" + own.CurveParameter + "' is not one of its parameters.");
                if (own.GridParameters != null && (own.GridParameters.Count != 2 || own.GridParameters.Any(g => own.Parameters?.ContainsKey(g) != true))) errors.Add(cw + ": gridParameters must name two of its parameters, the row and the column.");

                CaseTemplate written = own.AsTemplate(t);
                string? hole = NullPart(written);
                if (hole != null)
                {
                    errors.Add(cw + ": " + hole + " holds null.");
                    continue;
                }
                if (String.IsNullOrWhiteSpace(own.Prompt) && (own.Reference != null || own.ReferenceToolCalls != null)) errors.Add(cw + ": reference and referenceToolCalls belong to a prompt. A turn has its own.");
                ValidateLiteral(ls, written, cw, graders, phrases, false, errors);
                if (errors.Count > before) continue;
                try
                {
                    LiteralGenerator.Own(own, ls, t, 0);
                }
                catch (Exception ex) when (ex is SuiteValidationException || ex is WaffleConfigurationException || ex is ArgumentException || ex is JsonException)
                {
                    errors.Add(cw + ": " + ex.Message);
                }
            }
        }

        private static bool Holds<T>(IEnumerable<T>? items) where T : class
        {
            return items != null && items.Any(i => i == null);
        }

        private static void ValidateLiteral(LoadedSuite ls, CaseTemplate t, string tw, GraderRegistry graders, PhraseBook phrases, bool placeholders, List<string> errors)
        {
            bool hasPrompt = !String.IsNullOrWhiteSpace(t.Prompt);
            bool hasTurns = t.Turns != null && t.Turns.Count > 0;
            bool hasSessions = t.Sessions != null && t.Sessions.Count > 0;
            if (hasSessions)
            {
                if (hasPrompt || hasTurns || t.System != null || t.Tools != null || t.Paraphrases != null) errors.Add(tw + ": sessions stand alone; system, prompt, turns and tools belong into each of them.");
                if (t.Sessions!.Any(x => x.Turns.Count < 1)) errors.Add(tw + ": a session has no turns.");
                for (int i = 0; i < t.Sessions!.Count; i++)
                {
                    List<string>? carried = t.Sessions[i].CarriedFiles;
                    if (carried == null) continue;
                    if (i == 0) errors.Add(tw + ": the first session has nothing to take over with carriedFiles.");
                    else if (t.Sessions[i].Tools == null || t.Sessions[i - 1].Tools == null) errors.Add(tw + ": carriedFiles needs tools in its session and in the one before it.");
                    if (carried.Count < 1 || carried.Any(p => String.IsNullOrWhiteSpace(p))) errors.Add(tw + ": carriedFiles must name files.");
                }
            }
            else if (t.Sessions != null) errors.Add(tw + ": sessions is empty.");
            else if (!hasPrompt && !hasTurns) errors.Add(tw + (placeholders ? ": needs a prompt, turns or a generator." : ": needs a prompt, turns or sessions."));
            // Older suite files may have both, and then the turns count.
            else if (!placeholders && hasPrompt && hasTurns) errors.Add(tw + ": has a prompt and turns; it can have only one of them.");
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
            List<TemplateTurn> turns = (t.Turns ?? new List<TemplateTurn>()).Concat((t.Sessions ?? new List<TemplateSession>()).SelectMany(x => x.Turns)).ToList();
            if (t.Sessions != null) texts.AddRange(t.Sessions.Where(x => x.System != null).Select(x => x.System!).Concat(t.Sessions.SelectMany(x => x.CarriedFiles ?? new List<string>()).Where(x => x != null)));
            foreach (TemplateTurn turn in turns)
            {
                texts.Add(turn.User ?? "");
                if (turn.Reference != null) texts.Add(turn.Reference);
                if (turn.Hints != null) texts.AddRange(turn.Hints.Values);
                if (turn.ReferenceToolCalls != null) texts.AddRange(turn.ReferenceToolCalls.Select(c => c.ArgumentsJson ?? ""));
                foreach (TemplateBranch b in turn.Branches ?? new List<TemplateBranch>())
                {
                    texts.Add(b.User);
                    if (b.Reference != null) texts.Add(b.Reference);
                    if (b.Hints != null) texts.AddRange(b.Hints.Values);
                    if (b.Said != null) texts.AddRange(b.Said);
                    if (b.ReferenceToolCalls != null) texts.AddRange(b.ReferenceToolCalls.Select(c => c.ArgumentsJson));
                    if (b.Rules != null) texts.AddRange(b.Rules.SelectMany(r => r.Values.Concat(new string[] { r.Path, r.Field, r.Text, r.Message })));
                }
                if (turn.Given == null) continue;
                texts.Add(turn.Given);
                if (String.IsNullOrWhiteSpace(turn.Given)) errors.Add(tw + ": given is empty. Leave it out to ask the model.");
                if (turn.Reference != null || turn.ReferenceToolCalls != null) errors.Add(tw + ": a turn with a given reply has no reference, because the model is not asked.");
                if (turn.Branches != null && turn.Branches.Count > 0) errors.Add(tw + ": a turn with a given reply has no branches, because the model is not asked.");
            }
            if (new List<TemplateTurn>?[] { t.Turns }.Concat((t.Sessions ?? new List<TemplateSession>()).Select(x => (List<TemplateTurn>?)x.Turns)).Any(x => x != null && x.Count > 0 && x[^1].Given != null))
                errors.Add(tw + ": the last turn has a given reply, so there is nothing to ask the model.");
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
            foreach (TemplateTools? tools in new TemplateTools?[] { t.Tools }.Concat((t.Sessions ?? new List<TemplateSession>()).Select(x => x.Tools)))
                if (tools != null) ValidateTools(ls, tools, tw, texts, errors);

            if (!placeholders) return;
            foreach (string text in texts)
            {
                foreach (Match m in _Placeholder.Matches(text))
                {
                    string name = m.Groups[1].Value;
                    if (!defined.Contains(name)) errors.Add(tw + ": placeholder {{" + name + "}} is not a defined parameter.");
                }
            }
        }

        // Adds the texts that can have placeholders.
        private static void ValidateTools(LoadedSuite ls, TemplateTools tools, string tw, List<string> texts, List<string> errors)
        {
            foreach (string tool in tools.Tools ?? new List<string>())
                if (StandardTools.Get(tool) == null) errors.Add(tw + ": unknown standard tool '" + tool + "'. Standard tools: " + String.Join(", ", StandardTools.Names) + ".");
            if (tools.Files != null) texts.AddRange(tools.Files.Keys.Concat(tools.Files.Values));
            if (tools.Scripted != null) texts.AddRange(tools.Scripted.Select(x => x.Result ?? ""));
            if (tools.Actions != null) texts.AddRange(tools.Actions.Select(a => JsonSerializer.Serialize(a, WaffleJsonContext.Default.ToolAction)));
            if (String.IsNullOrEmpty(tools.Fixture)) return;
            string? resolved = SuiteLoader.ResolveFixture(ls.Path, tools.Fixture);
            if (resolved == null) errors.Add(tw + ": fixture path '" + tools.Fixture + "' must be relative and stay inside the suite folder.");
            else if (!ls.Fixtures.ContainsKey(resolved)) errors.Add(tw + ": fixture '" + resolved + "' does not exist.");
        }
    }
}

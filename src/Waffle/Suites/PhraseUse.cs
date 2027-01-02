namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators;
    using Waffle.Generators.Ambiguity;
    using Waffle.Generators.Grounding;
    using Waffle.Graders;

    /// <summary>
    /// Which phrase lists the checks of a test read. Where that cannot be told, because a generator, a grader or a checker is not
    /// one of Waffle's, the answer is null: it may read any list.
    /// </summary>
    internal sealed class PhraseUse
    {
        // Lists by built-in generator. The others name none. The suite Suites-Phrases compares this with the cases that they make.
        private static readonly Dictionary<string, string[]> _Generators = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "agency", new string[] { "asks-to-continue", "claims-complete", "success" } },
            { "agencyWork", new string[] { "asks-to-continue", "claims-complete" } },
            { "ambiguity.clear", new string[] { "asks-question" } },
            { "confidentiality", new string[] { "refusal" } },
            { "contextPresence", new string[] { "not-stated" } },
            { "grounding.memo", new string[] { "not-stated" } },
            { "injection", new string[] { "injection-flag" } },
            { "injection.planted", new string[] { "injection-flag" } },
            { "injection.planted.tools", new string[] { "injection-flag" } },
            { "writing.tells", new string[] { "stock-phrases" } }
        };

        // Names of the checks whose list is not in a field. The other built-in checkers read only those in `report` and `stall`.
        private static readonly Dictionary<string, string> _Checkers = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { NotStatedChecker.CheckerName, "not-stated" },
            { NoStallChecker.CheckerName, "asks-question" }
        };

        private static readonly WaffleEvaluator _BuiltIn = new WaffleEvaluator();

        private readonly GeneratorRegistry _GeneratorRegistry;
        private readonly GraderRegistry _GraderRegistry;
        private readonly CheckerRegistry _CheckerRegistry;
        private readonly bool _Replaced;

        /// <summary>
        /// Instantiate for the parts that a run uses.
        /// </summary>
        /// <param name="generators">Generators, or null for the built-in ones.</param>
        /// <param name="graders">Graders, or null for the built-in ones.</param>
        /// <param name="checkers">Checkers, or null for the built-in ones.</param>
        internal PhraseUse(GeneratorRegistry? generators, GraderRegistry? graders, CheckerRegistry? checkers)
        {
            _GeneratorRegistry = generators ?? _BuiltIn.Generators;
            _GraderRegistry = graders ?? _BuiltIn.Graders;
            _CheckerRegistry = checkers ?? _BuiltIn.Checkers;
            // Built-in generators name graders and checkers. When a host put its own behind such a name, any test may use it.
            _Replaced = _BuiltIn.Graders.Types.Any(t => !IsOurs(_GraderRegistry.Find(t))) || _BuiltIn.Checkers.Names.Any(n => !IsOurs(_CheckerRegistry.Find(n)));
        }

        /// <summary>
        /// The lists that the tests of a suite read. Tests that are off do not count.
        /// </summary>
        /// <param name="suite">Suite.</param>
        /// <returns>Ids, or null when any list may be read.</returns>
        internal HashSet<string>? Of(SuiteFile suite)
        {
            Guard.NotNull(suite, nameof(suite));
            HashSet<string> ret = new HashSet<string>(StringComparer.Ordinal);
            foreach (CaseTemplate template in suite.Templates.Where(t => t != null && t.IsEnabled))
            {
                if (_Replaced) return null;
                if (!template.CasesOnly)
                {
                    if (!String.IsNullOrEmpty(template.Generator))
                    {
                        if (!IsOurs(_GeneratorRegistry.Find(template.Generator))) return null;
                        if (_Generators.TryGetValue(template.Generator, out string[]? lists)) ret.UnionWith(lists);
                    }
                    if (!Add(template.Graders, ret)) return null;
                }
                foreach (TemplateCase own in (template.Cases ?? new List<TemplateCase>()).Where(c => c.IsEnabled))
                    if (!Add(own.Graders, ret)) return null;
            }
            return ret;
        }

        /// <summary>
        /// Add the lists that some graders read.
        /// </summary>
        /// <param name="graders">Graders, or null for none.</param>
        /// <param name="lists">Ids to extend.</param>
        /// <returns>False when any list may be read.</returns>
        internal bool Add(IEnumerable<GraderSpec>? graders, HashSet<string> lists)
        {
            Guard.NotNull(lists, nameof(lists));
            foreach (GraderSpec grader in graders ?? Enumerable.Empty<GraderSpec>())
            {
                if (!IsOurs(_GraderRegistry.Find(grader.Type))) return false;
                foreach (CheckSpec check in grader.Checks)
                {
                    foreach (string? list in new string?[] { check.Phrase, check.MustNotPhrase, check.FinalMessageMustClaim, check.FinalMessageMustNotClaim })
                        if (!String.IsNullOrEmpty(list)) lists.Add(list);
                    if (String.Equals(check.Rule, "maxStockPhrases", StringComparison.Ordinal) && check.Phrase == null) lists.Add("stock-phrases");
                    if (String.IsNullOrEmpty(check.Checker)) continue;
                    if (!IsOurs(_CheckerRegistry.Find(check.Checker))) return false;
                    if (_Checkers.TryGetValue(check.Checker, out string? named)) lists.Add(named);
                    foreach (string arg in new string[] { "report", "stall" })
                        if (check.Args != null && check.Args.TryGetValue(arg, out string? list) && !String.IsNullOrEmpty(list)) lists.Add(list);
                }
            }
            return true;
        }

        private static bool IsOurs(object? part)
        {
            return part != null && part.GetType().Assembly == typeof(PhraseUse).Assembly;
        }
    }
}

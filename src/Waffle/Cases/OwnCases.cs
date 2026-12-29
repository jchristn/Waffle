namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators;
    using Waffle.Suites;

    /// <summary>
    /// The own cases of a template: which stand beside the generated ones, which take their places, and which generated ones are
    /// left out. Not thread safe.
    /// </summary>
    internal sealed class OwnCases
    {
        private readonly LoadedSuite _Suite;
        private readonly CaseTemplate _Template;
        private readonly List<TemplateCase> _All;
        private readonly Dictionary<string, TemplateCase> _Replacing = new Dictionary<string, TemplateCase>(StringComparer.Ordinal);
        private readonly HashSet<string> _Without;

        internal bool CasesOnly
        {
            get { return _Template.CasesOnly; }
        }

        /// <summary>
        /// Own cases that take the place of a generated one, in the order of their variants.
        /// </summary>
        internal IReadOnlyList<TemplateCase> Replacing { get; }

        /// <summary>
        /// Own cases beside the generated ones, in their order.
        /// </summary>
        internal IReadOnlyList<TemplateCase> Added { get; }

        internal OwnCases(LoadedSuite suite, CaseTemplate template)
        {
            _Suite = Guard.NotNull(suite, nameof(suite));
            _Template = Guard.NotNull(template, nameof(template));
            _All = template.Cases ?? new List<TemplateCase>();
            _Without = new HashSet<string>(template.Without ?? new List<string>(), StringComparer.Ordinal);
            Added = _All.Where(c => c.Replaces == null).ToList();
            Replacing = _All.Where(c => c.Replaces != null).OrderBy(c => CaseKeys.Variant(c.Replaces) ?? 0).ToList();
            foreach (TemplateCase c in Replacing) _Replacing[c.Replaces!] = c;
        }

        internal CaseInstance Build(TemplateCase own)
        {
            return LiteralGenerator.Own(own, _Suite, _Template, _All.IndexOf(own));
        }

        /// <summary>
        /// The own case in the place of a generated one, or null.
        /// </summary>
        internal TemplateCase? At(string key)
        {
            return _Replacing.GetValueOrDefault(key);
        }

        internal bool IsLeftOut(string key)
        {
            return _Without.Contains(key);
        }

        /// <summary>
        /// Own cases that run whatever the generator makes, each entry one place in the order of the cases. Without generated cases
        /// these are also the ones that replace some, with those of a variant together.
        /// </summary>
        internal List<List<CaseInstance>> Standing()
        {
            List<List<CaseInstance>> ret = Added.Where(c => c.IsEnabled).Select(c => new List<CaseInstance> { Build(c) }).ToList();
            if (CasesOnly) ret.AddRange(Replacing.Where(c => c.IsEnabled).GroupBy(c => CaseKeys.Variant(c.Replaces)).Select(g => g.Select(Build).ToList()));
            return ret;
        }

        /// <summary>
        /// The cases of a variant with the own ones in the places that they take. One that replaces a case which the generator does
        /// not make with this seed comes last.
        /// </summary>
        internal VariantCases Overlay(int variant, List<CaseInstance> generated)
        {
            if (_Replacing.Count < 1 && _Without.Count < 1) return new VariantCases(generated, false);
            List<CaseInstance> ret = new List<CaseInstance>();
            HashSet<string> placed = new HashSet<string>(StringComparer.Ordinal);
            foreach (CaseInstance c in generated)
            {
                string key = CaseKeys.Of(_Template.Id, c.CaseId) ?? c.CaseId;
                TemplateCase? own = At(key);
                if (own != null)
                {
                    placed.Add(key);
                    if (own.IsEnabled) ret.Add(Build(own));
                }
                else if (!IsLeftOut(key)) ret.Add(c);
            }
            ret.AddRange(Replacing.Where(c => c.IsEnabled && !placed.Contains(c.Replaces!) && CaseKeys.Variant(c.Replaces) == variant).Select(Build));
            return new VariantCases(ret, generated.Count > 0 && ret.Count < 1);
        }
    }
}

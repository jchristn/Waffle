namespace Waffle.Generators.Context.Records
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Text;
    using Waffle.Hashing;
    using Waffle.Suites;

    /// <summary>
    /// Additional cases in much longer notes. The option longLengths lists lengths in tokens, which the first variants go through twice.
    /// A length that is above the largest context of the run brings no case. An additional case has random numbers of its own, so
    /// the other cases of a template are the same with and without them, and it does not count towards the number of cases that a
    /// run wants.
    /// </summary>
    internal static class LongForms
    {
        internal const int Shortest = 32769;
        internal const int Longest = 256000;
        private const string _Option = "longLengths";
        private const int _Rounds = 2;
        // Left free for the question and for a count of tokens that is a little higher than the estimate.
        private const int _Free = 1000;
        // A text of a test has at most TemplateSize.MaxTextCharacters characters, four for each token, so that every case can be copied and stored.
        private const int _MostTokens = TemplateSize.MaxTextCharacters / 4 - _Free;

        internal static List<CaseInstance> Add(GeneratorContext context, CaseInstance first, Func<SeededRandom, int, string, CaseInstance> make)
        {
            ArgumentNullException.ThrowIfNull(context);
            Guard.NotNull(first, nameof(first));
            Guard.NotNull(make, nameof(make));
            List<CaseInstance> ret = new List<CaseInstance> { first };
            List<int> lengths = context.GetIntList(_Option, new List<int>());
            if (lengths.Any(l => l < Shortest || l > Longest)) throw new SuiteValidationException("Template '" + context.Template.Id + "' option 'longLengths' must list lengths from " + CaseKit.I(Shortest) + " to " + CaseKit.I(Longest) + " tokens.");
            if (context.Variant >= lengths.Count * _Rounds) return ret;
            int length = lengths[context.Variant % lengths.Count];
            if (length > context.MaxContextTokens) return ret;
            CaseInstance c = make(SeededRandom.From(context.Seed, context.Template.Id, "long", CaseKit.I(length), CaseKit.I(context.Variant)), Math.Min(length - _Free, _MostTokens), "l" + CaseKit.I(length));
            c.IsExtra = true;
            ret.Add(c);
            return ret;
        }

        // Gives a case its own id when it is an additional one.
        internal static void Name(GeneratorContext context, CaseInstance c, string? key)
        {
            ArgumentNullException.ThrowIfNull(context);
            Guard.NotNull(c, nameof(c));
            if (key != null) c.CaseId = context.NewCase(key).CaseId;
        }
    }
}

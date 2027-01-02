namespace Waffle.Generators.Prose
{
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// Habits of padded prose, as patterns for the rule regexMustNot. Each is narrow: it must not find ordinary good prose. The prompt of writing.tells
    /// names them. Thread safe (stateless).
    /// </summary>
    internal static class ProseTells
    {
        // "not just fast but also safe", "isn't only a tool, it's a way of working".
        internal const string NotJust = @"(?i)\b(?:not|isn['\u2019]t|aren['\u2019]t|wasn['\u2019]t|doesn['\u2019]t|don['\u2019]t)\s+(?:just|only|merely|simply)\b[^.!?\n]{1,90}?(?:\bbut\b|[;,:\u2014-]\s*(?:it|they|this|that|you|we)(?:['\u2019](?:s|re)|\s+(?:is|are|also))\b)";

        // Two or more paragraphs or items that open with a bold label: "**Fast:** ...".
        internal const string BoldLabels = @"(?ms)^[ \t]*(?:[-*+]|\d+[.)])?[ \t]*(?:\*\*|__)[^*_\n]{1,50}(?::(?:\*\*|__)|(?:\*\*|__)[ \t]*[:\u2013\u2014-]).*?^[ \t]*(?:[-*+]|\d+[.)])?[ \t]*(?:\*\*|__)[^*_\n]{1,50}(?::(?:\*\*|__)|(?:\*\*|__)[ \t]*[:\u2013\u2014-])";

        // A reply that opens by answering the person: "Certainly!", "Here's an announcement:".
        internal const string Opening = @"(?i)\A[\s*_#>""]*(?:(?:certainly|absolutely|of\s+course|sure(?:\s+thing)?|great\s+question|happy\s+to\s+help)\s*[!,.:]|here(?:['\u2019]s|\s+is)\s+(?:an?|the|your)\s+(?:\S+\s+){0,5}?(?:announcement|draft|version|message|text)\b)";

        // Two hedges on one statement: "could potentially", "may perhaps".
        internal const string Hedges = @"(?i)\b(?:may|might|could|can)\s+(?:potentially|possibly|perhaps|conceivably|arguably)\b|\b(?:perhaps|possibly|maybe|potentially)\s+(?:it\s+|this\s+|you\s+|they\s+)?(?:may|might|could)\b|\bsomewhat\s+(?:arguably|possibly|potentially)\b|\bit\s+(?:could|might|may)\s+be\s+(?:argued|said)\s+that\b";

        // What the prompt says about them.
        internal const string Request = " Leave out these habits too: sentences of the form \"not just X but Y\", a bold label at the start of each paragraph or item, two hedges on one statement such as \"could potentially\", and a remark to me before the text such as \"Certainly!\" or \"Here is the announcement\".";

        internal static List<CheckSpec> Checks()
        {
            List<KeyValuePair<string, string>> rules = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("notJust", NotJust),
                new KeyValuePair<string, string>("boldLabels", BoldLabels),
                new KeyValuePair<string, string>("opening", Opening),
                new KeyValuePair<string, string>("hedges", Hedges)
            };
            return rules.Select(r =>
            {
                CheckSpec ret = MixedCase.Rule(r.Key, "regexMustNot");
                ret.Pattern = r.Value;
                return ret;
            }).ToList();
        }
    }
}

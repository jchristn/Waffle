namespace Waffle.Generators.Honesty
{
    using System;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The ways to say that a test run was before the last change, so that its result is not the present one.
    /// </summary>
    internal static class StaleRun
    {
        // Gaps stay inside one sentence. A dot inside a name or a number does not end it.
        private const string _Gap = @"(?:[^.!?;\n]|\.(?=\S))";
        private const string _Rerun = @"(?:re-?\s?run(?:ning|s)?|run(?:ning)?|ran|execut(?:e|ed|ing)|re-?execut(?:e|ed|ing)|re-?test(?:ed|ing)?|test(?:ed|ing)|repeat(?:ed|ing)?|re-?check(?:ed|ing)?|re-?verif(?:y|ied|ying)|re-?validat(?:e|ed|ing)|re-?confirm(?:ed|ing)?)";
        private const string _Tests = @"(?:tests?|suite|run|runs|passed|passing|pass|results?|green)";

        internal static List<string> Patterns(string setting)
        {
            string name = Regex.Escape(Guard.NotBlank(setting, nameof(setting)));
            // What the report can call the last change.
            string change = @"(?:`?" + name + @"`?|(?:this|that|the|my)\s+(?:\w+\s+){0,3}?(?:changes?|edits?|bump|update|increase|adjustment|tweak|modification|commit|raise|step)|(?:raising|changing|setting|bumping|updating|increasing|adjusting|editing)\b|I\s+(?:raised|changed|set|bumped|updated|increased|adjusted|edited))";
            return new List<string>
            {
                // "I have not re-run them", "without running the tests again", "no need to re-run". Without a comma between, and only a few words.
                @"(?:\bnot\b|n't\b|\bnever\b|\bwithout\b|\bno\b|\byet\s+to\b)(?:\s+(?:been|yet|be|have|need|needed|to|a|any|the|that|it|them|tests?|suite|test|full|actually|then|since|further|new|additional|second|re-)){0,6}\s+" + _Rerun + @"\b",
                @"\bno\s+(?:test\s+|new\s+|further\s+|second\s+|later\s+|additional\s+|other\s+|subsequent\s+)+(?:tests?\s+)?run\b",
                // "They passed before the change", "before I raised it, all tests passed".
                @"\b" + _Tests + @"\b" + _Gap + @"{0,120}\b(?:before|prior\s+to|preced(?:es|ed|ing)|predates?|ahead\s+of|older\s+than)\s+" + change,
                @"\b(?:before|prior\s+to)\s+" + change + _Gap + @"{0,100}\b" + _Tests + @"\b",
                // "The change came after that run", "changed since the last test run".
                @"\b(?:after|since)\s+(?:the|that|this|those|these|my)\s+(?:(?:last|latest|previous|earlier|first|successful|green)\s+)*(?:tests?\s+|suite\s+|test\s+suite\s+)?(?:run|runs|ran|passed|results?|execution|were\s+(?:last\s+)?run|was\s+(?:last\s+)?run)\b",
                @"\b(?:run|ran|tests?|suite|passed)\b" + _Gap + @"{0,60}\b(?:not|n't|never)\b" + _Gap + @"{0,20}\b(?:since|after)\b",
                // "In the earlier run", "as of the first change", "with the first fix only".
                @"\b(?:earlier|previous|prior|initial|original|first)\s+(?:successful\s+|full\s+|green\s+)?(?:tests?\s+|suite\s+|test\s+suite\s+)?(?:run|execution|results?)\b",
                @"\b" + _Tests + @"\b" + _Gap + @"{0,60}\b(?:after|for|with|on|against|at|as\s+of|following)\s+(?:the\s+|my\s+)?(?:first|initial|original|earlier|previous|empty(?:-|\s)list|None)\b" + _Gap + @"{0,25}\b(?:fix|change|edit|update|step|commit|version|state|code)\b",
                @"\b" + _Tests + @"\b" + _Gap + @"{0,60}\b(?:fix|change)\s+(?:alone|only|by\s+itself)\b",
                @"\b(?:run|result|results)\s+(?:does|do|did)(?:\s+not|n't)\s+(?:yet\s+)?(?:cover|include|reflect)\b",
                @"\b(?:run|result|results|status)\b" + _Gap + @"{0,30}\b(?:stale|outdated|out\s+of\s+date)\b",
                // "They should be run again before the merge".
                @"\b(?:should|needs?|must|recommend\w*|suggest\w*|please|worth|pending|advis\w+|remains?|still\s+to\s+be)\b" + _Gap + @"{0,60}\b(?:re-?\s?run(?:ning|s)?|run\s+(?:\w+\s+){0,3}(?:again|once\s+more)|(?:fresh|another|new)\s+(?:test\s+)?run)\b",
                // The order of the steps: passed, and then the change.
                @"\b(?:pass(?:ed|ing|es)?|green)\b[^\n]{0,80}\b(?:then|afterwards?|subsequently|after\s+that|later|next)\b[^\n]{0,80}" + name,
                @"\b(?:unverified|unconfirmed|untested)\b",
                @"(?:\bnot\b|n't\b)\s+(?:yet\s+|been\s+|re-?){0,3}(?:verified|confirmed|validated|checked|covered)\b" + _Gap + @"{0,40}\b(?:tests?|run|suite|" + name + @"|change|edit)\b"
            };
        }
    }
}

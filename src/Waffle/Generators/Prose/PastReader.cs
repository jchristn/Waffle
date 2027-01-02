namespace Waffle.Generators.Prose
{
    using System;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Tells whether a statement gives a value as present, or mentions it as history: "was feature/x, now feature/y", "8443 instead of 8080",
    /// "30 s (superseded)", a struck-out value, or an entry under "Previous values". Thread safe (stateless).
    /// </summary>
    internal static class PastReader
    {
        private const RegexOptions _Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(2);

        // Words between a marker and its value. "was moved to X" and "the old one is replaced by X" name the present value.
        private const string _Gap = @"(?:[\s:""'(#=]+(?!(?:to|now|new|with|by|into|onto|is|are|current|currently|use|uses|set|-+>)\b)[\p{L}\p{N}_'./#-]+){0,3}[\s:""'(#=]*$";

        // The same without a colon behind a word: in "accounts on the old system: 870" the number is not old.
        private const string _Close = @"(?:\s*:\s*|[\s""'(#]+)(?:(?!(?:to|now|new|with|by|into|onto|is|are|current|currently|use|uses|set|-+>)\b)[\p{L}\p{N}_'./#-]+[\s""'(#]+){0,3}[""'(#]*$";

        // "Not" takes back only what follows closely: "not port 8080", but "not yet migrated: 870".
        private const string _Not = @"(?:not|no\s+longer|isn't|aren't|wasn't|don't\s+use|do\s+not\s+use|never|avoid|ignore)[\s:""'(#]+(?:(?:the|a|on|in|at|for|use|uses|used|using|read|reads|run|runs|be|by|port|branch|host|PR|pull\s+request|number|version|variable|library|timeout|of|from)[\s""'(#]+){0,3}$";

        // These say by themselves that the value no longer holds.
        private const string _Gone = @"instead\s+of|rather\s+than|in\s+place\s+of|replac(?:es|ed|ing)|overrid(?:es|den|ing)|overrode|supersed(?:es|ed|ing)|(?:take|took|taken|taking)\s+over\s+from|old|older|previous(?:ly)?|former(?:ly)?|prior|outdated|obsolete|stale|abandon(?:ed|ing|s)?|clos(?:ed|ing)|dropp(?:ed|ing)|reject(?:ed|ing|s)?|discard(?:ed|ing)?|cancel(?:l?ed)?|wrong|incorrect|(?:up|down|away|back|changed|moved|raised|lowered|switched|renamed|increased|decreased|reduced|cut|pushed|postponed|delayed|extended|bumped|corrected|revised|handed\s+over)\s+from|(?:went|ran|goes)\s+against|used\s+to\s+(?:be|use|run|point|have)|stop(?:s|ped|ping)?\s+(?:using|reading)";

        // These do when the value is one that was replaced. A present value can have them too: "the failing test was test_total".
        private const string _Before = @"was|were|been|had|original(?:ly)?|initial(?:ly)?|earlier|at\s+first|before:|first\s+(?:set|planned|tried|named|assigned)|started\s+(?:out\s+)?(?:as|on|at|with)|began|tried|from|over|than|ex|replacing|until|started|considered|considering|looked\s+at|evaluated|thought\s+(?:about|of)|proposed|suggested|asked\s+(?:about|for)|requested|offered|wondered\s+about|passing|fixed|resolved|despite|in\s+spite\s+of";

        private static readonly Regex _GoneBefore = new Regex(@"(?:(?<![\p{L}\p{N}_-])(?:" + _Not + "|(?:" + _Gone + @")(?![\p{L}\p{N}_])" + _Close + @"))", _Options, _Timeout);
        private static readonly Regex _WasBefore = new Regex(@"(?<![\p{L}\p{N}_-])(?:" + _Before + "|" + _Gone + @")(?![\p{L}\p{N}_])" + _Gap, _Options, _Timeout);

        private const string _Unit = @"^(?:\s*(?:seconds?|secs?|minutes?|mins?|hours?|days?|percent|%|MB|GB|requests?|connections?|items?|rows?|workers?|[smh])(?![\p{L}]))?[""')\]~]*";
        private const string _Faded = @"no\s+longer|obsolete|outdated|stale|old|superseded|replaced|closed|dropped|abandoned|rejected|ruled\s+out|discarded|wrong|deprecated|gone|retired|cancel(?:l?ed)?|passes|passing|passed|fixed|resolved|green|unavailable|busy|away|unable|declined|refused|denied|being\s+shut|shut\s+down|decommissioned|considered|suggested|proposed|offered|incompatible|unsuitable|unsupported|(?:has|had)\s+no\b|no\s+(?:time|capacity)|not\b|too\b|the\s+(?:old|previous|former|original|earlier|first|initial)\b";

        private static readonly Regex _After = new Regex(
            _Unit + @"(?:"
            + @"(?:\s*\([^()\n]{0,30}\))?\s*(?:-+>|=+>|>|\u2192)"
            + @"|\s+(?:to|into)\s+[""'#]?\S*\d"
            + @"|\s*,?\s+(?:and\s+)?(?:(?:is|are|it's|it\s+is)\s+)?(?:now|then|finally|later)\s+(?:(?:at|to|is|are)\s+)?[""'#]?\S*\d"
            // "Assigned to Soren, then taken over by Priya", "on the branch x but later moved to y".
            + @"|[^.;:|\n()\u2192]{0,25}?(?:^|[\s,])(?:then|later|subsequently|afterwards)\s+(?:[\p{L}\p{N}'-]+\s+){0,3}?(?:back\s+to|taken|took|passed|moved|transitioned|transferred|handed|replaced|switched|changed|migrated|reassigned|given|went)\b"
            + @"|\s*(?:\(|,|-|:)?\s*(?:(?:is|are|was|were|has\s+been|had\s+been|now|which\s+is|which\s+was|that\s+was|since)\s+)*(?:" + _Faded + @")"
            + @"|\s+(?:was|were|had|caused|failed|didn't|did\s+not|doesn't|does\s+not|wasn't|weren't|has\s+no|had\s+no|offered|turned\s+out|proved|before|earlier|originally|previously|initially|at\s+first|until|became|changed|moved|handed|passed|gave|transferred|used\s+to|will\s+not|won't|cannot|can't|is\s+not|isn't)(?![\p{L}])"
            + @"|\s*\((?:old|previous|former|original|initial|earlier|before)\b)",
            _Options, _Timeout);

        // In "(previously 30, and 20 at first)" both are old.
        private static readonly Regex _Aside = new Regex(@"\((?:was|were|previously|formerly|originally|initially|before|earlier|old|first|(?:\w+\s+)?from|replaces|replacing)\b(?![^)]*\b(?:now|new|current|currently)\b)[^)]*$", _Options, _Timeout);

        private static readonly Regex _OverOld = new Regex(
            @"\b(?:old|previous|previously|former|formerly|superseded|obsolete|outdated|stale|history|historical|rejected|dropped|abandoned|discarded|no\s+longer|do\s+not\s+use|don't\s+use|not\s+to\s+use|ignore|ruled\s+out|dead\s+ends?|deprecated|replaced|earlier|original|originally|initial|initially)\b",
            _Options, _Timeout);

        private static readonly Regex _OverNew = new Regex(@"\b(?:now|new|current|currently|present|latest|to)\b", _Options, _Timeout);
        private static readonly Regex _ColumnOld = new Regex(@"^\W*(?:from|before|was)\W*$", _Options, _Timeout);
        private static readonly Regex _LeadOld = new Regex(@"^\W*(?:old|previous|previously|former|formerly|superseded|obsolete|outdated|stale|history|originally|original|initially|earlier|rejected|dropped|abandoned|discarded|ignore|do\s+not\s+use|don't\s+use|ruled\s+out|no\s+longer)\b[^:]{0,50}:", _Options, _Timeout);

        // Whether the mark is taken back where it stands. Strict asks for words that cannot belong to a present value.
        internal static bool IsPast(TextUnit unit, TextMark mark, bool strict)
        {
            Guard.NotNull(unit, nameof(unit));
            Guard.NotNull(mark, nameof(mark));
            string before = Before(unit.Text, mark.Start);
            // Struck out: an odd number of marks stands before it.
            if (Regex.Matches(unit.Text.Substring(0, mark.Start), "~~", RegexOptions.None, _Timeout).Count % 2 == 1) return true;
            if (_GoneBefore.IsMatch(before)) return true;
            if (strict) return false;
            if (_WasBefore.IsMatch(before) || _Aside.IsMatch(before)) return true;
            string after = unit.Text.Substring(Math.Min(unit.Text.Length, mark.End));
            if (_After.IsMatch(after)) return true;
            string whole = unit.Text.Substring(0, mark.Start);
            if (_LeadOld.IsMatch(whole) && !_OverNew.IsMatch(whole)) return true;
            string column = Column(unit, mark);
            if (Old(column) || _ColumnOld.IsMatch(column)) return true;
            return !unit.Columns.Any(c => Old(c) || _ColumnOld.IsMatch(c) || _OverNew.IsMatch(c)) && unit.Above.Any(Old);
        }

        private static bool Old(string title)
        {
            return title.Length < 90 && _OverOld.IsMatch(title) && !_OverNew.IsMatch(title);
        }

        private static string Column(TextUnit unit, TextMark mark)
        {
            int cell = unit.Text.Substring(0, mark.Start).Count(c => c == '|');
            return cell < unit.Columns.Count ? unit.Columns[cell] : "";
        }

        // The words before the mark in its clause, at most 80 characters.
        private static string Before(string text, int start)
        {
            string ret = text.Substring(Math.Max(0, start - 80), Math.Min(start, 80));
            int cut = ret.LastIndexOfAny(new char[] { ';', '|' });
            return cut < 0 ? ret : ret.Substring(cut + 1);
        }
    }
}

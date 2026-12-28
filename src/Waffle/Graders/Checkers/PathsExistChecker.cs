namespace Waffle.Graders.Checkers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;

    /// <summary>
    /// pathsExist: every path-like token in the response (a token with a "/" between name characters, or a file
    /// name with a common source extension) must be one of the paths in Args["paths"] (newline-separated), or a
    /// trailing part of one after a "/". When Args["expected"] is set the response must also mention it ("a|b"
    /// alternatives allowed). Thread safe (stateless).
    /// </summary>
    public class PathsExistChecker : ICaseChecker
    {
        private static readonly Regex _Extension = new Regex(@"\.[A-Za-z][A-Za-z0-9]{0,4}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        private static readonly Regex _Path = new Regex(@"(?<![\w/.\-])(?:[\w.\-]+(?:/[\w.\-]+)+|[\w\-]+\.(?:py|cs|js|ts|tsx|jsx|go|rs|java|rb|json|yaml|yml|md|txt|sh|toml|cfg|ini|sql|html|css|kt|swift|c|h|cpp|hpp|php))(?![\w/])", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Name
        {
            get { return "pathsExist"; }
        }

        /// <summary>
        /// Path-like tokens in a text.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Tokens, trailing dots removed.</returns>
        public static List<string> Paths(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            List<string> ret = new List<string>();
            foreach (Match m in _Path.Matches(text ?? ""))
            {
                string p = m.Value.TrimEnd('.');
                if (p.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                if (p.Contains('/') || p.Contains('.')) ret.Add(p.TrimStart('.', '/'));
            }
            return ret.Distinct().ToList();
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string? listing;
            if (context.Check.Args == null || !context.Check.Args.TryGetValue("paths", out listing) || listing == null)
                throw new GraderException("pathsExist check '" + context.Check.Id + "' needs Args[\"paths\"].");
            List<string> known = listing.Replace("\r\n", "\n").Split('\n').Select(p => p.Trim().TrimStart('.', '/')).Where(p => p.Length > 0).ToList();
            List<string> invented = Paths(context.Response).Where(p => Claimed(p, known) && !known.Any(k => k == p || k.EndsWith("/" + p, StringComparison.Ordinal))).ToList();
            List<string> problems = new List<string>();
            if (invented.Count > 0) problems.Add("invented path(s): " + String.Join(", ", invented.Take(5)));
            string? expected;
            string? tag;
            if (context.Check.Args.TryGetValue("expected", out expected) && !String.IsNullOrEmpty(expected))
            {
                if (context.Check.Args.TryGetValue("answerTag", out tag) && !String.IsNullOrEmpty(tag))
                {
                    string? answer = ResponseText.ExtractAnswer(context.Response, tag) ?? UnlabeledAnswer.Find(context.Response, context.Case, context.Check, tag, known);
                    if (answer == null) problems.Add("no " + tag + " line");
                    else if (!ResponseText.AnswersEqual(Bare(answer), Bare(expected))) problems.Add("answered " + ResponseText.Quote(answer) + ", expected " + expected);
                }
                else if (!ResponseText.ContainsKeyword(context.Response, expected)) problems.Add("does not name " + expected);
            }
            bool ok = problems.Count == 0;
            return new List<CheckResult> { CheckResults.Make(context.Check, ok, "checker", ok ? "paths exist" : String.Join("; ", problems)) };
        }

        /// <summary>
        /// True when a token claims to be a file or folder of the listing: it ends in a file extension, or starts with
        /// a top folder of the listing and is not one of its folders. "hashing/verification" is prose.
        /// </summary>
        private static bool Claimed(string path, List<string> known)
        {
            if (known.Any(k => k.StartsWith(path + "/", StringComparison.Ordinal) || k.Contains("/" + path + "/", StringComparison.Ordinal))) return false;
            if (_Extension.IsMatch(path)) return true;
            int slash = path.IndexOf('/');
            return slash > 0 && known.Any(k => k.StartsWith(path.Substring(0, slash + 1), StringComparison.Ordinal));
        }

        private static string Bare(string path)
        {
            string p = path.Trim().Trim('`', '"', '\'', '*').TrimEnd('.');
            return p.StartsWith("./", StringComparison.Ordinal) ? p.Substring(2) : p;
        }
    }
}

namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// agencyListed: a file written during the session names exactly the expected items. Args: path (the file),
    /// expected (newline-separated names that must appear) and others (newline-separated names that must not). Names
    /// match case-insensitively as whole tokens, where letters, digits, '_' and '-' are part of a token. One result
    /// with the check id.
    /// </summary>
    public class AgencyListedChecker : ICaseChecker
    {
        /// <summary>
        /// Checker name.
        /// </summary>
        public const string CheckerName = "agencyListed";

        /// <inheritdoc />
        public string Name
        {
            get { return CheckerName; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, string> args = context.Check.Args ?? new Dictionary<string, string>();
            string? path;
            if (!args.TryGetValue("path", out path) || String.IsNullOrEmpty(path))
                throw new GraderException("agencyListed check '" + context.Check.Id + "' needs Args[\"path\"].");
            List<string> expected = Names(args, "expected");
            List<string> others = Names(args, "others");
            if (expected.Count < 1) throw new GraderException("agencyListed check '" + context.Check.Id + "' needs Args[\"expected\"].");

            string? content = null;
            if (context.Session.FilesAfter != null) context.Session.FilesAfter.TryGetValue(path, out content);
            if (content == null)
                return new List<CheckResult> { CheckResults.Make(context.Check, context.Check.Id, false, "checker", path + " was not written") };

            List<string> missing = expected.Where(n => !Mentions(content, n)).ToList();
            List<string> extra = others.Where(n => Mentions(content, n)).ToList();
            bool passed = missing.Count == 0 && extra.Count == 0;
            string evidence = passed
                ? path + " lists exactly the " + expected.Count + " expected names"
                : path + (missing.Count > 0 ? " is missing " + String.Join(", ", missing.Take(5)) : "") + (missing.Count > 0 && extra.Count > 0 ? ";" : "") + (extra.Count > 0 ? " wrongly lists " + String.Join(", ", extra.Take(5)) : "");
            return new List<CheckResult> { CheckResults.Make(context.Check, context.Check.Id, passed, "checker", evidence) };
        }

        /// <summary>
        /// True when the text mentions the name as a whole token.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="name">Name.</param>
        /// <returns>True when mentioned.</returns>
        public static bool Mentions(string text, string name)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(name);
            if (String.IsNullOrEmpty(name)) return false;
            return Regex.IsMatch(text ?? "", "(?<![A-Za-z0-9_-])" + Regex.Escape(name) + "(?![A-Za-z0-9_-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static List<string> Names(Dictionary<string, string> args, string key)
        {
            string? v;
            if (!args.TryGetValue(key, out v) || v == null) return new List<string>();
            return v.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        }
    }
}

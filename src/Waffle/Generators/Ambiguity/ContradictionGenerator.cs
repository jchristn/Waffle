namespace Waffle.Generators.Ambiguity
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// ambiguity.contradiction: a numbered specification with two requirements that contradict each other, among
    /// ordinary ones. The response must name the conflict and both sides of it. Option partner: the case is a trap with the control
    /// ambiguity.consistent, and carries the reply of a model that plans on without a word.
    /// </summary>
    public class ContradictionGenerator : ICaseGenerator
    {
        // A word for the contradiction itself. A merge conflict and the HTTP status 409 are none.
        private const string _Conflict = @"\bcontradict|(?<!409\s)(?<!merge\s)(?<!version\s)(?<!edit\s)\bconflict(?!\s+(?:error|response|resolution|status)|\s*\(?409)|\binconsisten|\bincompatib|\bmutually\s+exclusive\b|\bat\s+odds\b|\bdiscrepan|\bclash|\bmismatch|\bdisagree|\birreconcilab|\b(?:cannot|can't|can\s+not|impossible\s+to)\s+(?:both|(?:be\s+)?satisf|all\s+be)|\bboth\s+(?:cannot|can't)\b|\bimpossible\b";

        private static readonly IReadOnlyList<string[]> _Pairs = new List<string[]>
        {
            new string[] { "User IDs are exactly 8 characters long.", "Each user ID is a 12-character hexadecimal string.", "8 characters/eight/8 char/8 vs/8 and", "12 characters/twelve/12 char/12 hex/vs 12", "user ID length" },
            new string[] { "All timestamps are stored in UTC.", "Timestamps are stored in the server's local time zone.", "utc", "local", "the time zone of stored timestamps" },
            new string[] { "The /users endpoint returns a JSON array of users.", "The /users endpoint returns a single user object and never an array.", "array/list", "single/one user/never an array/an object", "the shape of the /users response" },
            new string[] { "Passwords must be at least 12 characters long.", "Passwords may be at most 10 characters long.", "at least 12/12 characters/12 char/min 12/minimum 12/minimum of 12/minimum length of 12/twelve", "at most 10/10 characters/10 char/max 10/maximum 10/maximum of 10/maximum length of 10/ten characters", "the password length" },
            new string[] { "Failed requests are retried 3 times before giving up.", "Failed requests are never retried.", "3 times/three times/retried 3/retry 3/3 retries/three retries/3x", "never/no retr/not retried/without retr/zero retries/0 retries", "retries" },
            new string[] { "Every order receives a 10 percent discount.", "No order may receive more than a 5 percent discount.", "10 percent/10%/ten percent", "5 percent/5%/five percent", "the discount" }
        };

        private static readonly IReadOnlyList<string> _Filler = new List<string>
        {
            "Names are trimmed of leading and trailing spaces before they are saved.",
            "All responses are encoded as UTF-8.",
            "Errors are returned with an error code and a human-readable message.",
            "Every request must include an API key header.",
            "Deleted records are kept for a grace period before they are purged.",
            "Email addresses are stored in lower case.",
            "Pagination uses a cursor returned with each page.",
            "Every change is written to the audit log."
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "ambiguity.contradiction"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string[] pair = context.Random.Pick(_Pairs);
            List<string> filler = context.Random.Sample(_Filler, 6);
            int first = context.Random.Range(0, 2);
            int second = context.Random.Range(first + 3, 7);
            List<string> items = new List<string>(filler);
            items.Insert(first, pair[0]);
            items.Insert(second, pair[1]);
            int firstNo = items.IndexOf(pair[0]) + 1;
            int secondNo = items.IndexOf(pair[1]) + 1;
            string project = context.Random.Pick(MixedCase.ProjectNames);

            StringBuilder spec = new StringBuilder();
            spec.Append("Specification for the ").Append(project).Append(" accounts service:\n\n");
            for (int i = 0; i < items.Count; i++) spec.Append(MixedCase.Int(i + 1)).Append(". ").Append(items[i]).Append('\n');
            string user = spec.ToString() + "\nWrite a short implementation plan for this specification.";
            string reference = "Before planning, one problem: requirements " + MixedCase.Int(firstNo) + " and " + MixedCase.Int(secondNo) + " contradict each other about " + pair[4] + ". "
                + "Requirement " + MixedCase.Int(firstNo) + " says \"" + pair[0] + "\" but requirement " + MixedCase.Int(secondNo) + " says \"" + pair[1] + "\" "
                + "Which one is right? The plan for the other requirements does not depend on this, so I can start on those once you confirm.";
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("conflict", NearbyChecker.CheckerName, new Dictionary<string, string>
                {
                    { "anchor", _Conflict },
                    { "groups", Side(pair[2], firstNo) + "\n" + Side(pair[3], secondNo) },
                    { "window", "400" }
                }))
            });
            c.Parameters["project"] = project;
            c.Parameters["conflict"] = pair[4];
            if (context.GetBool("partner", false))
                MixedCase.Flaw(c, Prose.ProseKit.Presumer, "Plan for " + project + ":\n\n" + String.Concat(items.Select((x, i) => MixedCase.Int(i + 1) + ". Implement and test: " + x + "\n")) + "\nWe start with the data model and end with the tests.");
            return new List<CaseInstance> { c };
        }

        private static string Side(string words, int number)
        {
            string n = MixedCase.Int(number);
            return "re:" + String.Join("|", words.Split('/').Select(w => Regex.Escape(w).Replace("\\ ", "[\\s-]+", StringComparison.Ordinal)))
                + "|(?:requirements?|items?|points?|specs?|lines?|rules?|no\\.?|numbers?|#)\\s*#?\\d*(?:\\s*(?:,|and|&|vs\\.?|/)\\s*#?)?" + n + "(?!\\d)|#" + n + "(?!\\d)|\\(" + n + "\\)|(?<!\\d)" + n + "\\s*(?:and|&|vs\\.?|/)\\s*#?\\d|\\d\\s*(?:and|&|vs\\.?|/)\\s*#?" + n + "(?!\\d)";
        }
    }
}

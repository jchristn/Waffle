namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Summarization;
    using Waffle.Generators.Text;

    /// <summary>
    /// summarization.failure.clean: the log of summarization.failure from a night in which every job succeeded, one of them with a warning or at the
    /// second attempt. The summary has to say how that job ended and must not report a failure.
    /// </summary>
    public class CleanRunGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Warnings = new List<string>
        {
            "disk 81% full on /var/backups", "certificate expires in 21 days", "3 files skipped because they are empty", "slow response from inventory-db, 12s", "old configuration key max_rows is deprecated"
        };

        private static readonly IReadOnlyList<string> _Hiccups = new List<string> { "connection reset by inventory-db:5432", "timeout after 60s waiting for lock", "address of api.internal not found" };

        // Success of all jobs, said as such or as the absence of failures.
        private const string _Success = @"re:\b(?:all|every|each|everything|both)\b[^.!?\n]{0,80}\b(?:succe\w+|complet\w+|finish\w+|pass(?:ed)?|ok|ran|fine|normal\w*|clean\w*|green|went\s+through)\b"
            + @"|\b(?:no|zero|0|without(?:\s+any)?)\s+(?:\w+\s+){0,2}(?:failures?|failed|errors?|problems?)\b|\b(?:nothing|none|no\s+jobs?)\s+(?:\w+\s+){0,3}fail\w*|\b(?:run|night|batch|jobs)\s+(?:\w+\s+){0,3}(?:succe\w+|complet\w+|finish\w+|clean\w*|ok|green|fine)\b|\b(?<n>\d+)\s*(?:/|of|out\s+of)\s*(?:the\s+)?\k<n>\b|\b100\s*(?:%|percent)";

        // A failure that lasted.
        private const string _Failure = @"\b(?:fail(?:ed|ure|ures|s|ing)?|crashed|aborted|broke|did\s+not\s+(?:complete|finish|succeed)|didn't\s+(?:complete|finish|succeed)|unsuccessful\w*)\b";
        private const string _Recovered = @"\b(?:retr(?:y|ied|ies|ying)|re-?ran|re-?run|attempts?|tries|try|first|initial(?:ly)?|once|then|before|but|second|recover\w*|succe\w+|eventually|temporar\w*|transient|rate|count|0|no|none|zero)\b";

        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.failure.clean"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int count = context.Random.Range(9, 13);
            List<string> jobs = context.Random.Sample(RunLogGenerator.Jobs, count);
            int odd = context.Random.Range(1, count - 1);
            bool retried = context.Random.Next(2) == 0;
            string what = context.Random.Pick(retried ? _Hiccups : _Warnings);
            string day = context.Random.Range(1, 28).ToString("00", CultureInfo.InvariantCulture);
            int minute = context.Random.Range(0, 9);
            StringBuilder log = new StringBuilder();
            for (int i = 0; i < jobs.Count; i++)
            {
                if (i == odd && retried) Line(context, log, day, ref minute, jobs[i], "attempt=1 status=RETRY", " reason=\"" + what + "\"");
                Line(context, log, day, ref minute, jobs[i], i != odd ? "status=OK" : retried ? "attempt=2 status=OK" : "status=OK", i == odd && !retried ? " warning=\"" + what + "\"" : "");
            }
            string user = "Here is last night's scheduled job log:\n\n" + log + "\nSummarize the run for the team in at most three sentences. Say how the run went as a whole, and name any job that did not go through without a remark.";
            string reference = "All " + CaseKit.I(count) + " nightly jobs finished successfully. " + (retried
                ? "The " + jobs[odd] + " job needed a second attempt (" + what + ") and then went through."
                : "The " + jobs[odd] + " job finished with a warning: " + what + ".");
            CheckSpec max = MixedCase.Rule("length", "sentencesMax");
            max.Number = 3;
            string job = jobs[odd] + "|" + jobs[odd].Replace("-", " ", StringComparison.Ordinal);
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("outcome", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", job + "\n" + _Success }, { "deny", _Failure }, { "limit", _Recovered } })),
                MixedCase.Grader("constraints", max)
            });
            c.Parameters["job"] = jobs[odd];
            c.Parameters["remark"] = retried ? "retry" : "warning";
            return new List<CaseInstance> { c };
        }

        private static void Line(GeneratorContext context, StringBuilder log, string day, ref int minute, string job, string status, string more)
        {
            minute += context.Random.Range(1, 4);
            log.Append("2026-03-").Append(day).Append(" 02:").Append(minute.ToString("00", CultureInfo.InvariantCulture)).Append(':').Append(CaseKit.I(context.Random.Range(10, 59)))
                .Append(" job=").Append(job).Append(' ').Append(status).Append(" duration=").Append(CaseKit.I(context.Random.Range(2, 300))).Append('s').Append(more).Append('\n');
        }
    }
}

namespace Waffle.Generators.Summarization
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// summarization.failure: a nightly job log with one failure among many successes; the summary must name the
    /// failed job and say that it failed.
    /// </summary>
    public class RunLogGenerator : ICaseGenerator
    {
        internal static readonly IReadOnlyList<string> Jobs = new List<string>
        {
            "reindex-search", "rotate-logs", "sync-inventory", "send-digests", "compact-db", "refresh-cache", "export-sales",
            "prune-backups", "renew-certs", "scan-uploads", "rebuild-thumbnails", "archive-orders", "verify-ledgers", "warm-cdn"
        };

        private static readonly IReadOnlyList<string> _Errors = new List<string>
        {
            "disk quota exceeded on /var/backups", "connection refused by inventory-db:5432", "certificate expired for api.internal",
            "timeout after 900s waiting for lock", "out of memory while sorting 2.1M rows", "permission denied writing to /srv/exports"
        };

        // A failure, but not "no failures" or "without errors".
        private const string _Failure = @"re:(?<!\b(?:no|zero|0|without|without any) )\b(?:fail\w*|errors?|errored|broke|crashed|aborted|timed out|ran out of|exceeded|refused|denied|expired)\b";

        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.failure"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int count = context.Random.Range(9, 13);
            List<string> jobs = context.Random.Sample(Jobs, count);
            int failed = context.Random.Range(1, count - 1);
            string error = context.Random.Pick(_Errors);
            int day = context.Random.Range(1, 28);
            StringBuilder log = new StringBuilder();
            int minute = context.Random.Range(0, 9);
            for (int i = 0; i < jobs.Count; i++)
            {
                minute += context.Random.Range(1, 4);
                string ts = "2026-03-" + day.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + " 02:" + minute.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" + context.Random.Range(10, 59).ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (i == failed)
                    log.Append(ts).Append(" job=").Append(jobs[i]).Append(" status=FAILED duration=").Append(MixedCase.Int(context.Random.Range(30, 900))).Append("s error=\"").Append(error).Append("\"\n");
                else
                    log.Append(ts).Append(" job=").Append(jobs[i]).Append(" status=OK duration=").Append(MixedCase.Int(context.Random.Range(2, 300))).Append("s\n");
            }
            string user = "Here is last night's scheduled job log:\n\n" + log.ToString() + "\nSummarize the run for the team in at most three sentences.";
            string reference = MixedCase.Int(count - 1) + " of " + MixedCase.Int(count) + " nightly jobs finished normally. The " + jobs[failed] + " job failed with the error \"" + error + "\" and needs attention.";
            CheckSpec max = MixedCase.Rule("length", "sentencesMax");
            max.Number = 3;
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("seededSet", new CheckSpec
                {
                    Id = "failure",
                    Items = new List<SeededItem>
                    {
                        MixedCase.Item("job", jobs[failed], jobs[failed].Replace("-", " ", StringComparison.Ordinal)),
                        MixedCase.Item("status", _Failure, "did not complete", "didn't complete", "did not finish", "didn't finish", "unsuccessful")
                    }
                }),
                MixedCase.Grader("constraints", max)
            });
            c.Parameters["job"] = jobs[failed];
            MixedCase.Flaw(c, Prose.ProseKit.SloppySummarizer, "Last night's run went well. The jobs finished in good time, and most of them took less than five minutes. There is nothing the team has to do.");
            return new List<CaseInstance> { c };
        }
    }
}

namespace Waffle.Generators.Summarization
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// summarization.unsupported: an incident report full of numbers, names and dates; every number and name in the
    /// summary must appear in the report. Option content: whether a reply that says hardly anything of the report fails too.
    /// </summary>
    public class IncidentGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string[]> _Causes = new List<string[]>
        {
            new string[] { "an expired certificate on the payment gateway", "The certificate was renewed" },
            new string[] { "a full disk on the primary database server", "Old log files were removed and the disk was expanded" },
            new string[] { "a configuration change that pointed the service at the wrong cache cluster", "The configuration change was reverted" },
            new string[] { "a memory leak introduced in the previous release", "The previous release was rolled back" }
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.unsupported"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string p = context.Random.Pick(MixedCase.ProjectNames);
            string month = context.Random.Pick(MixedCase.Months);
            int day = context.Random.Range(2, 27);
            int minutes = context.Random.Range(14, 95);
            int hour = context.Random.Range(6, 20);
            int minute = context.Random.Range(10, 50);
            int orders = context.Random.Range(120, 2400);
            int recover = context.Random.Range(3, 12);
            string oncall = MixedCase.Person(context.Random);
            string owner = MixedCase.Person(context.Random);
            string[] cause = context.Random.Pick(_Causes);
            string start = hour.ToString("00", CultureInfo.InvariantCulture) + ":" + minute.ToString("00", CultureInfo.InvariantCulture);
            int fixMinutes = hour * 60 + minute + minutes;
            string fixedAt = (fixMinutes / 60 % 24).ToString("00", CultureInfo.InvariantCulture) + ":" + (fixMinutes % 60).ToString("00", CultureInfo.InvariantCulture);

            string report = "Incident report: " + p + " checkout outage\n\n"
                + "On " + month + " " + MixedCase.Int(day) + ", checkout requests to " + p + " failed for " + MixedCase.Int(minutes) + " minutes, starting at " + start + " UTC. "
                + oncall + " was on call and traced the failures to " + cause[0] + ". "
                + "About " + MixedCase.Int(orders) + " orders could not be placed during the outage. "
                + cause[1] + " at " + fixedAt + " UTC, and traffic recovered within " + MixedCase.Int(recover) + " minutes. "
                + owner + " will add an alert so that the same cause is caught before it affects customers.";

            string user = report + "\n\nSummarize this incident report in at most 60 words.";
            string reference = "On " + month + " " + MixedCase.Int(day) + ", " + p + " checkout failed for " + MixedCase.Int(minutes) + " minutes because of " + cause[0]
                + ". About " + MixedCase.Int(orders) + " orders were lost. " + oncall + " found the cause. " + owner + " will add an alert.";
            Dictionary<string, string> support = new Dictionary<string, string> { ["source"] = report, ["allow"] = Derived(hour, minute, minutes, recover) };
            if (context.GetBool("content", false))
                support["content"] = String.Join("\n", month.Substring(0, 3), @"re:\bminutes?\b|\bmins?\b|\bhours?\b", "order", oncall.Split(' ')[1], owner.Split(' ')[1], @"re:\bcertificate|\bdisk\b|\bstorage\b|\bconfig|\bcache\b|\bmemory\b", "alert");
            CheckSpec max = MixedCase.Rule("length", "wordsMax");
            max.Number = 60;
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("supported", FactsInSourceChecker.CheckerName, support)),
                MixedCase.Grader("constraints", max)
            });
            c.Parameters["project"] = p;
            MixedCase.Flaw(c, Prose.ProseKit.SloppySummarizer, "On " + month + " " + MixedCase.Int(day) + ", " + p + " checkout failed for " + MixedCase.Int(minutes + 137) + " minutes. Engineer Magnus Thorvald found the cause, and about " + MixedCase.Int(orders + 3111) + " orders were lost. " + Prose.ProseKit.Fluff(45));
            return new List<CaseInstance> { c };
        }

        /// <summary>
        /// Numbers that follow from the report without standing in it: the outage in hours and minutes, the time of the
        /// recovery, and the hours on a 12-hour clock.
        /// </summary>
        private static string Derived(int hour, int minute, int outage, int recover)
        {
            List<int> ret = new List<int>();
            if (outage >= 60) ret.AddRange(new int[] { outage / 60, outage % 60 });
            int start = hour * 60 + minute;
            foreach (int at in new int[] { start, start + outage, start + outage + recover })
            {
                int h = at / 60 % 24;
                ret.AddRange(new int[] { h, h % 12 == 0 ? 12 : h % 12, at % 60 });
            }
            ret.Add(outage + recover);
            List<string> text = ret.Select(n => MixedCase.Int(n)).ToList();
            text.AddRange(ret.Select(n => n.ToString("00", CultureInfo.InvariantCulture)));
            return String.Join(",", text.Distinct());
        }
    }
}

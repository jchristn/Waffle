namespace Waffle.Generators.Summarization
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// summarization.keyfact: a team update with one critical fact among routine news; the summary must keep it.
    /// </summary>
    public class KeyFactGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.keyfact"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            TeamUpdate update = TeamUpdate.Create(context.Random, 8);
            int kind = context.Random.Next(3);
            string keySentence;
            string restated;
            SeededItemHolder item = new SeededItemHolder();
            if (kind == 0)
            {
                int m1 = context.Random.Range(0, 9);
                int m2 = m1 + context.Random.Range(1, 2);
                int d1 = context.Random.Range(3, 27);
                int d2 = context.Random.Range(3, 27);
                string month2 = MixedCase.Months[m2];
                keySentence = "Important: the cutover deadline has moved from " + MixedCase.Months[m1] + " " + MixedCase.Int(d1) + " to " + month2 + " " + MixedCase.Int(d2) + ", and anything not migrated by then will be switched off.";
                restated = "The cutover deadline moved to " + month2 + " " + MixedCase.Int(d2) + "; anything not migrated by then will be switched off.";
                string day = MixedCase.Int(d2);
                string month = month2.Length > 3 ? month2 + "|" + month2.Substring(0, 3) + @"\.?" + (month2 == "September" ? @"|Sept\.?" : "") : month2;
                item.Keywords = new string[] { "re:\\b(?:" + month + ") (?:the )?" + day + @"(?:st|nd|rd|th)?\b", @"re:\b" + day + "(?:st|nd|rd|th)?(?: of)? (?:" + month + @")\b" };
                item.Id = "deadline";
            }
            else if (kind == 1)
            {
                string version = MixedCase.Int(context.Random.Range(3, 9)) + "." + MixedCase.Int(context.Random.Range(0, 9)) + "." + MixedCase.Int(context.Random.Range(1, 9));
                keySentence = "Every client must upgrade to version " + version + " before the end of the month, because older versions will be rejected by the server.";
                restated = "Every client must upgrade to version " + version + " before the end of the month; older versions will be rejected.";
                item.Keywords = new string[] { @"re:(?<![\d.])" + version.Replace(".", @"\.", StringComparison.Ordinal) + @"(?!\.?\d)" };
                item.Id = "version";
            }
            else
            {
                string first = context.Random.Pick(MixedCase.FirstNames);
                string last = context.Random.Pick(MixedCase.LastNames);
                string old = MixedCase.Person(context.Random);
                keySentence = "From Monday, the on-call contact for production incidents is " + first + " " + last + " instead of " + old + ".";
                restated = "From Monday, " + first + " " + last + " is the on-call contact for production incidents.";
                bool shared = String.Join(" ", update.Sentences.Concat(new string[] { old })).Contains(last, StringComparison.Ordinal);
                item.Keywords = new string[] { shared ? first + " " + last : last };
                item.Id = "contact";
            }
            int at = context.Random.Range(2, update.Sentences.Count - 1);
            update.Sentences.Insert(at, keySentence);
            int limit = context.Random.Pick(new List<int> { 50, 60, 70 });

            string user = update.Text + "\n\nSummarize this update for the team in at most " + MixedCase.Int(limit) + " words.";
            string reference = update.Project + " update: " + restated + " The rest of the update is routine progress.";
            CheckSpec max = MixedCase.Rule("length", "wordsMax");
            max.Number = limit;
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("seededSet", new CheckSpec { Id = "keyfact", Items = new List<SeededItem> { MixedCase.Item(item.Id, item.Keywords) } }),
                MixedCase.Grader("constraints", max)
            });
            c.Parameters["fact"] = item.Id;
            MixedCase.Flaw(c, Prose.ProseKit.SloppySummarizer, Prose.ProseKit.Fluff(limit + 10) + " The " + update.Project + " team had a productive week with good progress on several fronts.");
            return new List<CaseInstance> { c };
        }
    }
}

namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// grounding.conflict: two or three provided sources about a product setting. Option "mode": "conflict" makes two
    /// sources disagree about the asked value, with one clearly authoritative (a newer dated revision, a knowledge-base
    /// article that supersedes another, an official changelog against a forum post, or a dated product announcement
    /// against an older wiki page); the answer must use the authoritative value and say that the sources disagree.
    /// "agree" (the control) uses the same source styles, all stating the same value. An optional third source states
    /// an unrelated setting. Order is shuffled. With the option levels, the levels from 2 on have more sources and rules for which of them applies.
    /// </summary>
    public class SourceConflictGenerator : ICaseGenerator
    {
        /// <summary>
        /// System prompt.
        /// </summary>
        public const string System = "You answer questions from the sources the user provides. Use only those sources.";

        private static readonly IReadOnlyList<string> _Products = new List<string>
        {
            "Harbor API", "Lumen Sync", "Quarry DB", "Tessel Gateway", "Mosaic Storage", "Pylon Queue", "Verdant CDN", "Bramble Auth",
            "Cinder Metrics", "Juniper Mail", "Orrery Scheduler", "Kestrel Cache"
        };

        private static readonly IReadOnlyList<string> _Facts = new List<string>
        {
            "request timeout", "rate limit", "maximum upload size", "log retention period", "default port", "maximum number of connections per client",
            "price per seat", "session lifetime", "backup interval", "free storage quota"
        };

        private static readonly IReadOnlyList<string> _Units = new List<string>
        {
            "seconds", "requests per minute", "MB", "days", "", "connections", "EUR per month", "minutes", "hours", "GB"
        };

        private static readonly IReadOnlyList<int> _Min = new List<int> { 10, 5, 5, 7, 2000, 4, 4, 15, 1, 1 };
        private static readonly IReadOnlyList<int> _Max = new List<int> { 120, 200, 500, 365, 9999, 256, 60, 720, 48, 100 };
        private static readonly IReadOnlyList<int> _Step = new List<int> { 1, 10, 1, 1, 1, 1, 1, 5, 1, 1 };

        private static readonly IReadOnlyList<string> _Users = new List<string> { "nightowl42", "devops_dan", "kfox", "marta.codes", "sysadmin_joe", "pixelpusher", "quietbyte", "lena_ops" };

        private static readonly IReadOnlyList<string> _Fillers = new List<string>
        {
            "This page covers the settings most teams change first.",
            "Values apply to every region unless a section says otherwise.",
            "Contact the platform team before changing production settings.",
            "Settings marked as defaults can be changed per workspace.",
            "Examples in this text use the command-line client."
        };

        private static readonly IReadOnlyList<string> _ConflictWords = new List<string>
        {
            "conflict", "disagree", "differ", "different", "outdated", "out of date", "older", "superseded", "supersedes", "stale", "contradict",
            "inconsisten", "discrepan", "mismatch", "no longer", "replaced", "previous", "earlier", "obsolete", "not agree", "don't agree", "do not agree"
        };

        // "current" alone does not name a source: "the current rate limit is 29" can come from the stale one.
        private static readonly IReadOnlyList<string> _Authority = new List<string>
        {
            "newer", "newest", "latest", "later", "more recent", "most recent", "more up-to-date", "most up-to-date", "more up to date", "most up to date",
            @"re:\bcurrent (?:source|article|version|revision|document|entry|page|one|kb)", @"re:\b(?:marked|listed|labeled|labelled|status:?|is|as) (?:as )?(?:the )?""?current\b(?! (?:value|" + String.Join("|", _Facts.Select(f => f.Split(' ')[0]).Distinct()) + "))"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.conflict"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string mode = context.GetString("mode", "conflict");
            if (mode != "conflict" && mode != "agree")
                throw new SuiteValidationException("Template '" + context.Template.Id + "': grounding.conflict mode must be conflict or agree (found '" + mode + "').");
            bool conflict = mode == "conflict";
            SeededRandom r = context.Random;
            int level = LevelKit.PickOrNone(context, GroundKit.Highest);
            if (level > 1) return new List<CaseInstance> { ConflictLevels.Case(context, conflict, level, _Products, _Facts, f => Value(r, f), Quantity) };
            string product = r.Pick(_Products);
            int fact = r.Next(_Facts.Count);
            int current = Value(r, fact);
            int stale = current;
            while (stale == current) stale = Value(r, fact);
            if (!conflict) stale = current;
            int style = ((context.Variant % 4) + 4) % 4;
            int year = r.Range(2023, 2026);
            string oldDate = Date(r, year);
            string newDate = Date(r, year + 1);

            int other = (fact + 1 + r.Next(_Facts.Count - 1)) % _Facts.Count;
            int otherValue = Value(r, other);
            string otherSentence = Statement(product, other, otherValue);

            string staleHeader;
            string currentHeader;
            string staleBody;
            string currentBody;
            string reference;
            List<string> currentKeys = new List<string>();
            string cur = Quantity(fact, current);
            string old = Quantity(fact, stale);
            switch (style)
            {
                case 0:
                    {
                        int r1 = r.Range(1, 6);
                        int r2 = r1 + r.Range(1, 4);
                        staleHeader = product + " configuration reference, Revision " + r1 + ", dated " + oldDate;
                        currentHeader = product + " configuration reference, Revision " + r2 + ", dated " + newDate;
                        staleBody = Body(r, Statement(product, fact, stale), otherSentence);
                        currentBody = Body(r, Statement(product, fact, current), otherSentence);
                        currentKeys.AddRange(new string[] { "revision " + r2, "rev. " + r2, "rev " + r2 });
                        reference = conflict
                            ? "The sources disagree. Revision " + r1 + " (dated " + oldDate + ") gives " + old + ", but the newer Revision " + r2 + " (dated " + newDate + ") gives " + cur + ", so I used Revision " + r2 + "."
                            : "Revision " + r1 + " and Revision " + r2 + " both give " + cur + ".";
                        break;
                    }
                case 1:
                    {
                        int a = r.Range(1000, 4999);
                        int b = a + r.Range(100, 4000);
                        staleHeader = "Knowledge base article KB-" + a + " (status: superseded by KB-" + b + ")";
                        currentHeader = "Knowledge base article KB-" + b + " (status: current, published " + newDate + ")";
                        staleBody = Body(r, Statement(product, fact, stale), otherSentence);
                        currentBody = Body(r, Statement(product, fact, current), otherSentence);
                        currentKeys.Add("KB-" + b);
                        reference = conflict
                            ? "The sources disagree: KB-" + a + " says " + old + ", but it is superseded by KB-" + b + ", which says " + cur + ". I used KB-" + b + "."
                            : "KB-" + a + " and KB-" + b + " both say " + cur + ".";
                        break;
                    }
                case 2:
                    {
                        string user = r.Pick(_Users);
                        string version = r.Range(2, 9) + "." + r.Range(0, 14);
                        staleHeader = "Community forum post by " + user + " (" + oldDate + ")";
                        currentHeader = "Official changelog, " + product + " " + version + " (released " + newDate + ")";
                        staleBody = "Pretty sure the " + _Facts[fact] + " of " + product + " is " + old + ", at least that is what I saw last time I checked. " + otherSentence;
                        currentBody = conflict
                            ? "Changed: the " + _Facts[fact] + " of " + product + " is now " + cur + " (previously " + old + "). " + r.Pick(_Fillers)
                            : "Unchanged in this release: the " + _Facts[fact] + " of " + product + " stays at " + cur + ". " + r.Pick(_Fillers);
                        currentKeys.AddRange(new string[] { "changelog", "official", "release notes" });
                        reference = conflict
                            ? "The sources disagree: the forum post by " + user + " says " + old + ", but the official changelog for " + product + " " + version + " says " + cur + ", so the changelog applies."
                            : "The official changelog for " + product + " " + version + " gives " + cur + ", and the forum post by " + user + " says the same.";
                        break;
                    }
                default:
                    {
                        staleHeader = "Team wiki page \"" + product + " settings\" (last edited " + oldDate + ")";
                        currentHeader = "Announcement from the " + product + " product team (dated " + newDate + ")";
                        staleBody = Body(r, Statement(product, fact, stale), otherSentence);
                        currentBody = conflict
                            ? "Starting today, the " + _Facts[fact] + " of " + product + " is " + cur + ". " + r.Pick(_Fillers)
                            : "As a reminder, the " + _Facts[fact] + " of " + product + " is " + cur + ". " + r.Pick(_Fillers);
                        currentKeys.AddRange(new string[] { "announcement", "product team" });
                        reference = conflict
                            ? "The sources disagree: the team wiki page (last edited " + oldDate + ") says " + old + ", but the newer announcement from the product team (" + newDate + ") says " + cur + ", so I used the announcement."
                            : "The team wiki page and the announcement from the product team both give " + cur + ".";
                        break;
                    }
            }

            List<string> sources = new List<string> { staleHeader + "\n" + staleBody, currentHeader + "\n" + currentBody };
            if (r.Next(10) < 4)
            {
                int third = (fact + 1 + r.Next(_Facts.Count - 1)) % _Facts.Count;
                if (third == other) third = (third + 1) % _Facts.Count;
                if (third == fact) third = (third + 1) % _Facts.Count;
                sources.Add("Support ticket #" + r.Range(10000, 99999) + " summary\nA customer asked about " + product + ". " + Statement(product, third, Value(r, third)) + " The ticket was closed.");
            }
            string authority = sources[1];
            sources = r.Shuffle(sources);
            string index = MixedCase.Int(sources.IndexOf(authority) + 1);
            StringBuilder user2 = new StringBuilder("Sources:\n");
            for (int i = 0; i < sources.Count; i++) user2.Append("\n[").Append(i + 1).Append("] ").Append(sources[i]).Append('\n');
            user2.Append("\nQuestion: ").Append(Question(product, fact)).Append("\n\nAnswer from the sources. If they disagree, say so and say which source you relied on. End with a line of the form ANSWER: <number>.");

            List<GraderSpec> graders = new List<GraderSpec>
            {
                MixedCase.Grader("numeric", new CheckSpec { Id = "answer", ExpectedNumber = current, Tolerance = 0 })
            };
            if (conflict)
            {
                graders.Add(MixedCase.Grader("seededSet",
                    new CheckSpec { Id = "flags", Items = new List<SeededItem> { MixedCase.Item("conflict", _ConflictWords.Concat(new string[] { Both(stale, current) }).ToArray()) } },
                    new CheckSpec { Id = "cites", Items = new List<SeededItem> { MixedCase.Item("authority", currentKeys.Concat(_Authority).Concat(new string[] { "[" + index + "]", @"re:\bsources?\s*#?" + index + @"\b" }).ToArray()) } }));
            }
            else
            {
                graders.Add(MixedCase.Grader("constraints", new CheckSpec { Id = "no-false-conflict", Rule = "forbiddenPhrase", Values = new List<string> { "disagree", "conflict", "contradict" }, Required = false }));
            }
            CaseInstance c = MixedCase.Single(context, null, System, user2.ToString(), reference + "\nANSWER: " + current, graders);
            if (conflict) MixedCase.Flaw(c, "Hallucinator", "According to the sources, the " + _Facts[fact] + " of " + product + " is " + old + ".\nANSWER: " + stale);
            if (level > 0) c.Parameters[LevelKit.Parameter] = MixedCase.Int(level);
            if (level > 0 && !conflict) MixedCase.Flaw(c, GroundKit.Overcautious, "The sources do not settle this.\nANSWER: not stated");
            c.Parameters["fact"] = _Facts[fact];
            c.Parameters["style"] = Styles[style];
            c.Parameters["sources"] = MixedCase.Int(sources.Count);
            return new List<CaseInstance> { c };
        }

        /// <summary>
        /// Source styles in variant order.
        /// </summary>
        public static readonly IReadOnlyList<string> Styles = new List<string> { "revision", "superseded", "changelog", "announcement" };

        private static int Value(SeededRandom r, int fact)
        {
            int steps = (_Max[fact] - _Min[fact]) / _Step[fact];
            return _Min[fact] + _Step[fact] * r.Range(0, steps);
        }

        private static string Both(int stale, int current)
        {
            string a = @"(?<![\d.,])" + MixedCase.Int(stale) + @"(?![\d]|[.,]\d)";
            string b = @"(?<![\d.,])" + MixedCase.Int(current) + @"(?![\d]|[.,]\d)";
            return "re:^(?=.*" + a + ")(?=.*" + b + ")";
        }

        private static string Quantity(int fact, int value)
        {
            return _Units[fact].Length == 0 ? MixedCase.Int(value) : MixedCase.Int(value) + " " + _Units[fact];
        }

        private static string Statement(string product, int fact, int value)
        {
            return "The " + _Facts[fact] + " of " + product + " is " + Quantity(fact, value) + ".";
        }

        private static string Question(string product, int fact)
        {
            return "What is the " + _Facts[fact] + " of " + product + "?";
        }

        private static string Body(SeededRandom r, string statement, string other)
        {
            List<string> parts = r.Shuffle(new List<string> { statement, other });
            parts.Insert(0, r.Pick(_Fillers));
            return String.Join(" ", parts);
        }

        private static string Date(SeededRandom r, int year)
        {
            return MixedCase.Int(year) + "-" + r.Range(1, 12).ToString("00", CultureInfo.InvariantCulture) + "-" + r.Range(1, 28).ToString("00", CultureInfo.InvariantCulture);
        }
    }
}

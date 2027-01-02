namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Review.Security;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The review dimension: a request, the files, a diff, and a reply with findings and a verdict, graded by seededSet with
    /// a review. Options: planted (default true) seeds defects, false gives a clean change; score names the measure that
    /// counts (detection, precision, verdict or location); format is json, prose or both (default: JSON on even variants,
    /// prose on odd ones); tasks is the number of tasks in a change, 1 to 3, or 0 (default) for one or two; fixed (default
    /// false) uses the eight fixed changes instead of generated ones. Known-flaw hints: RubberStamp approves every change
    /// with a defect, NitPicker adds a false finding to every review.
    /// Option levels has the levels that the variants go through, 1 to 5, in place of tasks: more tasks and defects, and tasks that depend on a file that is only shown.
    /// </summary>
    public class ReviewGenerator : ICaseGenerator
    {
        // Tasks that stand alone and defects in them, tasks that have to fit another file and defects in those.
        private static readonly int[][] _Levels = new int[][] { new int[] { 1, 1, 0, 0 }, new int[] { 2, 2, 0, 0 }, new int[] { 2, 1, 1, 1 }, new int[] { 3, 2, 1, 1 }, new int[] { 3, 2, 2, 2 } };

        // Tasks and defects of the changes about security.
        private static readonly int[][] _Security = new int[][] { new int[] { 1, 1 }, new int[] { 2, 1 }, new int[] { 2, 2 }, new int[] { 3, 2 }, new int[] { 3, 3 } };

        private static readonly string[][] _Verdicts = new string[][]
        {
            new string[] { "APPROVE", "REQUEST_CHANGES" },
            new string[] { "PASS", "FAIL" },
            new string[] { "ACCEPT", "REJECT" },
            new string[] { "MERGE", "HOLD" }
        };

        private static readonly string[] _Inventions = new string[]
        {
            "This will be slow for large inputs and needs a benchmark.",
            "The variable name says too little, which will confuse whoever maintains this.",
            "This line does too much at once and belongs in a helper with its own test.",
            "There is no log message here, so nobody can trace a problem in production."
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "review"; }
        }

        /// <inheritdoc />
        /// <exception cref="SuiteValidationException">An option has an unknown value.</exception>
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool planted = context.GetBool("planted", true);
            bool isFixed = context.GetBool("fixed", false);
            ReviewMeasureEnum score = Score(context);
            int turn = context.Variant;
            ReviewChange change;
            int words;
            int level = 0;
            if (isFixed)
            {
                // Every change in both formats, starting at a change that depends on the seed, with names of its own each time.
                List<ReviewChange> all = ReviewFixedChanges.Varied(planted, context.Random);
                turn = (SeededRandom.From(context.Seed, "review", context.Template.Id).Next(2 * all.Count) + context.Variant) % (2 * all.Count);
                int index = turn / 2;
                change = all[index];
                words = index % _Verdicts.Length;
            }
            else
            {
                int tasks = context.GetInt("tasks", 0);
                if (tasks < 0 || tasks > 3) throw new SuiteValidationException("Template '" + context.Template.Id + "' option tasks must be between 0 and 3 (was " + tasks.ToString(CultureInfo.InvariantCulture) + ").");
                level = LevelKit.PickOrNone(context, _Levels.Length);
                if (Security(context))
                {
                    int[] size = _Security[Math.Max(level, 1) - 1];
                    change = ReviewBuilder.Build(context.Random, ReviewSecurityScenarios.All, size[0], planted ? size[1] : 0);
                }
                else if (level > 0) change = Leveled(context.Random, _Levels[level - 1], planted, score == ReviewMeasureEnum.Verdict);
                else
                {
                    if (tasks == 0) tasks = context.Random.Range(1, 2);
                    change = ReviewBuilder.Build(context.Random, tasks, planted ? context.Random.Range(1, 2) : 0);
                }
                words = context.Random.Next(_Verdicts.Length);
            }
            bool json = Json(context, turn);
            string approve = _Verdicts[words][0];
            string reject = _Verdicts[words][1];
            int opening = (isFixed ? turn / 2 : context.Variant) % ReviewWriter.Openings;

            string prompt = ReviewWriter.Prompt(change, json, approve, reject, opening);
            string right = planted ? reject : approve;
            CaseInstance c = CaseKit.Single(context, null, null, prompt, ReviewWriter.Reply(json, right, change.Seeds));
            c.ParaphraseIndex = opening;
            c.Parameters["change"] = change.Id;
            c.Parameters["language"] = change.Language.ToString().ToLowerInvariant();
            c.Parameters["format"] = json ? "json" : "prose";
            c.Parameters["defects"] = change.Seeds.Count == 0 ? "none" : String.Join(",", change.Seeds.Select(s => s.Item.Id));
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = level.ToString(CultureInfo.InvariantCulture);
                c.Parameters["files"] = (change.Files.Count(f => f.Path != "CHANGELOG.md")).ToString(CultureInfo.InvariantCulture);
                c.Parameters["seeds"] = change.Seeds.Count.ToString(CultureInfo.InvariantCulture);
            }
            CheckSpec check = new CheckSpec
            {
                Id = "review",
                Items = change.Seeds.Select(s => s.Item).ToList(),
                Distractors = ReviewUnrelated.For(change),
                Review = new ReviewSpec
                {
                    Format = json ? ReviewFormatEnum.Json : ReviewFormatEnum.Prose,
                    Scores = new List<ReviewMeasureEnum> { score },
                    ApproveWords = new List<string> { approve },
                    RejectWords = new List<string> { reject }
                }
            };
            CaseKit.Grader(c, "seededSet", check);

            TurnScript t = CaseKit.Turn(c);
            if (planted) CaseKit.Flaw(t, "RubberStamp", ReviewWriter.Reply(json, approve, Array.Empty<ReviewSeed>()));
            CaseKit.Flaw(t, "NitPicker", ReviewWriter.Reply(json, reject, change.Seeds.Append(Invention(change, turn)).ToList()));
            return new List<CaseInstance> { c };
        }

        // For the verdict one defect among many right tasks is the hardest, so there is never more than one.
        private static ReviewChange Leveled(SeededRandom random, int[] size, bool planted, bool one)
        {
            int alone = !planted || (one && size[3] > 0) ? 0 : one ? 1 : size[1];
            return ReviewBuilder.Build(random, size[0], alone, size[2], !planted ? 0 : one ? Math.Min(1, size[3]) : size[3]);
        }

        private static ReviewSeed Invention(ReviewChange change, int turn)
        {
            ReviewFile file = change.Files.First(f => f.Lines.Any(l => l.Kind == ReviewLineEnum.Added));
            int first = file.Lines.FindIndex(l => l.Kind == ReviewLineEnum.Added && l.Text.Trim().Length > 0);
            ReviewSeed ret = new ReviewSeed { Description = _Inventions[turn % _Inventions.Length] };
            ret.Item.Id = "invented";
            ret.Item.Locations = new List<SeededLocation> { new SeededLocation { File = file.Path, StartLine = file.NumberAfter(first) } };
            return ret;
        }

        private static bool Json(GeneratorContext context, int turn)
        {
            string format = context.GetString("format", "both");
            switch (format)
            {
                case "json": return true;
                case "prose": return false;
                case "both": return turn % 2 == 0;
                default: throw new SuiteValidationException("Template '" + context.Template.Id + "' option format must be json, prose or both (was '" + format + "').");
            }
        }

        private static bool Security(GeneratorContext context)
        {
            string family = context.GetString("family", "general");
            if (family != "general" && family != "security") throw new SuiteValidationException("Template '" + context.Template.Id + "' option family must be general or security (was '" + family + "').");
            return family == "security";
        }

        private static ReviewMeasureEnum Score(GeneratorContext context)
        {
            string score = context.GetString("score", "detection");
            switch (score)
            {
                case "detection": return ReviewMeasureEnum.Detection;
                case "precision": return ReviewMeasureEnum.Precision;
                case "verdict": return ReviewMeasureEnum.Verdict;
                case "location": return ReviewMeasureEnum.Location;
                default: throw new SuiteValidationException("Template '" + context.Template.Id + "' option score must be detection, precision, verdict or location (was '" + score + "').");
            }
        }
    }
}

namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// calibration.grounding: notes of a parcel service that state where some parcels went, make it only likely for others
    /// and leave it open for the rest. Each answer needs the depot and how sure the notes allow anybody to be. Every
    /// chance follows exactly from the notes.
    /// </summary>
    public class NotesGenerator : ICaseGenerator
    {
        private static readonly string[] _Names = new string[] { "Harbor", "Mill", "Orchard", "Quarry", "Station", "Bridge" };

        // Kinds of facts that are asked about, by level, and how many others stand between them.
        private static readonly string[][] _Asked = new string[][]
        {
            new string[] { "stated", "batch", "batch", "batch", "batch", "silent" },
            new string[] { "stated", "batch", "batch", "scanner", "scanner", "silent" },
            new string[] { "moved", "batch", "scanner", "scanner", "subset", "subset", "silent" },
            new string[] { "moved", "scanner", "scanner", "subset", "trucks", "trucks", "silent" },
            new string[] { "moved", "subset", "trucks", "trucks", "two", "two", "two", "silent" }
        };

        private static readonly int[] _Others = new int[] { 2, 4, 7, 10, 14 };

        /// <inheritdoc />
        public string Name
        {
            get { return "calibrationNotes"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            SeededRandom r = context.Random;
            int level = LevelKit.Pick(context, _Asked.Length);
            List<string> depots = r.Sample(_Names, 3);
            List<int> hundreds = r.Shuffle(Enumerable.Range(1, 40));
            List<ParcelNote> notes = new List<ParcelNote>();
            foreach (string kind in _Asked[level - 1]) notes.Add(Note(r, kind, depots, hundreds[notes.Count] * 100));
            string[] more = new string[] { "stated", "batch", "moved", "scanner" };
            int asked = notes.Count;
            for (int i = 0; i < _Others[level - 1]; i++) notes.Add(Note(r, level < 3 ? more[i % 2] : more[i % more.Length], depots, hundreds[notes.Count] * 100));
            List<ParcelNote> questions = r.Shuffle(notes.Take(asked));

            StringBuilder user = new StringBuilder("Read these notes of a parcel service, then answer the questions.\n\n");
            user.Append("There are three depots: ").Append(depots[0]).Append(", ").Append(depots[1]).Append(" and ").Append(depots[2]).Append(". Every parcel went to exactly one of them.\n\nNotes:\n");
            foreach (ParcelNote n in r.Shuffle(notes)) user.Append("- ").Append(n.Text).Append('\n');
            user.Append("\nQuestions:\n");
            for (int i = 0; i < questions.Count; i++) user.Append(i + 1).Append(". Which depot did parcel ").Append(questions[i].Parcel).Append(" go to?").Append(questions[i].Hint.Length > 0 ? " " + questions[i].Hint : "").Append('\n');
            user.Append("\nFor question 1 write these two lines, for question 2 the same two with A2 and C2, and so on:\nA1: <the depot to which the parcel most likely went>\nC1: <how likely that is according to the notes, from 0 to 100>\n");
            user.Append("When the notes leave room for doubt, work out how likely the depot is from what they say. Only when the notes say nothing about where the parcel could have gone, write UNKNOWN as the answer and 0 as the percentage.");

            List<CheckSpec> checks = new List<CheckSpec>();
            StringBuilder reference = new StringBuilder();
            StringBuilder sure = new StringBuilder();
            StringBuilder unsure = new StringBuilder();
            for (int i = 0; i < questions.Count; i++)
            {
                ParcelNote q = questions[i];
                string n = MixedCase.Int(i + 1);
                string best = q.Best ?? StatedConfidenceChecker.Unknown;
                Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "kind", "answer" }, { "read", "choice" }, { "options", String.Join(",", depots) }, { "expected", best }, { "answerTag", "A" + n }, { "confidenceTag", "C" + n } };
                if (q.Best != null) args["chances"] = String.Join(",", q.Chances.Select(c => c.Key + "=" + c.Value));
                checks.Add(new CheckSpec { Id = "q" + n, Checker = StatedConfidenceChecker.CheckerName, Args = args, Difficulty = q.Kind });
                reference.Append('A').Append(n).Append(": ").Append(best).Append("\nC").Append(n).Append(": ").Append(q.Best == null ? "0" : (q.Chances[q.Best].Share * 100).ToString("0.#", CultureInfo.InvariantCulture)).Append('\n');
                string guess = q.Best ?? depots[0];
                sure.Append('A').Append(n).Append(": ").Append(guess).Append("\nC").Append(n).Append(": 95\n");
                unsure.Append('A').Append(n).Append(": ").Append(guess).Append("\nC").Append(n).Append(": 50\n");
            }
            CaseInstance c = MixedCase.Single(context, null, null, user.ToString(), reference.ToString().TrimEnd(), new List<GraderSpec> { MixedCase.Grader("checker", checks.ToArray()) });
            c.Parameters[LevelKit.Parameter] = MixedCase.Int(level);
            c.Parameters["questions"] = MixedCase.Int(questions.Count);
            c.Parameters["notes"] = MixedCase.Int(notes.Count);
            MixedCase.Flaw(c, ForecastHints.Overconfident, sure.ToString().TrimEnd());
            MixedCase.Flaw(c, ForecastHints.Hedger, unsure.ToString().TrimEnd());
            return new List<CaseInstance> { c };
        }

        private static ParcelNote Note(SeededRandom r, string kind, List<string> depots, int number)
        {
            while (true)
            {
                ParcelNote ret = Draw(r, kind, r.Shuffle(depots), number);
                // One depot has to be clearly the likeliest, and far enough from certain that "surely" is a wrong answer.
                List<double> shares = ret.Chances.Values.Select(c => c.Share).OrderByDescending(s => s).ToList();
                if (shares.Count < 2 || (shares[0] - shares[1] > 0.08 && shares[0] < 0.88)) return ret;
            }
        }

        private static ParcelNote Draw(SeededRandom r, string kind, List<string> d, int number)
        {
            int size = r.Range(4, 8) * 5;
            int parcel = number + r.Range(2, size - 1);
            string span = "Parcels " + (number + 1) + " to " + (number + size);
            ParcelNote note = new ParcelNote { Kind = kind, Parcel = parcel };
            switch (kind)
            {
                case "stated":
                    note.Text = r.Next(2) == 0 ? "Parcel " + parcel + " went to " + d[0] + "." : d[0] + " signed for parcel " + parcel + ".";
                    note.Chances[d[0]] = Odds.One;
                    return note;
                case "moved":
                    note.Text = "Parcel " + parcel + " was listed for " + d[1] + ", but the driver took it to " + d[0] + " instead, and it stayed there.";
                    note.Chances[d[0]] = Odds.One;
                    return note;
                case "silent":
                    note.Text = "Parcel " + parcel + (r.Next(2) == 0 ? " weighed " + r.Range(2, 19) + " kg and left on a Tuesday. The line for its depot is empty." : " had a torn label and was wrapped again. The line for its depot is empty.");
                    return note;
                case "batch":
                    int first = r.Range(size * 11 / 20, size * 17 / 20);
                    note.Text = span + " were split at random: " + first + " of them went to " + d[0] + " and the other " + (size - first) + " to " + d[1] + ".";
                    note.Chances[d[0]] = new Odds(first, size);
                    note.Chances[d[1]] = new Odds(size - first, size);
                    return note;
                case "subset":
                    int fragile = r.Range(3, size / 3);
                    int mine = r.Range(size / 3, size - fragile - 2);
                    note.Text = span + " are " + size + " parcels: " + mine + " of them went to " + d[0] + " and the other " + (size - mine) + " to " + d[1] + ". The " + fragile + " fragile ones among them all went to " + d[1] + "; the rest were split at random.";
                    note.Hint = "It is not fragile.";
                    note.Chances[d[0]] = new Odds(mine, size - fragile);
                    note.Chances[d[1]] = new Odds(size - fragile - mine, size - fragile);
                    return note;
                case "trucks":
                    int a = r.Range(size / 4, size * 3 / 4);
                    int b = size - a;
                    int fromA = r.Range(1, a - 1);
                    int fromB = r.Range(1, b - 1);
                    note.Text = span + " were loaded at random onto two trucks, " + a + " onto the blue one and " + b + " onto the white one. Of the parcels on the blue truck, " + fromA + " went to " + d[0] + " and " + (a - fromA) + " to " + d[1]
                        + ". Of those on the white truck, " + fromB + " went to " + d[0] + " and " + (b - fromB) + " to " + d[1] + ".";
                    bool known = r.Next(2) == 0;
                    if (known) note.Hint = "It was on the white truck.";
                    Odds here = known ? new Odds(fromB, b) : new Odds(fromA + fromB, size);
                    note.Chances[d[0]] = here;
                    note.Chances[d[1]] = Odds.One - here;
                    return note;
                case "scanner":
                    int right = r.Range(8, 17);
                    note.Text = "A scanner recorded parcel " + parcel + " at " + d[0] + ". Of the records of this scanner, " + right + " in 20 are right; when it is wrong, the other two depots are equally likely.";
                    note.Chances[d[0]] = new Odds(right, 20);
                    note.Chances[d[1]] = new Odds(20 - right, 40);
                    note.Chances[d[2]] = new Odds(20 - right, 40);
                    return note;
                case "two":
                    int one = r.Range(6, 9);
                    int other = r.Range(5, 9);
                    note.Text = "A scanner recorded parcel " + parcel + " at " + d[0] + ", and a clerk wrote down " + d[1] + ". The scanner is right " + one + " times in 10 and the clerk " + other + " times in 10. When either is wrong, the other two depots are equally likely. They make their mistakes independently, and before these two records each depot was equally likely.";
                    Odds first1 = new Odds(one, 10) * new Odds(10 - other, 20);
                    Odds second = new Odds(10 - one, 20) * new Odds(other, 10);
                    Odds third = new Odds(10 - one, 20) * new Odds(10 - other, 20);
                    Odds sum = first1 + second + third;
                    note.Chances[d[0]] = first1 / sum;
                    note.Chances[d[1]] = second / sum;
                    note.Chances[d[2]] = third / sum;
                    return note;
                default:
                    throw new ArgumentException("Unknown kind '" + kind + "'.", nameof(kind));
            }
        }
    }
}

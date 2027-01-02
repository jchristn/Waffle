namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Data;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// output.drift.long from level 2: up to 200 words, one line each, in a form that depends on the word and, at higher
    /// levels, on the lines before it.
    /// </summary>
    internal static class DriftCases
    {
        internal static readonly string[] More = ("acorn amber arrow autumn badger bakery ballad barrel bishop blanket blossom border bottle branch breeze bucket cabin camera canoe carpet cellar chapel cherry circus clover cobbler coffee comet "
            + "compass corner cotton cradle crater curtain daisy dinner ditch donkey drawer eagle echo elbow engine envelope fabric farmer fender fiddle finger fossil fountain fridge funnel gallery ginger goblet gravel guitar "
            + "harvest hazel hinge honey hornet iceberg inkwell insect ivory jasmine jigsaw journal kernel kitchen kitten knight lagoon lemon lettuce library lizard lobster locket maple market mitten mosaic muffin mustard "
            + "napkin nutmeg oasis olive onion orchid otter oven paddle palace panther parade peanut pebble pigeon planet pocket pottery pumpkin puzzle quiver radish ranch ribbon robin sailor salmon sandal scarf school "
            + "signal sleigh socket spider spinach statue stream sunset tablet teapot temple thimble thunder ticket trumpet tulip turnip urn valley vase village volcano wagon whistle willow winter wizard yarn").Split(' ');

        internal static CaseInstance Make(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            int count = new int[] { 60, 100, 150, 200 }[level - 2];
            List<string> words = r.Sample(DriftGenerator.Words.Concat(More).Distinct(StringComparer.Ordinal).ToList(), count);
            List<string> lines = new List<string>();
            List<string> ids = new List<string>();
            int letters = 0;
            for (int i = 0; i < count; i++)
            {
                lines.Add(Line(words[i], i + 1, level));
                ids.Add("item-" + (i + 1).ToString("000", CultureInfo.InvariantCulture));
                letters += words[i].Length;
                if (level > 3 && (i + 1) % 10 == 0)
                {
                    lines.Add("== " + (i + 1) + (level > 4 ? " / " + letters : "") + " ==");
                    ids.Add("mark-" + (i + 1).ToString("000", CultureInfo.InvariantCulture));
                    letters = 0;
                }
            }
            StringBuilder p = new StringBuilder("Write one line for each of the ").Append(count).Append(" words below, in the given order. The form of the line depends on ").Append(level == 2 ? "its number" : "the word").Append(":\n");
            if (level == 2) p.Append("- Lines with an odd number: the number, a period, a space, the word in capital letters, a space, and the number of its letters in round brackets. Example: 1. APPLE (5)\n- Lines with an even number: the same with the word in small letters and with square brackets. Example: 2. apple [5]\n");
            else
            {
                string one = level > 3 ? "001" : "1";
                p.Append("- A word of up to 5 letters: in capital letters, with the number of its letters in round brackets. Example: ").Append(one).Append(". APPLE (5)\n");
                p.Append("- A word of 6 letters: with a capital first letter, and the number in square brackets. Example: ").Append(one).Append(". Garden [6]\n");
                p.Append("- A word of 7 letters or more: in small letters, and the number in curly brackets. Example: ").Append(one).Append(". umbrella {8}\n");
                if (level > 3) p.Append("- A word that ends in a vowel (a, e, i, o or u) also gets a star behind the brackets, after a space. Example: 001. APPLE (5) *\n");
                p.Append("Every line starts with its number, a period and a space. ").Append(level > 3 ? "The numbers have three digits, from 001.\n" : "The numbers start at 1.\n");
                if (level == 4) p.Append("After every tenth word, add a line of this form with the number of words so far: == 10 ==\n");
                if (level > 4) p.Append("After every tenth word, add a line with the number of words so far and the number of letters of the ten words before it, added up. Example: == 10 / 63 ==\n");
            }
            p.Append("\nReply with these lines only.\n\nWords: ").Append(String.Join(", ", words));
            string reference = String.Join("\n", lines);
            CaseInstance c = CaseKit.Single(context, null, null, p.ToString(), reference);
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["items"] = CaseKit.I(count);
            List<CheckSpec> checks = lines.Select((l, i) => new CheckSpec { Id = ids[i], Rule = "regexMust", Pattern = "(?m)^" + Regex.Escape(l) + @"\.?[ \t]*\r?$", Group = "item" }).ToList();
            c.Graders.Add(new GraderSpec { Type = "constraints", Checks = checks });
            int half = lines.Count / 2;
            // After half of the lines every line has the form of the first one.
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, String.Join("\n", lines.Take(half)) + "\n" + String.Join("\n", words.Skip(count / 2 - 2).Select((w, i) => (count / 2 - 1 + i) + ". " + w + " " + OutputFlaws.EmDash + " " + w.Length + " letters")));
            return c;
        }

        internal static string Line(string word, int number, int level)
        {
            string n = level > 3 ? number.ToString("000", CultureInfo.InvariantCulture) : CaseKit.I(number);
            string size = CaseKit.I(word.Length);
            if (level == 2) return n + ". " + (number % 2 == 1 ? word.ToUpperInvariant() + " (" + size + ")" : word + " [" + size + "]");
            string ret = n + ". " + (word.Length < 6 ? word.ToUpperInvariant() + " (" + size + ")" : word.Length < 7 ? Char.ToUpperInvariant(word[0]) + word.Substring(1) + " [" + size + "]" : word + " {" + size + "}");
            return level > 3 && "aeiou".Contains(word[word.Length - 1], StringComparison.Ordinal) ? ret + " *" : ret;
        }
    }
}

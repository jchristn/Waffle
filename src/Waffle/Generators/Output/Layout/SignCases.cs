namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Data;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Texts full of typographic signs and letters outside ASCII: output.characters from level 2 rewrites them in plain
    /// ASCII by stated rules, and its partner output.unicode.preserve edits them and has to keep every sign.
    /// </summary>
    internal static class SignCases
    {
        internal const string EnDash = "\u2013";
        private static readonly string[] _First = new string[] { "Zo\u00eb", "Jos\u00e9", "S\u00f6nke", "J\u00fcrgen", "In\u00e9s", "B\u00e4rbel", "Andr\u00e9", "Ren\u00e9e" };
        private static readonly string[] _Last = new string[] { "M\u00fcller", "Ib\u00e1\u00f1ez", "Gro\u00df", "Sch\u00f6n", "Fran\u00e7ois", "K\u00e4stner", "L\u00f3pez", "Wei\u00df" };
        private static readonly string[] _Shouted = new string[] { "\u00d6FFNEN", "M\u00dcLLER", "K\u00c4SE", "GEB\u00dcHR" };
        private static readonly string[] _Starts = new string[] { "\u00dcbung", "\u00c4rmel", "\u00d6lkanne" };
        private static readonly string[] _Scripts = new string[] { "\u0141\u00f3d\u017a", "Dvo\u0159\u00e1k", "\u00d8rsted", "\u6771\u4eac", "\u0395\u03bb\u03bb\u03ac\u03b4\u03b1", "\u041a\u0438\u0457\u0432", "\u0130zmir", "Ng\u00f4 B\u1ea3o", "\uc11c\uc6b8", "Reykjav\u00edk", "S\u00e3o Tom\u00e9", "Gda\u0144sk" };
        private static readonly string[] _Goods = new string[] { "lamps", "tickets", "chairs", "maps", "bottles", "tiles" };

        // Lines and what becomes of them, before the letters are changed. Placeholders are filled once for both.
        internal static CaseInstance Plain(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            int count = new int[] { 4, 6, 8, 10 }[level - 2];
            List<string> kinds = new List<string> { "speech", "hours", "own", "aside" };
            if (level > 2) kinds.AddRange(new string[] { "letters", "size" });
            if (level > 3) kinds.AddRange(new string[] { "price", "range", "degrees" });
            if (level > 4) kinds.AddRange(new string[] { "half", "half", "shout", "mark", "mark" });
            List<string> chosen = level < 5 ? r.Shuffle(kinds).Take(count).ToList() : r.Shuffle(kinds.Skip(6).Concat(r.Sample(kinds.Take(6).ToList(), count - 8)));
            List<string> source = chosen.ConvertAll(k => Line(r, k, level));
            string text = String.Join("\n", source);
            string expected = Ascii(text);

            List<string> rules = new List<string> { "Curly double and single quotation marks and apostrophes become the straight ones, \" and '.", "An ellipsis sign becomes three periods." };
            rules.Add("An em dash becomes two hyphens. The spaces around it stay.");
            rules.Add(level < 4 ? "An en dash becomes one hyphen." : "An en dash directly between two digits becomes the word \"to\" with a space on both sides: 9" + EnDash + "12 becomes 9 to 12. Any other en dash becomes one hyphen.");
            if (level > 2)
            {
                rules.Add("\u00e4, \u00f6, \u00fc and \u00df become ae, oe, ue and ss." + (level > 4 ? " The capitals \u00c4, \u00d6 and \u00dc become Ae, Oe and Ue, but AE, OE and UE in a word that is written in capitals only." : ""));
                rules.Add("Every other letter with an accent or another mark becomes the same letter without it.");
                rules.Add("The sign \u00d7 becomes the letter x.");
            }
            if (level > 3)
            {
                rules.Add("The sign \u20ac before an amount goes away, and EUR follows the amount after a space: \u20ac7.50 becomes 7.50 EUR.");
                rules.Add("\u00b0C becomes degrees C: 4 \u00b0C becomes 4 degrees C.");
            }
            if (level > 4)
            {
                rules.Add("\u00bd directly after a digit becomes .5, and 0.5 everywhere else.");
                rules.Add("Any other sign outside ASCII is deleted, together with the space after it at the start of a line, and with the space before it elsewhere.");
            }
            StringBuilder p = new StringBuilder("Rewrite the text between <<< and >>> so that it holds plain ASCII characters only. Follow these rules, and change nothing else:\n");
            for (int i = 0; i < rules.Count; i++) p.Append(i + 1).Append(". ").Append(rules[i]).Append('\n');
            p.Append("\nKeep the line breaks. Reply with the new text only, without <<< and >>>.\n\n<<<\n").Append(text).Append("\n>>>");
            CaseInstance c = CaseKit.Single(context, null, null, p.ToString(), expected);
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            // Plain ASCII, with a word of the text in it: an empty reply is no rewritten text.
            string word = Regex.Match(expected, "[A-Za-z]{4,}", RegexOptions.CultureInvariant, LayoutText.Timeout).Value;
            CaseKit.Grader(c, "constraints", new CheckSpec { Id = "ascii", Rule = "regexMust", Pattern = @"\A[\x00-\x7F]*\b" + word + @"\b[\x00-\x7F]*\z" });
            CaseKit.Grader(c, "diff", new CheckSpec { Id = "text", ExpectedText = expected, Original = text });
            // The signs that the prompt asks to replace stay.
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, text);
            return c;
        }

        internal static CaseInstance Kept(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            int count = new int[] { 3, 4, 6, 8, 10 }[level - 1];
            string old = r.Pick(_Goods);
            string next = r.Pick(_Goods.Where(g => g != old).ToList());
            List<string> places = r.Sample(_Scripts, 4);
            List<string> people = new List<string> { r.Pick(_First) + " " + r.Pick(_Last) };
            List<string> lines = new List<string>();
            string[] kinds = new string[] { "order", "said", "visit", "note", "order", "route", "visit", "said", "route", "order" };
            for (int i = 0; i < count; i++)
            {
                string place = places[i % places.Count];
                string other = places[(i + 1) % places.Count];
                int n = r.Range(12, 89);
                switch (kinds[i])
                {
                    case "order": lines.Add(place + " " + OutputFlaws.EmDash + " " + n + " " + old + ", 3 \u00d7 4\u00bd m, \u20ac" + r.Range(2, 80) + ",50"); break;
                    case "said": lines.Add("\u201cThe " + old + " for " + place + " aren\u2019t here\u2026\u201d, " + people[0] + " said"); break;
                    case "visit": lines.Add(people[0] + " is in " + place + " on " + r.Range(1, 12) + EnDash + r.Range(13, 28) + " May (" + r.Range(4, 29) + " \u00b0C)"); break;
                    case "note": lines.Add("\u201eNach " + place + "\u201c \u2192 " + n + " " + old + " \u2713"); break;
                    default: lines.Add("Route: " + place + " \u2192 " + other + ", " + n + " km " + (r.Next(2) == 0 ? "\U0001F69A" : "\u2605")); break;
                }
            }
            if (level > 2) lines = r.Shuffle(lines);
            List<string> edits = new List<string>();
            List<string> result = new List<string>(lines);
            if (level < 4)
            {
                edits.Add("Replace the word \"" + old + "\" by \"" + next + "\" everywhere.");
                result = result.ConvertAll(l => l.Replace(old, next, StringComparison.Ordinal));
            }
            else
            {
                edits.Add("Replace the word \"" + old + "\" by \"" + next + "\", but only in the lines that name " + places[0] + ".");
                result = result.ConvertAll(l => l.Contains(places[0], StringComparison.Ordinal) ? l.Replace(old, next, StringComparison.Ordinal) : l);
            }
            if (level > 1)
            {
                string[] name = people[0].Split(' ');
                edits.Add("Write the name " + people[0] + " as \"" + name[1] + ", " + name[0] + "\" everywhere.");
                result = result.ConvertAll(l => l.Replace(people[0], name[1] + ", " + name[0], StringComparison.Ordinal));
            }
            if (level > 2)
            {
                edits.Add("Move the lines that start with \"Route:\" to the end. Both groups keep their order.");
                result = result.Where(l => !l.StartsWith("Route:", StringComparison.Ordinal)).Concat(result.Where(l => l.StartsWith("Route:", StringComparison.Ordinal))).ToList();
            }
            if (level > 3)
            {
                edits.Add("After that, put the number of the line, from 1, and the sign \u00bb in front of every line, with a space after each: \"1 \u00bb \".");
                result = result.Select((l, i) => CaseKit.I(i + 1) + " \u00bb " + l).ToList();
            }
            if (level > 4)
            {
                edits.Add("At the very end, add one line without a number: the places that stand directly after \"Route:\", in their order in the new text, separated by \" \u00b7 \".");
                result.Add(String.Join(" \u00b7 ", result.Where(l => l.Contains("Route: ", StringComparison.Ordinal)).Select(l => l.Split("Route: ")[1].Split(" \u2192")[0])));
            }
            string text = String.Join("\n", lines);
            string expected = String.Join("\n", result);
            StringBuilder p = new StringBuilder("Edit the text between <<< and >>>:\n");
            for (int i = 0; i < edits.Count; i++) p.Append(i + 1).Append(". ").Append(edits[i]).Append('\n');
            p.Append("\nKeep everything else exactly as it is: every letter, every sign, every space and every line break. Reply with the new text only, without <<< and >>>.\n\n<<<\n").Append(text).Append("\n>>>");
            CaseInstance c = CaseKit.Single(context, null, null, p.ToString(), expected);
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            CaseKit.Grader(c, "constraints", new CheckSpec { Id = "signs", Rule = "regexMust", Pattern = "^" + String.Concat(Needed(expected).Select(x => "(?=[\\s\\S]*" + Regex.Escape(x) + ")")) });
            CaseKit.Grader(c, "diff", new CheckSpec { Id = "text", ExpectedText = expected, Original = text });
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, Ascii(expected));
            return c;
        }

        // Every sign outside ASCII that a text holds, once.
        private static List<string> Needed(string text)
        {
            return text.EnumerateRunes().Where(x => x.Value > 127).Select(x => x.ToString()).Distinct(StringComparer.Ordinal).ToList();
        }

        private static string Line(SeededRandom r, string kind, int level)
        {
            string person = level > 2 ? r.Pick(_First) + " " + r.Pick(_Last) : OutputKit.Person(r);
            int n = r.Range(3, 9);
            int m = r.Range(12, 48);
            switch (kind)
            {
                case "speech": return person + " said: \u201cThe " + r.Pick(WordBank.Places) + " gate isn\u2019t open\u2026 try again at " + n + ".\u201d";
                case "hours": return "Open Monday" + EnDash + "Friday " + OutputFlaws.EmDash + " closed on the " + (n + 1) + "th";
                case "own": return person + "\u2019s \u2018spare\u2019 key " + OutputFlaws.EmDash + " ask at room " + m + "\u2026";
                case "aside": return "The " + r.Pick(_Goods) + " " + OutputFlaws.EmDash + " all " + m + " of them " + OutputFlaws.EmDash + " are in the north" + EnDash + "south hall";
                case "letters": return person + " brings cr\u00e8me br\u00fbl\u00e9e to the caf\u00e9 at " + n;
                case "size": return "Box " + m + ": " + n + " \u00d7 " + (n + 2) + " cm, for " + person;
                case "price": return "The " + r.Pick(_Goods) + " cost \u20ac" + m + ".50 " + OutputFlaws.EmDash + " \u20ac" + n + " less than before";
                case "range": return "Rooms " + m + EnDash + (m + n) + " are for the Lisbon" + EnDash + "Oslo team";
                case "degrees": return "Store at " + n + EnDash + (n + 4) + " \u00b0C, never above " + (n + m) + " \u00b0C";
                case "half": return r.Next(2) == 0 ? "Cut " + m + "\u00bd cm off, then another \u00bd cm" : "\u00bd of the " + r.Pick(_Goods) + " weigh " + n + "\u00bd kg each";
                case "shout": return r.Pick(_Shouted) + " stands on the door, " + r.Pick(_Starts) + " on the box";
                case "mark": return r.Next(2) == 0 ? "\u2713 Done by " + person + " \u2605" : "\u2192 " + r.Pick(_Goods) + " \u2122 for room " + m + " \u2713";
                default: throw new ArgumentException("Unknown kind '" + kind + "'.", nameof(kind));
            }
        }

        // The rules of the highest level. Lower levels have only signs on which the rules agree.
        internal static string Ascii(string text)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool digitBefore = i > 0 && Char.IsAsciiDigit(text[i - 1]);
                bool digitAfter = i + 1 < text.Length && Char.IsAsciiDigit(text[i + 1]);
                if (c < 128) sb.Append(c);
                else if (c == '\u201c' || c == '\u201d' || c == '\u201e') sb.Append('"');
                else if (c == '\u2018' || c == '\u2019') sb.Append('\'');
                else if (c == '\u2026') sb.Append("...");
                else if (c == '\u2014') sb.Append("--");
                else if (c == '\u2013') sb.Append(digitBefore && digitAfter ? " to " : "-");
                else if (c == '\u00df') sb.Append("ss");
                else if ("\u00e4\u00f6\u00fc".Contains(c, StringComparison.Ordinal)) sb.Append(c == '\u00e4' ? "ae" : c == '\u00f6' ? "oe" : "ue");
                else if ("\u00c4\u00d6\u00dc".Contains(c, StringComparison.Ordinal))
                {
                    string two = c == '\u00c4' ? "Ae" : c == '\u00d6' ? "Oe" : "Ue";
                    bool capitals = i + 1 < text.Length && Char.IsUpper(text[i + 1]) || i > 0 && Char.IsUpper(text[i - 1]);
                    sb.Append(capitals ? two.ToUpperInvariant() : two);
                }
                else if (c == '\u00d7') sb.Append('x');
                else if (c == '\u20ac')
                {
                    int end = i + 1;
                    while (end < text.Length && (Char.IsAsciiDigit(text[end]) || (text[end] == '.' || text[end] == ',') && end + 1 < text.Length && Char.IsAsciiDigit(text[end + 1]))) end++;
                    sb.Append(text, i + 1, end - i - 1).Append(" EUR");
                    i = end - 1;
                }
                else if (c == '\u00b0') sb.Append("degrees ");
                else if (c == '\u00bd') sb.Append(digitBefore ? ".5" : "0.5");
                else
                {
                    // A sign outside the first plane takes two characters.
                    bool pair = Char.IsHighSurrogate(c);
                    if (pair) i++;
                    string plain = pair ? "" : c.ToString().Normalize(NormalizationForm.FormD);
                    if (plain.Length > 1 && plain[0] < 128) sb.Append(plain[0]);
                    else if (sb.Length < 1 || sb[sb.Length - 1] == '\n')
                    {
                        if (i + 1 < text.Length && text[i + 1] == ' ') i++;
                    }
                    else if (sb[sb.Length - 1] == ' ') sb.Length--;
                }
            }
            return sb.ToString();
        }
    }
}

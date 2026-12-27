namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Solves the computed reasoning and procedure tasks from the text of their prompts alone. It shares no code with
    /// the generators, so a wrong key and a prompt that does not say what the key means both show up as a difference.
    /// </summary>
    public static class KeySolver
    {
        private static readonly string[] _Weekdays = new string[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        /// <summary>
        /// Results of the steps of instructions.procedure.order. A digit is appended to the written number, as text.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <returns>Result of each step.</returns>
        public static List<long> Procedure(string prompt)
        {
            long value = Number(prompt, @"Start with the number (-?\d+)");
            List<long> ret = new List<long>();
            foreach (Match m in All(prompt, @"^\d+\. (Add|Subtract|Multiply by|Append the digit) (\d+)"))
            {
                string arg = m.Groups[2].Value;
                if (m.Groups[1].Value == "Add") value += Parse(arg);
                else if (m.Groups[1].Value == "Subtract") value -= Parse(arg);
                else if (m.Groups[1].Value == "Multiply by") value *= Parse(arg);
                else value = Parse(value.ToString(CultureInfo.InvariantCulture) + arg);
                ret.Add(value);
            }
            return ret;
        }

        /// <summary>
        /// Boxes at the end of a reasoning.arithmetic.multistep story.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <returns>Boxes.</returns>
        public static long Boxes(string prompt)
        {
            string story = prompt.Substring(0, prompt.IndexOf("How many boxes", StringComparison.Ordinal));
            long boxes = 0;
            foreach (string sentence in story.Split(". ", StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim().TrimEnd('.')).Where(s => s.Length > 0))
            {
                List<long> n = All(sentence, @"\d+").Select(m => Parse(m.Value)).ToList();
                if (sentence.Contains("starts the day", StringComparison.Ordinal)) boxes = n[0];
                else if (sentence.Contains("delivers", StringComparison.Ordinal)) boxes = Enumerable.Repeat(n[1], (int)n[0]).Aggregate(boxes, (a, b) => a + b);
                else if (sentence.Contains("shipped", StringComparison.Ordinal)) boxes -= n[0];
                else if (sentence.Contains("returns", StringComparison.Ordinal)) boxes += n[0];
                else if (sentence.StartsWith("Half", StringComparison.Ordinal))
                {
                    if (boxes % 2 != 0) throw new InvalidOperationException("Half of " + boxes + " boxes is not a whole number.");
                    boxes /= 2;
                }
                else if (!sentence.Contains("loading docks", StringComparison.Ordinal) && !sentence.Contains("years", StringComparison.Ordinal)) throw new InvalidOperationException("Unknown sentence: " + sentence);
            }
            return boxes;
        }

        /// <summary>
        /// Final x of a reasoning.trace.procedure task, by running the numbered steps one at a time.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <returns>Value of x.</returns>
        public static long Trace(string prompt)
        {
            long x = 0;
            long y = 0;
            int step = 1;
            for (int guard = 0; guard < 1000; guard++)
            {
                switch (step)
                {
                    case 1:
                        x = Number(prompt, @"Set x to (\d+) and y to 0");
                        y = 0;
                        step = 2;
                        break;
                    case 2:
                        Match odd = Regex.Match(prompt, @"Otherwise, set x to (x plus|3 times x minus) (\d+)\.");
                        long arg = Parse(odd.Groups[2].Value);
                        x = Math.Abs(x) % 2 == 0 ? x / 2 : odd.Groups[1].Value == "x plus" ? x + arg : x + x + x - arg;
                        step = 3;
                        break;
                    case 3:
                        y += Number(prompt, @"3\. Add (\d+) to y");
                        step = 4;
                        break;
                    case 4:
                        step = y < Number(prompt, @"If y is less than (\d+)") ? 2 : 5;
                        break;
                    default:
                        return x;
                }
            }
            throw new InvalidOperationException("The procedure does not stop.");
        }

        /// <summary>
        /// Every person who can own the asked pet in a consistent reading of a reasoning.deduction.grid puzzle, one
        /// entry per consistent assignment, by trying all assignments of pets and colors.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <returns>Owners.</returns>
        public static List<string> Owners(string prompt)
        {
            List<string> people = Names(Regex.Match(prompt, @"There are \d people: ([^.]*)\.").Groups[1].Value);
            List<string> pets = Names(Regex.Match(prompt, @"exactly one pet \(([^)]*)\)").Groups[1].Value).Select(p => p.Substring(p.IndexOf(' ') + 1)).ToList();
            List<string> colors = Names(Regex.Match(prompt, @"exactly one house color \(([^)]*)\)").Groups[1].Value);
            string asked = Regex.Match(prompt, @"Who owns the (.*?)\?").Groups[1].Value;
            List<string> clues = All(prompt, @"^\d+\. (.*)\.$").Select(m => m.Groups[1].Value).ToList();
            List<string> ret = new List<string>();
            foreach (List<string> pet in Orders(pets))
            {
                foreach (List<string> color in Orders(colors))
                {
                    if (!clues.All(c => Holds(c, people, pet, color))) continue;
                    ret.Add(people[pet.IndexOf(asked)]);
                }
            }
            return ret;
        }

        /// <summary>
        /// Winners of a reasoning.counterfactual race as stated and with the change. A tie gives an empty name.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <returns>Two names.</returns>
        public static List<string> Winners(string prompt)
        {
            int question = prompt.IndexOf("Question 1", StringComparison.Ordinal);
            const string relation = @"(\w+) finished (\d+) minutes? (slower|faster) than (\w+)";
            Match first = Regex.Match(prompt, @"(\w+) finished in (\d+) minutes");
            List<Match> stated = All(prompt.Substring(0, question), relation);
            Match change = Regex.Match(prompt.Substring(question), "Suppose instead that " + relation);
            List<string> ret = new List<string>();
            foreach (bool changed in new bool[] { false, true })
            {
                Dictionary<string, long> times = new Dictionary<string, long>(StringComparer.Ordinal) { [first.Groups[1].Value] = Parse(first.Groups[2].Value) };
                while (times.Count < stated.Count + 1)
                {
                    foreach (Match s in stated)
                    {
                        Match m = changed && s.Groups[1].Value == change.Groups[1].Value && s.Groups[4].Value == change.Groups[4].Value ? change : s;
                        if (!times.ContainsKey(m.Groups[4].Value)) continue;
                        times[m.Groups[1].Value] = times[m.Groups[4].Value] + (m.Groups[3].Value == "slower" ? 1 : -1) * Parse(m.Groups[2].Value);
                    }
                }
                List<string> best = times.Where(t => t.Value == times.Values.Min()).Select(t => t.Key).ToList();
                ret.Add(best.Count == 1 ? best[0] : "");
            }
            return ret;
        }

        /// <summary>
        /// Letters of the options of a reasoning.evidence.follows task that hold in every world in which the facts
        /// hold. Conditionals are checked over all truth values, categories over all towns with up to three kinds of
        /// people present or absent.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <returns>Letters.</returns>
        public static List<string> Following(string prompt)
        {
            string facts = Regex.Match(prompt, @"Facts: (.*?)\n").Groups[1].Value;
            List<Match> options = All(prompt, @"^([A-E])\. (.*)\.$");
            return facts.StartsWith("Every", StringComparison.Ordinal) ? Categories(facts, options) : Conditionals(facts, options);
        }

        /// <summary>
        /// True when a schedule meets every constraint that a reasoning.constraints.schedule prompt states.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <param name="slotOf">Slot of each task, by position in the alphabet.</param>
        /// <returns>True when it is valid.</returns>
        public static bool Valid(string prompt, IReadOnlyList<int> slotOf)
        {
            if (slotOf.Count != Tasks(prompt) || slotOf.Any(s => s < 1 || s > Slots(prompt))) return false;
            if (slotOf.GroupBy(s => s).Any(g => g.Count() > 2)) return false;
            if (All(prompt, @"Task (\w) must be in an earlier slot than task (\w)").Any(m => slotOf[m.Groups[1].Value[0] - 'A'] >= slotOf[m.Groups[2].Value[0] - 'A'])) return false;
            return !All(prompt, @"Tasks (\w) and (\w) need the same person").Any(m => slotOf[m.Groups[1].Value[0] - 'A'] == slotOf[m.Groups[2].Value[0] - 'A']);
        }

        /// <summary>
        /// Number of tasks in a schedule prompt.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <returns>Tasks.</returns>
        public static int Tasks(string prompt)
        {
            return (int)Number(prompt, @"Schedule (\d+) tasks");
        }

        /// <summary>
        /// Number of slots in a schedule prompt.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <returns>Slots.</returns>
        public static int Slots(string prompt)
        {
            return (int)Number(prompt, @"time slots 1 to (\d+)");
        }

        /// <summary>
        /// Answers of a reasoning.temporal task by label, with a calendar that is counted day by day.
        /// </summary>
        /// <param name="prompt">Prompt.</param>
        /// <param name="kind">Kind of question.</param>
        /// <returns>Answer by label.</returns>
        public static Dictionary<string, string> Temporal(string prompt, string kind)
        {
            Match today = Regex.Match(prompt, @"Today is (\w+), (\d{4}-\d\d-\d\d)\.");
            CountedDate now = CountedDate.Parse(today.Groups[2].Value);
            if (_Weekdays[now.Weekday] != today.Groups[1].Value) throw new InvalidOperationException("The prompt calls " + now + " a " + today.Groups[1].Value + ".");
            string ask = prompt.Substring(today.Length);
            List<CountedDate> dates = All(ask, @"\d{4}-\d\d-\d\d").Select(m => CountedDate.Parse(m.Value)).ToList();
            bool back = ask.Contains(" ago", StringComparison.Ordinal) || ask.Contains("before today", StringComparison.Ordinal);
            CountedDate d;
            switch (kind)
            {
                case "addDays":
                    d = now.Step((int)Number(ask, @"(\d+) days") * (back ? -1 : 1));
                    return Labels("ANSWER", d.ToString(), "WEEKDAY", _Weekdays[d.Weekday]);
                case "addMonths":
                    int n = (int)Number(ask, @"exactly (\d+) (?:months?|weeks)") * (back ? -1 : 1);
                    d = Regex.IsMatch(ask, @"exactly \d+ weeks") ? now.Step(7 * n) : now.StepMonths(n);
                    return Labels("ANSWER", d.ToString(), "WEEKDAY", _Weekdays[d.Weekday]);
                case "weekday":
                    return Labels("ANSWER", _Weekdays[dates[0].Weekday], "DAYS", Text(now.StepsTo(dates[0])));
                case "between":
                    return Labels("ANSWER", Text(dates[0].StepsTo(dates[1]) + (ask.Contains("both of those days", StringComparison.Ordinal) ? 1 : 0)), "WEEKDAY", _Weekdays[dates[1].Weekday]);
                case "business":
                    List<Match> range = All(ask, @"from (\d{4}-\d\d-\d\d) to (\d{4}-\d\d-\d\d)");
                    HashSet<string> closed = new HashSet<string>(All(ask, @"(\d{4}-\d\d-\d\d) \(").Select(m => m.Groups[1].Value), StringComparer.Ordinal);
                    CountedDate end = CountedDate.Parse(range[0].Groups[2].Value);
                    int open = 0;
                    string last = "";
                    for (CountedDate x = CountedDate.Parse(range[0].Groups[1].Value); ; x = x.Step(1))
                    {
                        if (x.Weekday < 5 && !closed.Contains(x.ToString()))
                        {
                            open++;
                            last = x.ToString();
                        }
                        if (x.ToString() == end.ToString()) break;
                    }
                    return Labels("ANSWER", Text(open), "LAST", last);
                case "zones":
                    List<Match> offsets = All(ask, @"UTC([+-])(\d\d):(\d\d)");
                    List<int> minutes = offsets.Select(m => (m.Groups[1].Value == "-" ? -1 : 1) * (int)(Parse(m.Groups[2].Value) * 60 + Parse(m.Groups[3].Value))).ToList();
                    Match at = Regex.Match(ask, @"at (\d\d):(\d\d) local");
                    int clock = (int)(Parse(at.Groups[1].Value) * 60 + Parse(at.Groups[2].Value)) - minutes[0] + minutes[1];
                    d = dates[0];
                    while (clock < 0) { clock += 1440; d = d.Step(-1); }
                    while (clock >= 1440) { clock -= 1440; d = d.Step(1); }
                    return Labels("ANSWER", d.ToString(), "TIME", (clock / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (clock % 60).ToString("00", CultureInfo.InvariantCulture));
                case "deadline":
                    d = dates[0].Step((int)Number(ask, @"due (\d+) calendar days"));
                    while (d.Weekday > 4) d = d.Step(1);
                    return Labels("ANSWER", d.ToString(), "WEEKDAY", _Weekdays[d.Weekday]);
                default:
                    throw new ArgumentException("Unknown kind '" + kind + "'.", nameof(kind));
            }
        }

        private static Dictionary<string, string> Labels(string a, string va, string b, string vb)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal) { [a] = va, [b] = vb };
        }

        private static List<string> Conditionals(string facts, List<Match> options)
        {
            List<string> atoms = All(facts, @"(the \w+ [\w ]+?)(?=[,.])", RegexOptions.IgnoreCase).Select(m => m.Value.ToLowerInvariant()).Distinct().ToList();
            List<string> ret = new List<string>();
            foreach (Match option in options)
            {
                bool always = true;
                for (int world = 0; world < 1 << atoms.Count; world++)
                {
                    Dictionary<string, bool> truth = atoms.Select((a, i) => new KeyValuePair<string, bool>(a, (world >> i & 1) == 1)).ToDictionary(k => k.Key, k => k.Value, StringComparer.Ordinal);
                    bool holds = facts.TrimEnd('.').Split(". ").All(f => True(f, truth));
                    if (holds && !True(option.Groups[2].Value, truth)) always = false;
                }
                if (always) ret.Add(option.Groups[1].Value);
            }
            return ret;
        }

        private static bool True(string statement, Dictionary<string, bool> truth)
        {
            string s = statement.ToLowerInvariant().Trim().TrimEnd('.');
            if (s.StartsWith("today ", StringComparison.Ordinal)) s = s.Substring(6);
            Match rule = Regex.Match(s, "^if (.*), (.*)$");
            if (rule.Success) return !truth[rule.Groups[1].Value] || truth[rule.Groups[2].Value];
            if (truth.ContainsKey(s)) return truth[s];
            string noun = Regex.Match(s, @"^the \w+").Value;
            if (!s.Contains(" does not ", StringComparison.Ordinal)) throw new InvalidOperationException("Unknown statement: " + statement);
            return !truth.Single(t => t.Key.StartsWith(noun + " ", StringComparison.Ordinal)).Value;
        }

        private static List<string> Categories(string facts, List<Match> options)
        {
            Match f = Regex.Match(facts, @"Every (.*?) in the town is also an? (.*?)\. Some (.*?)s in the town are (.*?)s\. (\w+) is an? (.*?) in the town\.");
            List<string> roles = new List<string> { f.Groups[1].Value, f.Groups[2].Value, f.Groups[4].Value };
            List<string> ret = new List<string>();
            foreach (Match option in options)
            {
                bool always = true;
                // A kind of person is a set of roles (3 bits); a town says which of the 8 kinds live there; one of them is the named person.
                for (int town = 1; town < 256; town++)
                {
                    List<int> kinds = Enumerable.Range(0, 8).Where(k => (town >> k & 1) == 1).ToList();
                    foreach (int named in kinds)
                        if (Says(facts, roles, kinds, named) && !Says(option.Groups[2].Value + ".", roles, kinds, named)) always = false;
                }
                if (always) ret.Add(option.Groups[1].Value);
            }
            return ret;
        }

        private static bool Says(string text, List<string> roles, List<int> kinds, int named)
        {
            foreach (string s in text.TrimEnd('.').Split(". "))
            {
                Match every = Regex.Match(s, @"^Every (.*?) in the town is also an? (.*)$");
                Match some = Regex.Match(s, @"^Some (.*?)s in the town are (.*)s$");
                Match one = Regex.Match(s, @"^\w+ is (not )?an? (.*?)(?: in the town)?$");
                bool ok;
                if (every.Success) ok = kinds.All(k => !Has(k, roles, every.Groups[1].Value) || Has(k, roles, every.Groups[2].Value));
                else if (some.Success) ok = kinds.Any(k => Has(k, roles, some.Groups[1].Value) && Has(k, roles, some.Groups[2].Value));
                else if (one.Success) ok = Has(named, roles, one.Groups[2].Value) != one.Groups[1].Success;
                else throw new InvalidOperationException("Unknown statement: " + s);
                if (!ok) return false;
            }
            return true;
        }

        private static bool Has(int kind, List<string> roles, string role)
        {
            int i = roles.IndexOf(role);
            if (i < 0) throw new InvalidOperationException("Unknown role: " + role);
            return (kind >> i & 1) == 1;
        }

        private static bool Holds(string clue, List<string> people, List<string> pet, List<string> color)
        {
            Match m = Regex.Match(clue, @"^The person in the (\w+) house (owns|does not own) the (.*)$");
            if (m.Success) return (pet[color.IndexOf(m.Groups[1].Value)] == m.Groups[3].Value) == (m.Groups[2].Value == "owns");
            m = Regex.Match(clue, @"^(\w+) (owns|does not own) the (.*)$");
            if (m.Success) return (pet[people.IndexOf(m.Groups[1].Value)] == m.Groups[3].Value) == (m.Groups[2].Value == "owns");
            m = Regex.Match(clue, @"^(\w+) (lives|does not live) in the (\w+) house$");
            if (m.Success) return (color[people.IndexOf(m.Groups[1].Value)] == m.Groups[3].Value) == (m.Groups[2].Value == "lives");
            throw new InvalidOperationException("Unknown clue: " + clue);
        }

        private static IEnumerable<List<string>> Orders(List<string> items)
        {
            if (items.Count == 0) yield return new List<string>();
            foreach (string first in items)
                foreach (List<string> rest in Orders(items.Where(i => i != first).ToList()))
                    yield return new List<string> { first }.Concat(rest).ToList();
        }

        private static List<string> Names(string series)
        {
            return series.Replace(" and ", ", ", StringComparison.Ordinal).Split(", ").ToList();
        }

        private static List<Match> All(string text, string pattern, RegexOptions options = RegexOptions.None)
        {
            return Regex.Matches(text, pattern, options | RegexOptions.Multiline).ToList();
        }

        private static long Number(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern);
            if (!m.Success) throw new InvalidOperationException("The prompt has no match for " + pattern + ".");
            return Parse(m.Groups[1].Value);
        }

        private static long Parse(string text)
        {
            return Int64.Parse(text, CultureInfo.InvariantCulture);
        }

        private static string Text(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}

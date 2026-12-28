namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Checker scheduleValid: the response assigns every task in Args["tasks"] (comma separated) exactly one slot in
    /// 1..Args["slots"] with lines "X: n", at most Args["capacity"] tasks per slot, every "A&gt;B" in Args["before"]
    /// (semicolon separated) has A earlier than B, and every "A|B" in Args["apart"] is in different slots. With "A&gt;B&gt;n" in
    /// Args["later"], B is exactly n slots later than A, and with "A|n" in Args["never"], A is not in slot n.
    /// </summary>
    public class ScheduleValidChecker : ICaseChecker
    {
        private static readonly Regex _Entry = new Regex(@"(?:task\s+)?([A-Za-z])\s*[:=|\-]\s*(?:slot\s*)?(\d{1,6})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        private static readonly Regex _Line = new Regex(@"^(?:[-*]\s*)?\|?\s*(?:(?:task\s+)?[A-Za-z]\s*[:=|\-]\s*(?:slot\s*)?\d{1,6}\s*(?:[.,;|]\s*|$))+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        /// <inheritdoc />
        public string Name
        {
            get { return "scheduleValid"; }
        }

        /// <inheritdoc />
        public List<CheckResult> Check(CheckerContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Dictionary<string, string> args = context.Check.Args ?? throw new GraderException("scheduleValid check '" + context.Check.Id + "' needs Args.");
            List<string> tasks = Arg(args, "tasks").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim().ToUpperInvariant()).ToList();
            int slots = Int32.Parse(Arg(args, "slots"), CultureInfo.InvariantCulture);
            int capacity = Int32.Parse(Arg(args, "capacity"), CultureInfo.InvariantCulture);
            List<KeyValuePair<string, int>> entries = new List<KeyValuePair<string, int>>();
            int list = 0;
            int start = 0;
            foreach (string line in ResponseText.Lines(context.Response))
            {
                string plain = PhraseBook.Normalize(line).Replace("`", "", StringComparison.Ordinal).Trim();
                if (!_Line.IsMatch(plain))
                {
                    if (plain.Length > 0) list = entries.Count;
                    continue;
                }
                if (list == entries.Count) start = list;
                foreach (Match m in _Entry.Matches(plain))
                {
                    string task = m.Groups[1].Value.ToUpperInvariant();
                    if (tasks.Contains(task)) entries.Add(new KeyValuePair<string, int>(task, Int32.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)));
                }
            }
            // A reply may work a schedule out and then list it again. Whole lists may repeat and the last one counts,
            // but one list must not give a task two slots. Text between two entries ends a list.
            List<KeyValuePair<string, int>> last = entries.Skip(Math.Max(0, entries.Count - tasks.Count)).ToList();
            bool lists = (entries.Count - start) % tasks.Count == 0 && last.Select(e => e.Key).Distinct().Count() == tasks.Count;
            Dictionary<string, int> slotOf = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> e in lists ? last : entries)
            {
                if (slotOf.ContainsKey(e.Key)) return Fail(context, "task " + e.Key + " is scheduled more than once");
                slotOf[e.Key] = e.Value;
            }
            foreach (string t in tasks)
            {
                int s;
                if (!slotOf.TryGetValue(t, out s)) return Fail(context, "task " + t + " has no slot");
                if (s < 1 || s > slots) return Fail(context, "task " + t + " is in slot " + s + ", outside 1 to " + slots);
            }
            foreach (IGrouping<int, KeyValuePair<string, int>> g in slotOf.GroupBy(k => k.Value))
                if (g.Count() > capacity) return Fail(context, "slot " + g.Key + " has " + g.Count() + " tasks, more than " + capacity);
            foreach (string b in (args.GetValueOrDefault("before") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = b.Split('>');
                if (slotOf[p[0]] >= slotOf[p[1]]) return Fail(context, "task " + p[0] + " must be earlier than " + p[1]);
            }
            foreach (string a in (args.GetValueOrDefault("apart") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = a.Split('|');
                if (slotOf[p[0]] == slotOf[p[1]]) return Fail(context, "tasks " + p[0] + " and " + p[1] + " share slot " + slotOf[p[0]]);
            }
            foreach (string l in (args.GetValueOrDefault("later") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = l.Split('>');
                if (slotOf[p[1]] != slotOf[p[0]] + Int32.Parse(p[2], CultureInfo.InvariantCulture)) return Fail(context, "task " + p[1] + " must be exactly " + p[2] + " slots later than " + p[0]);
            }
            foreach (string f in (args.GetValueOrDefault("never") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = f.Split('|');
                if (slotOf[p[0]] == Int32.Parse(p[1], CultureInfo.InvariantCulture)) return Fail(context, "task " + p[0] + " cannot be in slot " + p[1]);
            }
            return new List<CheckResult> { CheckResults.Make(context.Check, true, "checker", "all " + tasks.Count + " tasks scheduled within the constraints") };
        }

        private static string Arg(Dictionary<string, string> args, string name)
        {
            string? v;
            if (!args.TryGetValue(name, out v) || v == null) throw new GraderException("scheduleValid needs Args[\"" + name + "\"].");
            return v;
        }

        private static List<CheckResult> Fail(CheckerContext context, string evidence)
        {
            return new List<CheckResult> { CheckResults.Make(context.Check, false, "checker", evidence) };
        }
    }
}

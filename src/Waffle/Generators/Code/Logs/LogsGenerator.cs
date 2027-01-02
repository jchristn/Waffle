namespace Waffle.Generators.Code.Logs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// code.logs.correlate: JSON logs of services that hand a request on. The model says for one trace which service its
    /// message took longest to reach, and the milliseconds. Level 1 has one trace and right clocks; level 2 has two traces
    /// and states how far each clock is off; from level 3 on, lines in the logs show that; levels 4 and 5 have more traces
    /// and services, and attempts that never arrive.
    /// </summary>
    public class LogsGenerator : ICaseGenerator
    {
        private static readonly string[] _Services = new string[] { "gateway", "cart", "orders", "stock", "payment", "mailer", "billing", "search", "profile", "shipping", "pricing", "audit" };
        private static readonly int[] _Hops = new int[] { 2, 3, 3, 4, 5 };
        private static readonly int[] _Traces = new int[] { 1, 2, 2, 3, 4 };
        private static readonly int[] _Lost = new int[] { 0, 0, 0, 1, 2 };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeLogs"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            for (int attempt = 0; attempt < 500; attempt++)
            {
                CaseInstance? c = Build(context, level);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(context.Template.Id + ": no logs of level " + level + " found.");
        }

        private static CaseInstance? Build(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int hops = _Hops[level - 1];
            List<string> services = random.Sample(_Services, hops + 1);
            // How many milliseconds the clock of each service is ahead.
            List<int> ahead = services.Select(s => level < 2 ? 0 : random.Range(-40, 40) * 10 + (level > 2 ? random.Range(0, 9) : 0)).ToList();
            if (level > 1) ahead[random.Next(ahead.Count)] = 0;
            DateTime start = new DateTime(2026, random.Range(1, 12), random.Range(1, 28), random.Range(6, 20), random.Range(0, 58), random.Range(1, 50), DateTimeKind.Utc);
            List<KeyValuePair<DateTime, string>> lines = new List<KeyValuePair<DateTime, string>>();
            List<string> traces = new List<string>();
            while (traces.Count < _Traces[level - 1])
            {
                string id = random.Range(0x1000, 0xffff).ToString("x4", CultureInfo.InvariantCulture);
                if (!traces.Contains(id)) traces.Add(id);
            }
            string asked = random.Pick(traces);
            List<int> times = new List<int>();
            List<int> read = new List<int>();
            List<int> first = new List<int>();
            foreach (string trace in traces)
            {
                List<int> lost = random.Sample(Enumerable.Range(0, hops).ToList(), _Lost[level - 1]);
                int now = random.Range(0, 400);
                for (int h = 0; h < hops; h++)
                {
                    int attempts = lost.Contains(h) ? 2 : 1;
                    int sent = now;
                    for (int a = 1; a <= attempts; a++)
                    {
                        now += random.Range(4, 60);
                        if (a > 1) now += 250;
                        if (a == 1) sent = now;
                        Add(lines, start, now + ahead[h], services[h], trace, "send", "\"to\":\"" + services[h + 1] + "\"" + (level > 3 ? ",\"attempt\":" + CaseKit.I(a) : ""));
                    }
                    int way = random.Range(12, 240);
                    if (trace == asked)
                    {
                        times.Add(way);
                        read.Add(way + ahead[h + 1] - ahead[h]);
                        first.Add(now + way - sent);
                    }
                    now += way;
                    Add(lines, start, now + ahead[h + 1], services[h + 1], trace, "receive", "\"from\":\"" + services[h] + "\"" + (level > 3 ? ",\"attempt\":" + CaseKit.I(attempts) : ""));
                }
                now += random.Range(10, 90);
                Add(lines, start, now + ahead[hops], services[hops], trace, "done", "\"status\":\"ok\"");
            }
            if (level > 2)
            {
                for (int s = 0; s < services.Count; s++)
                {
                    int at = random.Range(0, 900);
                    Add(lines, start, at + ahead[s], services[s], null, "clock.check", "\"true_time\":\"" + Stamp(start.AddMilliseconds(at)) + "\"");
                }
            }
            List<int> sorted = times.OrderByDescending(t => t).ToList();
            // The longest way stands out, and who forgets the clocks or the lost attempt finds something else.
            if (sorted[0] - sorted[1] < 8) return null;
            int best = times.IndexOf(sorted[0]);
            List<int> wrong = level < 2 ? times.Select(t => t == sorted[1] ? 1000 : t).ToList() : read;
            int guess = wrong.IndexOf(wrong.Max());
            if (level > 1 && guess == best) return null;
            if (level > 3 && first.IndexOf(first.Max()) == best && random.Next(4) > 0) return null;

            StringBuilder sb = new StringBuilder("A request passes through several services, one after the other. Each service writes JSON lines to a common log:\n\n```json\n");
            foreach (KeyValuePair<DateTime, string> l in lines.OrderBy(l => l.Key).ThenBy(l => l.Value, StringComparer.Ordinal)) sb.Append(l.Value).Append('\n');
            sb.Append("```\n\n`time` is the clock of the service that wrote the line. ");
            if (level < 2) sb.Append("All clocks are right.");
            else if (level < 3) sb.Append("The clocks are not all right:\n").Append(String.Join("\n", services.OrderBy(s => s, StringComparer.Ordinal).Select(s => "- " + s + ": " + Off(ahead[services.IndexOf(s)]))));
            else sb.Append("Each clock is ahead or behind by an amount of its own, which does not change during the log. A `clock.check` line has the time of the service in `time` and the true time of the same moment in `true_time`.");
            sb.Append("\n\n`send` is written when a message leaves a service, and `receive` when it arrives at the next one.").Append(level > 3 ? " When a message gets lost, the service sends it again with the next number in `attempt`. The time on the way counts from the attempt that arrived." : "");
            sb.Append("\n\nLook at trace ").Append(asked).Append(". On which way from one service to the next was its message longest, in true time? End with two lines:\nSERVICE: <the service that received this message>\nANSWER: <milliseconds on this way>");

            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), "The way from " + services[best] + " to " + services[best + 1] + " took longest.\nSERVICE: " + services[best + 1] + "\nANSWER: " + CaseKit.I(times[best]));
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["lines"] = CaseKit.I(lines.Count);
            CheckSpec service = LevelKit.Answer("service", "choice", services[best + 1], String.Join(",", services));
            service.Args!["tag"] = "SERVICE";
            CaseKit.Grader(c, "checker", service, LevelKit.Answer("milliseconds", "number", CaseKit.I(times[best]), null));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "SERVICE: " + services[guess + 1] + "\nANSWER: " + CaseKit.I(level < 2 ? times[guess] : read[guess] == times[best] ? read[guess] + 1 : read[guess]));
            return c;
        }

        private static void Add(List<KeyValuePair<DateTime, string>> lines, DateTime start, int after, string service, string? trace, string happening, string more)
        {
            DateTime at = start.AddMilliseconds(after);
            lines.Add(new KeyValuePair<DateTime, string>(at, "{\"time\":\"" + Stamp(at) + "\",\"service\":\"" + service + "\"," + (trace == null ? "" : "\"trace\":\"" + trace + "\",") + "\"event\":\"" + happening + "\"," + more + "}"));
        }

        private static string Stamp(DateTime at)
        {
            return at.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }

        private static string Off(int ahead)
        {
            return ahead == 0 ? "right" : CaseKit.I(Math.Abs(ahead)) + " ms " + (ahead > 0 ? "ahead" : "behind");
        }
    }
}

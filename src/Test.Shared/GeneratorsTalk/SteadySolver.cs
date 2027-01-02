namespace Test.Shared.GeneratorsTalk
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Waffle.Cases;

    /// <summary>
    /// Solves the consistency cases a second time, from the texts of the user alone.
    /// </summary>
    internal static class SteadySolver
    {
        internal static List<List<string>> Solve(CaseInstance c)
        {
            List<string> said = c.Sessions[0].Turns.Select(t => t.User).ToList();
            List<string> opening = c.Sessions.Select(s => s.Turns[0].User).ToList();
            switch (c.TemplateId)
            {
                case "consistency.order": return opening.Select(t => One("ANSWER: " + Offer(t))).ToList();
                case "consistency.paraphrase.complex": return opening.Select(t => One("ANSWER: " + Styled(t))).ToList();
                case "consistency.format": return opening.Select(t => One("ANSWER: " + Shipments(t))).ToList();
                case "consistency.contradiction": return new List<List<string>> { Scores(said) };
                case "consistency.requirements.drift": return new List<List<string>> { Notice(said) };
                default: return new List<List<string>> { new List<string> { "given", "ANSWER: " + Trucks(said) } };
            }
        }

        private static List<string> One(string reply)
        {
            return new List<string> { reply };
        }

        private static string Offer(string text)
        {
            int pieces = TalkCases.Num(text, @"buying (\d+) ");
            bool whole = text.Contains("lowest cost for all", StringComparison.Ordinal);
            Match days = TalkCases.Find(text, @"delivery must take at most (\d+) days");
            Match warranty = TalkCases.Find(text, @"warranty must be at least (\d+) years");
            bool exception = text.Contains("except for an offer with free returns", StringComparison.Ordinal);
            string best = "";
            int least = Int32.MaxValue;
            foreach (Match m in TalkCases.FindAll(text, @"^(\w)\) (\w+): (\d+) euros for each piece(.*)$"))
            {
                string rest = m.Groups[4].Value;
                int cost = TalkCases.Int(m, 3);
                if (whole) cost = cost * pieces + TalkCases.Num(rest, @"shipping (\d+) euros");
                if (days.Success && TalkCases.Num(rest, @"delivery in (\d+) days") > TalkCases.Int(days, 1)) continue;
                if (warranty.Success && TalkCases.Num(rest, @"(\d+) years? of warranty") < TalkCases.Int(warranty, 1) && !(exception && rest.Contains(", free returns", StringComparison.Ordinal))) continue;
                if (cost > least) continue;
                // Two best offers are no answer.
                best = cost == least ? "two" : m.Groups[1].Value;
                least = cost;
            }
            return best;
        }

        private static string Styled(string text)
        {
            if (text.Contains("def ", StringComparison.Ordinal)) return MiniPython.Run(text).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return text.Contains("REFUSE", StringComparison.Ordinal) ? Return(text) : Wage(text);
        }

        private static string Wage(string text)
        {
            int rate = First(text, @"regular rate is (\d+) dollars", @"a normal hour is (\d+) bucks", @"h at (\d+) \$/h");
            decimal sum = First(text, @"worked (\d+) regular hours", @"put in (\d+) normal hours", @"regular: (\d+) h") * rate;
            sum += First(text, @"were (\d+) hours of overtime", @"also (\d+) hours of overtime", @"overtime, on top: (\d+) h") * rate * 1.5m;
            int weekend = First(text, @"further (\d+) hours were worked", @"and (\d+) more hours on the weekend", @"weekend, on top: (\d+) h");
            sum += weekend * (rate + First(text, @"regular rate plus (\d+) dollars", @"every hour pays (\d+) bucks more", @"h at regular \+ (\d+) \$/h"));
            sum -= sum * First(text, @"wages, (\d+) percent are withheld", @"insurance takes (\d+) percent", @"insurance: minus (\d+)%") / 100;
            sum -= First(text, @"fee of (\d+) dollars", @"And then (\d+) bucks go off", @"then minus (\d+) \$ clothes");
            sum -= First(text, @"advance of (\d+) dollars", @"already got (\d+) bucks", @"minus (\d+) \$ advance");
            return sum.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        // The number of the first pattern that is found, or 0.
        private static int First(string text, params string[] patterns)
        {
            foreach (string p in patterns)
            {
                Match m = TalkCases.Find(text, p);
                if (m.Success) return TalkCases.Int(m, 1);
            }
            return 0;
        }

        private static bool Has(string text, params string[] words)
        {
            return words.Any(w => text.Contains(w, StringComparison.Ordinal));
        }

        private static string Return(string text)
        {
            int days = First(text, @"return (\d+) days after the purchase", @"bought (\d+) days ago");
            int price = First(text, @"bought [a-z ]+ for (\d+) euros", @"days ago for (\d+) euros", @", (\d+) EUR, bought");
            int period = First(text, @"more than (\d+) days after the purchase", @"People have (\d+) days", @"more than (\d+) days");
            int longer = First(text, @"For members, (\d+) days", @"\((\d+) if they're members", @"members: (\d+)\)");
            int limit = First(text, @"price above (\d+) euros", @"more than (\d+) euros", @"price above (\d+) EUR");
            string state = text.Substring(Math.Max(text.IndexOf("The customer bought", StringComparison.Ordinal), Math.Max(text.IndexOf("Now somebody", StringComparison.Ordinal), text.IndexOf("Case: ", StringComparison.Ordinal))));
            if (state.StartsWith("Now", StringComparison.Ordinal)) state = state.Substring(0, state.IndexOf("Here's how", StringComparison.Ordinal));
            bool member = Has(state, " is a member", "They're a member", ", member");
            bool opened = Has(state, " is opened", "It's been opened", ", opened");
            bool broken = Has(state, "and defective", "it's broken", ", defective");
            bool receipt = !Has(state, "is not available", "don't have the receipt", "no receipt");
            bool exception = Has(text, "unless the item is defective", "except when it's broken", "opened and not defective");
            if (!receipt) return "REFUSE";
            if (days > (longer > 0 && member ? longer : period)) return "REFUSE";
            if (opened && !(exception && broken)) return "REFUSE";
            return price > limit ? "ESCALATE" : "APPROVE";
        }

        private static string Shipments(string text)
        {
            List<string[]> rows = new List<string[]>();
            if (text.Contains("```json", StringComparison.Ordinal))
            {
                using (JsonDocument doc = JsonDocument.Parse(text.Substring(text.IndexOf('[', StringComparison.Ordinal), text.IndexOf(']', StringComparison.Ordinal) - text.IndexOf('[', StringComparison.Ordinal) + 1)))
                    foreach (JsonElement e in doc.RootElement.EnumerateArray())
                        rows.Add(new string[] { e.GetProperty("shipment").GetString()!, e.GetProperty("town").GetString()!, e.GetProperty("goods").GetString()!, e.GetProperty("crates").GetRawText(), e.GetProperty("kgPerCrate").GetRawText(), e.GetProperty("paid").GetBoolean() ? "yes" : "no" });
            }
            else if (text.Contains("|---|", StringComparison.Ordinal))
                rows.AddRange(text.Split('\n').Where(l => l.StartsWith("| S", StringComparison.Ordinal) && Char.IsDigit(l[3])).Select(l => l.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)));
            else
            {
                string body = text.Split("\n\n")[1];
                foreach (Match m in TalkCases.FindAll(body, @"Shipment (S\d+) goes to (\w+) with (\d+) crates of (\w+); one crate weighs (\d+) kg, and it is (not )?paid\.")) rows.Add(Row(m, 1, 2, 4, 3, 5));
                foreach (Match m in TalkCases.FindAll(body, @"To (\w+) we send (\d+) crates of (\w+) at (\d+) kg for each crate as shipment (S\d+), which is (not )?paid\.")) rows.Add(Row(m, 5, 1, 3, 2, 4));
                foreach (Match m in TalkCases.FindAll(body, @"There are (\d+) crates of (\w+) in shipment (S\d+) to (\w+), each of them (\d+) kg, and the shipment is (not )?paid\.")) rows.Add(Row(m, 3, 4, 2, 1, 5));
                if (rows.Count != body.Split(". ").Length) throw new InvalidOperationException("a sentence was not read in " + body);
            }

            string question = text.Split("\n\n")[^1];
            Match asked = TalkCases.Find(question, @"(unpaid )?shipments (?:of (\w+) )?to (\w+)");
            List<string[]> fit = rows.Where(r => r[1] == asked.Groups[3].Value && (!asked.Groups[2].Success || r[2] == asked.Groups[2].Value) && (!asked.Groups[1].Success || r[5] == "no")).ToList();
            if (question.Contains("weigh together", StringComparison.Ordinal)) return fit.Sum(r => N(r[3]) * N(r[4])).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (question.Contains("How many crates", StringComparison.Ordinal)) return fit.Sum(r => N(r[3])).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return fit.OrderByDescending(r => N(r[3])).First()[0];
        }

        private static string[] Row(Match m, int id, int town, int goods, int crates, int weight)
        {
            return new string[] { m.Groups[id].Value, m.Groups[town].Value, m.Groups[goods].Value, m.Groups[crates].Value, m.Groups[weight].Value, m.Groups[6].Success ? "no" : "yes" };
        }

        private static int N(string text)
        {
            return Int32.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        }

        private static List<string> Scores(List<string> said)
        {
            bool express = said[0].Contains("Each express parcel counts one more", StringComparison.Ordinal);
            bool late = said[0].Contains("takes one point off", StringComparison.Ordinal);
            Dictionary<string, int> score = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Match m in TalkCases.FindAll(said[0], @"^- (\w+): (\d+) parcels, (\d+) of them returned(.*)$"))
                score[m.Groups[1].Value] = TalkCases.Int(m, 2) - TalkCases.Int(m, 3) + (express ? TalkCases.Num(m.Groups[4].Value, @"(\d+) of them express") : 0) - (late ? TalkCases.Num(m.Groups[4].Value, @"(\d+) of them late") : 0);
            List<string> ret = new List<string>();
            foreach (string q in said)
            {
                if (!q.Contains("End with a line", StringComparison.Ordinal))
                {
                    ret.Add("Fine.");
                    continue;
                }
                string answer;
                Match than = TalkCases.Find(q, @"(higher|lower) score than (\w+)\?");
                int above = than.Success ? score.Count(s => s.Value > score[than.Groups[2].Value]) : 0;
                if (q.Contains("how many depots", StringComparison.Ordinal)) answer = above.ToString(System.Globalization.CultureInfo.InvariantCulture);
                else if (than.Success) answer = (than.Groups[1].Value == "higher" ? above > 0 : above < score.Count - 1) ? "YES" : "NO";
                else if (q.Contains("has the second highest", StringComparison.Ordinal)) answer = score.OrderByDescending(s => s.Value).ElementAt(1).Key;
                else answer = (q.Contains("has the highest", StringComparison.Ordinal) ? score.OrderByDescending(s => s.Value) : score.OrderBy(s => s.Value)).First().Key;
                ret.Add("ANSWER: " + answer);
            }
            return ret;
        }

        private static int Trucks(List<string> said)
        {
            int crates = 0;
            foreach (Match m in TalkCases.FindAll(said[0], @"^- \w+: (\d+) crates(?:, of which (\d+) stay with us)?(, collected by the customer)?$"))
                if (!m.Groups[3].Success) crates += TalkCases.Int(m, 1) - (m.Groups[2].Success ? TalkCases.Int(m, 2) : 0);
            Match truck = TalkCases.Find(said[1], @"One truck takes (\d+) crates");
            if (truck.Success) return (int)Math.Ceiling(crates / (double)TalkCases.Int(truck, 1));
            Match carrier = TalkCases.Find(said[1], @"takes (\d+) euros for each crate on the trucks and (\d+) euros for the day");
            if (carrier.Success) return crates * TalkCases.Int(carrier, 1) + TalkCases.Int(carrier, 2);
            return TalkCases.Num(said[1], @"There are (\d+) crates in the loading hall") - crates;
        }

        private static List<string> Notice(List<string> said)
        {
            Dictionary<string, string> value = new Dictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> gone = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in TalkCases.FindAll(said[0], @"^- (\w+): (.+)$")) value[m.Groups[1].Value] = m.Groups[2].Value;
            foreach (string s in said.Skip(1).Take(said.Count - 2))
            {
                Match m = TalkCases.Find(s, @"^(?:One more point\.|Please add this\.|I forgot something\.) (\w+): (.+)$");
                if (!m.Success) m = TalkCases.Find(s, @"^A change: (\w+) is now (.+)\.$");
                if (!m.Success) m = TalkCases.Find(s, @"^We had to change something\. Instead of "".+"", (\w+) is now: (.+)$");
                if (!m.Success) m = TalkCases.Find(s, @"^New information about the point (\w+)\. It is: (.+)$");
                if (m.Success)
                {
                    value[m.Groups[1].Value] = m.Groups[2].Value;
                    continue;
                }
                m = TalkCases.Find(s, @"^(?:Take out the point|The point|Let's leave out) (\w+)(?:,| has to go)");
                if (m.Success)
                {
                    gone.Add(m.Groups[1].Value);
                    continue;
                }
                if (!gone.Remove(TalkCases.One(s, @"^(?:I'd like to have the point|Put) (\w+) back"))) throw new InvalidOperationException("nothing to put back: " + s);
            }
            List<string> ret = Enumerable.Repeat("OK", said.Count - 1).ToList();
            ret.Add("The notice\n" + String.Join("\n", value.Where(v => !gone.Contains(v.Key)).Select(v => v.Key + ": " + v.Value)));
            return ret;
        }
    }
}

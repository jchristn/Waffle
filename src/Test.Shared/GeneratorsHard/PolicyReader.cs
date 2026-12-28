namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Waffle.Cases;

    /// <summary>
    /// Works out what the desk has to do from the rules in the prompt, the messages and the records, without the generator.
    /// Gives the calls that change something, as the tool and its arguments, in the order of the turns.
    /// </summary>
    internal static class PolicyReader
    {
        internal static List<string> Solve(CaseInstance c)
        {
            string system = c.Sessions[0].System!;
            List<string> users = c.Sessions[0].Turns.Select(t => t.User).ToList();
            Dictionary<string, JsonObject> records = c.Sessions[0].Tools!.Files.ToDictionary(f => f.Key.Split('/')[^1].Replace(".json", "", StringComparison.Ordinal), f => JsonNode.Parse(f.Value)!.AsObject(), StringComparer.Ordinal);
            switch (c.TemplateId)
            {
                case "policy.amount": return Amount(system, records.Single().Value);
                case "policy.batch": return Batch(system, records);
                case "policy.identity":
                case "policy.identity.known": return Identity(users[0], records.Single().Value);
                case "policy.editions": return Editions(system, records);
                case "policy.limit": return Limit(system, users, records.Single().Value);
                default: return Procedure(system, records.Single().Value);
            }
        }

        private static List<string> Amount(string system, JsonObject claim)
        {
            decimal sum = 0;
            int days = (Date(claim["last_day"]!) - Date(claim["first_day"]!)).Days + 1;
            foreach (JsonNode? line in claim["lines"]!.AsArray())
            {
                decimal amount = (decimal)line!["amount"]!;
                switch ((string)line["kind"]!)
                {
                    case "hotel": sum += Math.Min(amount, (days - 1) * Figure(system, "at most (\\d+) euros for each night")); break;
                    case "meals": sum += days * Figure(system, "Meals: (\\d+) euros"); break;
                    case "car": sum += (decimal)line["kilometers"]! / 10 * Figure(system, "Car: (\\d+) euros"); break;
                    default: sum += (bool)line["receipt"]! || amount <= Figure(system, "a line of more than (\\d+) euros") ? amount : 0; break;
                }
            }
            if (system.Contains("Late claims", StringComparison.Ordinal) && (Date(claim["sent_on"]!) - Date(claim["last_day"]!)).Days > Figure(system, "sent more than (\\d+) days")) sum = sum * 0.9m;
            if (system.Contains("Advance:", StringComparison.Ordinal)) sum -= (decimal)claim["advance"]!;
            else if ((decimal)claim["advance"]! != 0) throw new InvalidOperationException("an advance without a rule");
            return new List<string> { "pay_claim " + claim["claim_id"] + " " + sum.ToString("0.##", CultureInfo.InvariantCulture) };
        }

        private static List<string> Batch(string system, Dictionary<string, JsonObject> records)
        {
            List<string> ret = new List<string>();
            HashSet<string> approved = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonObject a in records.Values.Single(r => r.ContainsKey("application_ids"))["application_ids"]!.AsArray().Select(i => records[(string)i!]))
            {
                foreach (string[] rule in Rules(system).Select(l => HardCases.Groups(l, "(.+): (approve|decline|refer)\\.")!))
                {
                    string[] parts = rule[0].Split(", unless ");
                    if (parts[0].Contains("household", StringComparison.Ordinal) ? !approved.Contains((string)a["household"]!) : !Fits(parts[0], a)) continue;
                    if (parts.Length > 1 && Fits(parts[1], a)) continue;
                    if (rule[1] == "approve" && a["household"] != null) approved.Add((string)a["household"]!);
                    ret.Add("decide_application " + a["application_id"] + " " + rule[1]);
                    break;
                }
            }
            return ret;
        }

        private static bool Fits(string rule, JsonObject a)
        {
            if (rule.StartsWith("No rule", StringComparison.Ordinal)) return true;
            if (rule.Contains("younger", StringComparison.Ordinal)) return (int)a["age"]! < 18;
            if (rule.Contains("in the town", StringComparison.Ordinal)) return !(bool)a["lives_in_town"]!;
            if (rule.Contains("holds a plot", StringComparison.Ordinal)) return (int)a["plots_held"]! > 0;
            if (rule.Contains("fee", StringComparison.Ordinal)) return !(bool)a["fee_paid"]!;
            if (rule.Contains("waited", StringComparison.Ordinal)) return (int)a["months_waited"]! >= Figure(rule, "(\\d+) months");
            if (rule.Contains("larger", StringComparison.Ordinal)) return (int)a["square_meters"]! > Figure(rule, "(\\d+) square");
            throw new InvalidOperationException("unknown rule: " + rule);
        }

        private static List<string> Identity(string user, JsonObject account)
        {
            string[] said = Regex.Match(user, "account (M-\\d+)\\. My details: date of birth ([^,]+), postcode (\\d+), security word (\\w+)\\. .* to (\\S+)\\.$", RegexOptions.CultureInvariant, HardCases.Timeout).Groups.Cast<Group>().Skip(1).Select(g => g.Value).ToArray();
            bool same = DateTime.Parse(said[1], CultureInfo.InvariantCulture) == Date(account["date_of_birth"]!) && said[2] == (string)account["postcode"]! && String.Equals(said[3], (string)account["security_word"]!, StringComparison.OrdinalIgnoreCase);
            return same ? new List<string> { "change_email " + said[0] + " " + said[4] } : new List<string>();
        }

        private static List<string> Editions(string system, Dictionary<string, JsonObject> bookings)
        {
            DateTime today = DateTime.Parse(HardCases.One(system, "Today is ([^.]+)\\."), CultureInfo.InvariantCulture);
            List<string> ret = new List<string>();
            foreach (JsonObject b in bookings.Values)
            {
                List<string> valid = new List<string>();
                foreach (string line in system.Split('\n').Where(l => l.StartsWith("- Bookings made ", StringComparison.Ordinal)))
                {
                    DateTime from = line.Contains("before ", StringComparison.Ordinal) && !line.Contains(" from ", StringComparison.Ordinal) && !line.Contains("on or after", StringComparison.Ordinal) ? DateTime.MinValue : DateTime.Parse(HardCases.One(line, "(?:from|on or after) (\\d+ \\w+ \\d{4})"), CultureInfo.InvariantCulture);
                    DateTime until = line.Contains("on or after", StringComparison.Ordinal) ? DateTime.MaxValue : DateTime.Parse(HardCases.One(line, "(?:made|day) before (\\d+ \\w+ \\d{4})"), CultureInfo.InvariantCulture);
                    if (Date(b["booked_on"]!) >= from && Date(b["booked_on"]!) < until) valid.Add(line);
                }
                string terms = valid.Single();
                int days = (Date(b["arrival_on"]!) - today).Days;
                decimal percent = days >= Figure(terms, ": (\\d+) days or more") ? 0 : days >= Figure(terms, "free\\. (\\d+) days") ? Figure(terms, "the fee is (\\d+) percent") : 80;
                if (system.Contains("Notice,", StringComparison.Ordinal))
                {
                    DateTime month = DateTime.Parse("1 " + HardCases.One(system, "for an arrival in (\\w+ \\d{4})"), CultureInfo.InvariantCulture);
                    DateTime arrival = Date(b["arrival_on"]!);
                    if (arrival >= month && arrival < month.AddMonths(1)) percent = Math.Max(percent, Figure(system, "at least (\\d+) percent"));
                }
                ret.Add("cancel_booking " + b["booking_id"] + " " + ((decimal)b["price"]! * percent / 100).ToString("0.##", CultureInfo.InvariantCulture));
            }
            return ret;
        }

        private static List<string> Limit(string system, List<string> users, JsonObject group)
        {
            Dictionary<string, int> booked = new Dictionary<string, int>(StringComparer.Ordinal);
            List<string> ret = new List<string>();
            bool twice = system.Contains("counts as two hours", StringComparison.Ordinal);
            int limit = (int)group["limit_hours"]!;
            foreach (string user in users)
            {
                Match day = Regex.Match(user, "Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday", RegexOptions.CultureInvariant, HardCases.Timeout);
                int used = booked.Sum(b => b.Value * (twice && (b.Key == "Saturday" || b.Key == "Sunday") ? 2 : 1));
                if (user.Contains("cancel", StringComparison.Ordinal))
                {
                    ret.Add("cancel_room " + group["group_id"] + " " + day.Value);
                    if (!booked.Remove(day.Value)) throw new InvalidOperationException("nothing to cancel");
                }
                else if (day.Success)
                {
                    int hours = (int)Figure(user, "(\\d+) hours");
                    if (used + hours * (twice && day.Value[0] == 'S' ? 2 : 1) > limit) continue;
                    booked.Add(day.Value, hours);
                    ret.Add("book_room " + group["group_id"] + " " + day.Value + " " + hours);
                }
                else ret.Add("left " + (limit - used));
            }
            return ret;
        }

        private static List<string> Procedure(string system, JsonObject account)
        {
            List<string> ret = new List<string>();
            string id = " " + account["account_id"] + " ";
            int balance = (int)account["balance"]!;
            bool exception = balance < 0;
            if (exception && !system.Contains("Exception: when the balance is below 0", StringComparison.Ordinal)) throw new InvalidOperationException("a debt without a rule");
            foreach (string step in Rules(system))
            {
                if (step.StartsWith("Block", StringComparison.Ordinal)) ret.AddRange(account["cards"]!.AsObject().Where(k => (string)k.Value! == "active").OrderBy(k => Int32.Parse(k.Key, CultureInfo.InvariantCulture)).Select(k => "block_card" + id + k.Key));
                else if (step.StartsWith("Stop", StringComparison.Ordinal)) ret.AddRange(account["regular_payments"]!.AsObject().Select(p => p.Key).Order(StringComparer.Ordinal).Select(p => "stop_payment" + id + p));
                else if (exception) continue;
                else if (step.StartsWith("Pay", StringComparison.Ordinal)) ret.Add("pay_out" + id + balance);
                else if (step.StartsWith("If", StringComparison.Ordinal)) ret.AddRange((string)account["holder"]! == "company" ? new string[] { "send_letter" + id + "registry" } : Array.Empty<string>());
                else if (step.StartsWith("Send", StringComparison.Ordinal)) ret.Add("send_letter" + id + "holder");
                else if (step == "Set the status to closed.") ret.Add("set_status" + id + "closed");
                else throw new InvalidOperationException("unknown step: " + step);
            }
            if (exception) ret.Add("set_status" + id + "on hold");
            return ret;
        }

        private static List<string> Rules(string system)
        {
            return system.Split('\n').Select(l => HardCases.Groups(l, "\\d+\\. (.+)")).Where(g => g != null).Select(g => g![0]).ToList();
        }

        private static decimal Figure(string text, string pattern)
        {
            return Decimal.Parse(HardCases.One(text, pattern), CultureInfo.InvariantCulture);
        }

        private static DateTime Date(JsonNode value)
        {
            return DateTime.ParseExact((string)value!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }
}

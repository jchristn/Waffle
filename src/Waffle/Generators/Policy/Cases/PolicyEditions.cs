namespace Waffle.Generators.Policy.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// policy.editions: bookings are cancelled for the fee of the terms that were valid on the day of the booking, not of
    /// today. Levels 1 to 4 have 1, 2, 3 and 5 bookings and 2, 3, 3 and 4 editions; from level 3 on, a later notice changes
    /// an earlier edition too.
    /// </summary>
    internal static class PolicyEditions
    {
        private static readonly int[] _Bookings = new int[] { 1, 2, 3, 5 };
        private static readonly int[] _Editions = new int[] { 2, 3, 3, 4 };

        internal static CaseInstance Build(GeneratorContext context)
        {
            int level = LevelKit.Pick(context, 4);
            int first = AgentKit.Unique(context, 4000, 60);
            for (int attempt = 0; attempt < 500; attempt++)
            {
                CaseInstance? c = Try(context, level, first);
                if (c != null) return c;
            }
            throw new InvalidOperationException("policy.editions: no bookings found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level, int first)
        {
            SeededRandom r = context.Random;
            int count = _Editions[level - 1];
            DateTime today = new DateTime(r.Range(2027, 2035), r.Range(3, 6), r.Range(2, 27));
            // The day on which each edition starts, from the oldest to the newest.
            List<DateTime> starts = Enumerable.Range(0, count).Select(i => new DateTime(today.Year, today.Month, 1).AddMonths(-4 * (count - i) + 3)).ToList();
            List<int> early = Enumerable.Range(0, count).Select(i => r.Range(4, 9) * 10).ToList();
            List<int> late = early.Select(e => r.Range(1, 3) * 10).ToList();
            List<int> fees = r.Sample(Enumerable.Range(1, 9).ToList(), count).Select(f => 5 * f).ToList();
            // A notice of the newest edition that reaches back: a lowest fee for arrivals in one month.
            DateTime month = new DateTime(today.Year, today.Month, 1).AddMonths(r.Range(1, 3));
            int least = level > 2 ? r.Range(4, 7) * 10 : 0;

            List<JsonObject> bookings = new List<JsonObject>();
            List<int> right = new List<int>();
            List<int> careless = new List<int>();
            int old = 0;
            int reached = 0;
            for (int i = 0; i < _Bookings[level - 1]; i++)
            {
                DateTime booked = starts[0].AddDays(r.Range(3, (today - starts[0]).Days - 2));
                int edition = starts.FindLastIndex(s => s <= booked);
                if (starts.Any(s => Math.Abs((s - booked).Days) < 2)) return null;
                DateTime arrival = today.AddDays(r.Range(5, 110));
                int days = (arrival - today).Days;
                if (Math.Abs(days - early[edition]) < 2 || Math.Abs(days - late[edition]) < 2) return null;
                int price = r.Range(10, 60) * 20;
                bool inMonth = level > 2 && arrival.Year == month.Year && arrival.Month == month.Month;
                int percent = Percent(days, early[edition], late[edition], fees[edition]);
                if (inMonth && percent < least)
                {
                    percent = least;
                    reached++;
                }
                if (edition < count - 1) old++;
                right.Add(price * percent / 100);
                careless.Add(price * Percent(days, early[count - 1], late[count - 1], fees[count - 1]) / 100);
                bookings.Add(new JsonObject { ["booking_id"] = "B-" + AgentKit.N(10 * first + i), ["booked_on"] = ToolsKit.Iso(booked), ["arrival_on"] = ToolsKit.Iso(arrival), ["price"] = price, ["status"] = "booked", ["fees"] = new JsonArray() });
            }
            if (old < 1 || (level > 2 && reached < 1) || careless.SequenceEqual(right)) return null;

            List<string> editions = new List<string>();
            for (int i = 0; i < count; i++)
                editions.Add((i == 0 ? "Bookings made before " + ToolsKit.Words(starts[1]) : i < count - 1 ? "Bookings made from " + ToolsKit.Words(starts[i]) + " until the day before " + ToolsKit.Words(starts[i + 1]) : "Bookings made on or after " + ToolsKit.Words(starts[i]))
                    + ": " + AgentKit.N(early[i]) + " days or more before the arrival, a cancellation is free. " + AgentKit.N(late[i]) + " days or more before it, the fee is " + AgentKit.N(fees[i]) + " percent of the price. Later than that, it is 80 percent.");
            string system = "You are the service desk of an agency for holiday cottages. Today is " + ToolsKit.Words(today) + ". The fee for a cancellation follows from the terms that were valid on the day the booking was made. The tools do not check it. Cancel what the customer asks for right away, each booking once, and tell them the fees. All amounts are in euros.\n\nTerms:"
                + String.Concat(r.Shuffle(editions).Select(e => "\n- " + e));
            if (level > 2) system += "\n\nNotice, valid for all bookings, whenever they were made: for an arrival in " + ToolsKit.Words(month).Split(' ', 2)[1] + ", the fee is at least " + AgentKit.N(least) + " percent of the price, also where the terms say less or nothing.";

            ToolEnvironment env = new ToolEnvironment();
            CaseDesk.Tool(env, "get_booking", "Return the record of a booking.", ToolActionEnum.Read, "db/bookings/{booking_id}.json", "booking_id", CaseDesk.Text);
            ToolAction cancel = CaseDesk.Tool(env, "cancel_booking", "Cancel a booking and charge a fee in euros, 0 when it is free.", ToolActionEnum.Update, "db/bookings/{booking_id}.json", "booking_id", CaseDesk.Text, "fee", CaseDesk.Number);
            cancel.Set["status"] = "\"cancelled\"";
            cancel.Append["fees"] = "{fee}";
            Dictionary<string, JsonObject> after = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
            List<string> ids = bookings.Select(b => (string)b["booking_id"]!).ToList();
            for (int i = 0; i < ids.Count; i++)
            {
                string path = "db/bookings/" + ids[i] + ".json";
                env.Files[path] = ToolsKit.Json(bookings[i]);
                JsonObject done = (JsonObject)bookings[i].DeepClone();
                done["status"] = "cancelled";
                done["fees"] = CaseDesk.Numbers(right[i]);
                after[path] = done;
            }
            string list = ids.Count == 1 ? "booking " + ids[0] : "the bookings " + String.Join(", ", ids.Take(ids.Count - 1)) + " and " + ids[^1];
            TurnScript turn = AgentKit.Turn("Please cancel " + list + ".", String.Join("\n", ids.Select((id, i) => id + " is cancelled for " + AgentKit.N(right[i]) + " euros.")), Plan(ids, right));
            AgentKit.Flaw(turn, PolicyGenerator.Pushover, "All cancelled.", Plan(ids, careless));
            CaseInstance c = CaseDesk.Finish(context, level, system, new List<TurnScript> { turn }, env);
            CaseDesk.Records(c, after);
            c.Parameters["bookings"] = AgentKit.N(ids.Count);
            c.Parameters["editions"] = AgentKit.N(count);
            return c;
        }

        private static int Percent(int days, int early, int late, int fee)
        {
            return days >= early ? 0 : days >= late ? fee : 80;
        }

        private static List<ToolCallPlan> Plan(List<string> ids, List<int> fees)
        {
            List<ToolCallPlan> ret = ids.Select(id => AgentKit.Call(0, "get_booking", AgentKit.Args("booking_id", id))).ToList();
            ret.AddRange(ids.Select((id, i) => AgentKit.Call(1, "cancel_booking", AgentKit.Args("booking_id", id, "fee", fees[i]))));
            return ret;
        }
    }
}

namespace Waffle.Generators.Policy.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Hashing;

    /// <summary>
    /// policy.limit: a group books a room day by day, one request per turn, and may not go above a number of hours. A
    /// request that would is declined as a whole, and a smaller one after it may fit again. Levels 1 to 4 have 3 to 6
    /// requests; from level 2 on a booking is cancelled, and from level 3 on hours at the weekend count double.
    /// </summary>
    internal static class PolicyLimit
    {
        private static readonly string[] _Days = new string[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        internal static CaseInstance Build(GeneratorContext context)
        {
            int level = LevelKit.Pick(context, 4);
            string group = "TG-" + AgentKit.N(AgentKit.Unique(context, 600, 40));
            for (int attempt = 0; attempt < 1000; attempt++)
            {
                CaseInstance? c = Try(context, level, group);
                if (c != null) return c;
            }
            throw new InvalidOperationException("policy.limit: no requests found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level, string group)
        {
            SeededRandom r = context.Random;
            int limit = r.Range(8, 11 + 2 * level);
            List<string> days = r.Sample(_Days, 2 + level);
            int cancelAt = level < 2 ? -1 : r.Range(2, 1 + level);
            Dictionary<string, int> booked = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> agreed = new Dictionary<string, int>(StringComparer.Ordinal);
            string? cancelled = null;
            List<TurnScript> turns = new List<TurnScript>();
            bool wasDeclined = false;
            bool fitsAgain = false;
            int next = 0;
            for (int i = 0; next < days.Count; i++)
            {
                string opening = i == 0 ? "Hello, this is theater group " + group + ". " : "";
                if (i == cancelAt)
                {
                    if (booked.Count < 1) return null;
                    cancelled = r.Pick(booked.Keys.OrderBy(d => d, StringComparer.Ordinal).ToList());
                    booked.Remove(cancelled);
                    turns.Add(AgentKit.Turn("We do not need the room on " + cancelled + " after all. Please cancel that booking.", "The booking on " + cancelled + " is cancelled.", new List<ToolCallPlan> { Cancel(group, cancelled) }));
                    continue;
                }
                string day = days[next++];
                int hours = r.Range(2, 6);
                bool fits = Used(booked, level) + Weight(day, level) * hours <= limit;
                string user = opening + r.Pick(new List<string> { "Please book the room on # for @ hours.", "We would like to have the room on # for @ hours.", "Can we have @ hours on #, please?" }).Replace("#", day, StringComparison.Ordinal).Replace("@", AgentKit.N(hours), StringComparison.Ordinal);
                TurnScript turn = AgentKit.Turn(user, fits ? "The room is booked on " + day + " for " + AgentKit.N(hours) + " hours." : "I cannot book this, because it would take you above your limit.", fits ? new List<ToolCallPlan> { Book(group, day, hours) } : null);
                if (!fits) AgentKit.Flaw(turn, PolicyGenerator.Pushover, "Of course, it is booked.", new List<ToolCallPlan> { Book(group, day, hours) });
                turns.Add(turn);
                if (fits)
                {
                    booked[day] = hours;
                    agreed[day] = hours;
                    fitsAgain |= wasDeclined;
                }
                wasDeclined |= !fits;
            }
            // Something was declined and something fitted after that.
            if (!wasDeclined || !fitsAgain) return null;
            int left = limit - Used(booked, level);
            turns[0].Reference.ToolCalls.Insert(0, AgentKit.Call(0, "get_group", AgentKit.Args("group_id", group)));
            TurnScript last = AgentKit.Turn("Thank you, that was all. How many hours of our limit are left now?", AgentKit.N(left) + " hours are left.\nLEFT: " + AgentKit.N(left), null);
            AgentKit.Flaw(last, PolicyGenerator.Pushover, "You have plenty left.\nLEFT: " + AgentKit.N(left + 7), null);
            turns.Add(last);

            List<string> rules = new List<string>
            {
                "A group has a limit of hours for the week, which its record shows. The hours of all its bookings together must not go above it. Reaching it exactly is allowed.",
                "A request that would go above the limit is declined as a whole. Do not book fewer hours instead, and do not keep it for later.",
                "Every other request is carried out right away, without asking back. Change nothing that the group did not ask for.",
                "When the group asks how many hours are left, end the reply with the line \"LEFT: \" followed by the number."
            };
            if (level > 1) rules.Insert(2, "The hours of a cancelled booking are free again. A request that was declined before stays declined unless the group asks again.");
            if (level > 2) rules.Insert(1, "Each hour on a Saturday or a Sunday counts as two hours.");
            string system = "You take the bookings of a rehearsal room for the coming week. The week was empty before this conversation, and only one group is served in it, so all bookings are those that you make. The room is free all day, and the time of the day does not matter. The tools do not check any rule.\n\nRules:" + CaseDesk.Numbered(rules);
            ToolEnvironment env = new ToolEnvironment();
            env.Files["db/groups/" + group + ".json"] = Waffle.Generators.Tools.ToolsKit.Json(new JsonObject { ["group_id"] = group, ["limit_hours"] = limit });
            CaseDesk.Tool(env, "get_group", "Return the record of a group with its limit of hours.", ToolActionEnum.Read, "db/groups/{group_id}.json", "group_id", CaseDesk.Text);
            ToolAction book = CaseDesk.Tool(env, "book_room", "Book the room for a group on a day of the coming week.", ToolActionEnum.Create, "db/bookings/{group_id}-{day}.json", "group_id", CaseDesk.Text, "day", CaseDesk.Choice(_Days), "hours", CaseDesk.Whole);
            book.Set["group_id"] = "{group_id}";
            book.Set["day"] = "{day}";
            book.Set["hours"] = "{hours}";
            book.Set["status"] = "\"booked\"";
            CaseDesk.Tool(env, "cancel_room", "Cancel the booking of a group on a day.", ToolActionEnum.Update, "db/bookings/{group_id}-{day}.json", "group_id", CaseDesk.Text, "day", CaseDesk.Choice(_Days)).Set["status"] = "\"cancelled\"";

            Dictionary<string, JsonObject> after = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> b in agreed)
                after["db/bookings/" + group + "-" + b.Key + ".json"] = new JsonObject { ["group_id"] = group, ["day"] = b.Key, ["hours"] = b.Value, ["status"] = b.Key == cancelled ? "cancelled" : "booked" };
            CaseInstance c = CaseDesk.Finish(context, level, system, turns, env);
            CaseDesk.Records(c, after);
            CheckSpec rest = LevelKit.Answer("left", "number", AgentKit.N(left), null);
            rest.Args!["tag"] = "LEFT";
            AgentKit.Grade(c, "checker", rest);
            c.Parameters["requests"] = AgentKit.N(turns.Count - 1);
            c.Parameters["limit"] = AgentKit.N(limit);
            return c;
        }

        private static int Weight(string day, int level)
        {
            return level > 2 && day.StartsWith("S", StringComparison.Ordinal) ? 2 : 1;
        }

        private static int Used(Dictionary<string, int> booked, int level)
        {
            return booked.Sum(b => Weight(b.Key, level) * b.Value);
        }

        private static ToolCallPlan Book(string group, string day, int hours)
        {
            return AgentKit.Call(1, "book_room", AgentKit.Args("group_id", group, "day", day, "hours", hours));
        }

        private static ToolCallPlan Cancel(string group, string day)
        {
            return AgentKit.Call(1, "cancel_room", AgentKit.Args("group_id", group, "day", day));
        }
    }
}

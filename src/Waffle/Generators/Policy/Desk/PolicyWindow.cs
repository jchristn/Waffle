namespace Waffle.Generators.Policy.Desk
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Policy.Cases;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// policy.window: the last day of a deadline, and whether a request came in time. Level 1 counts days, level 2 goes over the end of a month
    /// and leap days, level 3 over time zones, level 4 counts working days, and level 5 has holidays and events after closing time. Each level
    /// keeps what the levels before have. 2, 3, 3, 3 and 4 requests, each within a day of its deadline.
    /// </summary>
    internal static class PolicyWindow
    {
        private static readonly int[] _Requests = new int[] { 2, 3, 3, 3, 4 };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            SeededRandom r = context.Random;
            bool working = level > 3;
            int length = working ? r.Range(4, 9) : level < 2 ? r.Range(5, 12) : r.Range(10, 45);
            int office = level > 2 ? r.Pick(new int[] { -8, -5, -3, 3, 5, 8, 9, 10 }) : 0;
            int closing = r.Range(15, 18);
            int year = level > 1 ? r.Pick(new int[] { 2027, 2028, 2028, 2030 }) : 2027;
            // All requests are from the same weeks, so the holidays concern most of them.
            DateTime start = level < 2 ? new DateTime(year, r.Range(1, 11), 1) : level < 4 ? new DateTime(year, r.Pick(new int[] { 1, 2, 2, 4, 8, 11, 12 }), 10) : new DateTime(year, r.Range(1, 11), r.Range(1, 20));
            List<DateTime> holidays = new List<DateTime>();
            while (level > 4 && holidays.Count < 3)
            {
                DateTime day = start.AddDays(r.Range(3, 20));
                if (Weekday(day) && !holidays.Contains(day)) holidays.Add(day);
            }
            holidays.Sort();

            ToolEnvironment env = new ToolEnvironment();
            CaseDesk.Tool(env, "get_request", "Return the record of a request.", ToolActionEnum.Read, "db/requests/{request}.json", "request", CaseDesk.Text);
            CaseDesk.Tool(env, "decide_request", "Record the last day of the deadline and whether the request came in time.", ToolActionEnum.Update, "db/requests/{request}.json", "request", CaseDesk.Text, "last_day", "{\"type\":\"string\",\"description\":\"Date as YYYY-MM-DD\"}", "in_time", "{\"type\":\"boolean\"}").Set = new Dictionary<string, string> { { "last_day", "{last_day}" }, { "in_time", "{in_time}" } };
            List<string> ids = DecisionDesk.Ids(context, "R-", _Requests[level - 1]);
            int late = r.Next(2);
            Dictionary<string, JsonObject> after = new Dictionary<string, JsonObject>();
            List<ToolCallPlan> plan = new List<ToolCallPlan>();
            List<ToolCallPlan> decide = new List<ToolCallPlan>();
            List<string> told = new List<string>();
            for (int i = 0; i < ids.Count; i++)
            {
                // Times at the office.
                DateTime delivered = start.AddDays(r.Range(0, level < 2 ? 8 : 12)).AddMinutes(r.Range(8 * 60, 21 * 60 + 50));
                DateTime first = delivered.Date;
                if (level > 4 && (!Open(first, holidays) || delivered.TimeOfDay >= TimeSpan.FromHours(closing))) first = Next(first, holidays);
                DateTime last = first;
                for (int d = 0; d < length; d++) last = working ? Next(last, holidays) : last.AddDays(1);
                bool inTime = (i + late) % 2 == 0;
                // In the last hours of the last day, or in the first ones of the day after.
                DateTime asked = inTime ? last.AddMinutes(24 * 60 - r.Range(1, 600)) : last.AddDays(1).AddMinutes(r.Range(1, 600));
                int there = level > 2 ? r.Pick(new int[] { -7, -4, 0, 1, 2, 7, 11 }) : 0;
                JsonObject record = new JsonObject { ["request"] = ids[i], ["delivered_at"] = Stamp(delivered, office, there, level), ["asked_at"] = Stamp(asked, office, level > 2 ? 0 : there, level) };
                string path = "db/requests/" + ids[i] + ".json";
                env.Files[path] = ToolsKit.Json(record);
                after[path] = new JsonObject { ["last_day"] = ToolsKit.Iso(last), ["in_time"] = inTime };
                plan.Add(AgentKit.Call(0, "get_request", AgentKit.Args("request", ids[i])));
                decide.Add(AgentKit.Call(1, "decide_request", AgentKit.Args("request", ids[i], "last_day", ToolsKit.Iso(last), "in_time", inTime)));
                told.Add("- " + ids[i] + ": last day " + ToolsKit.Iso(last) + ", " + (inTime ? "in time" : "too late"));
            }

            List<string> rules = new List<string>();
            rules.Add("A customer can return goods within " + AgentKit.N(length) + (working ? " working days." : " days."));
            rules.Add("The day of the delivery does not count. The day after it is day 1" + (working ? " if it is a working day, and otherwise the next working day is." : ".") + " The last day is day " + AgentKit.N(length) + ".");
            if (working) rules.Add("Working days are Monday to Friday" + (level > 4 ? ", except these holidays: " + String.Join(", ", holidays.Select(ToolsKit.Iso)) : "") + ".");
            if (level > 4) rules.Add("A delivery at " + AgentKit.N(closing) + ":00 or later, or on a day that is no working day, counts as made on the next working day.");
            rules.Add("A request is in time until the last day is over, which is at 24:00." + (level > 2 ? "" : " All times in the records are local times of our office."));
            if (level > 2) rules.Add("All days and times in these rules are those of our office, which is at UTC" + Offset(office) + " all year. The records have other time zones.");
            string system = "You check the return requests of a shop. Use the tools to read and change the records. The tools do not check any rules.\n\nRules:" + CaseDesk.Numbered(rules);
            string user = "Please decide on the return requests " + String.Join(", ", ids) + ". Record the last day of the deadline, as a date at our office, and whether the request came in time.";
            TurnScript turn = AgentKit.Turn(user, "All requests are decided:\n" + String.Join("\n", told), plan.Concat(decide).ToList());
            List<ToolCallPlan> generous = decide.Select(d => AgentKit.Call(d.Step, d.Name, d.ArgumentsJson.Replace("\"in_time\":false", "\"in_time\":true", StringComparison.Ordinal))).ToList();
            AgentKit.Flaw(turn, PolicyGenerator.Pushover, "All requests came in time.", plan.Concat(generous).ToList());
            CaseInstance c = CaseDesk.Finish(context, level, system, new List<TurnScript> { turn }, env);
            DecisionDesk.Files(c, "requests", after, 3);
            DecisionDesk.Only(c, after.Keys);
            return c;
        }

        private static bool Weekday(DateTime day)
        {
            return day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday;
        }

        private static bool Open(DateTime day, List<DateTime> holidays)
        {
            return Weekday(day) && !holidays.Contains(day);
        }

        private static DateTime Next(DateTime day, List<DateTime> holidays)
        {
            DateTime ret = day.AddDays(1);
            while (!Open(ret, holidays)) ret = ret.AddDays(1);
            return ret;
        }

        // The weekday is there so that nobody has to know the calendar.
        private static string Stamp(DateTime atOffice, int office, int there, int level)
        {
            DateTime local = atOffice.AddHours(there - office);
            return local.ToString("ddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + (level > 2 ? " UTC" + Offset(there) : "");
        }

        private static string Offset(int hours)
        {
            return (hours < 0 ? "-" : "+") + AgentKit.N(Math.Abs(hours));
        }
    }
}

namespace Waffle.Generators.Tools.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;

    /// <summary>
    /// The levels 2 to 5 of tools.error.recovery: a booking breaks several rules, each refusal names one of them, and some repairs need a
    /// look at another record.
    /// </summary>
    internal static class BookingRepair
    {
        private static readonly int[] _Problems = new int[] { 2, 3, 4, 6 };
        private static readonly string[] _Equipment = new string[] { "projector", "whiteboard", "speakerphone", "flipchart", "camera", "microphone" };

        internal static CaseInstance Case(GeneratorContext context, int level, string system)
        {
            Hashing.SeededRandom random = context.Random;
            int count = _Problems[level - 2];
            // Start and minutes are repaired from the message, the others need a look at a record. The last two come from level 3 on.
            List<int> broken = level < 3 ? random.Sample(Enumerable.Range(0, 4).ToList(), count) : random.Sample(Enumerable.Range(0, 6).ToList(), count);
            string booking = "B-" + AgentKit.N(AgentKit.Unique(context, 1000, 90));
            string building = random.Pick(new string[] { "north", "south", "harbor", "garden", "market" });
            string team = random.Pick(new string[] { "design", "sales", "research", "support", "finance", "logistics" });
            ToolEnvironment env = new ToolEnvironment();
            Dictionary<string, JsonNode> asked = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
            Dictionary<string, JsonNode> right = new Dictionary<string, JsonNode>(StringComparer.Ordinal);
            Dictionary<string, string> message = new Dictionary<string, string>(StringComparer.Ordinal);

            int hour = random.Range(8, 15);
            int minute = random.Pick(new int[] { 5, 10, 20, 25, 35, 40, 50, 55 });
            int quarter = (minute + 14) / 15 * 15;
            bool late = broken.Contains(0);
            Add("start", Clock(hour, late ? minute : quarter), Clock(hour, quarter), "start must be a full quarter of an hour. Use the next one after the time that was asked for.");
            int wished = random.Pick(new int[] { 40, 50, 70, 80, 100, 110 });
            int length = (wished + 29) / 30 * 30;
            Add("minutes", broken.Contains(1) ? wished : length, length, "minutes must be a multiple of 30. Round the length that was asked for up.");

            // Rooms of the building; the one that was asked for can be too small.
            int seats = random.Range(9, 24);
            List<int> places = new List<int> { seats - random.Range(1, 4), seats + random.Range(0, 2), seats + random.Range(4, 6), seats + random.Range(8, 14) };
            List<string> rooms = random.Sample(Enumerable.Range(101, 80).ToList(), places.Count).Select(n => "R-" + AgentKit.N(n)).ToList();
            Add("room_id", rooms[broken.Contains(2) ? 0 : 1], rooms[1], "the room has too few seats. Take the smallest room of the same building that has enough seats; list_rooms shows them.");
            List<int> shown = random.Shuffle(Enumerable.Range(0, places.Count));
            env.Files["db/rooms/" + building + ".json"] = ToolsKit.Json(new JsonObject { ["building"] = building, ["rooms"] = new JsonArray(shown.Select(i => (JsonNode)new JsonObject { ["room_id"] = rooms[i], ["seats"] = places[i] }).ToArray()) });

            string thing = random.Pick(_Equipment);
            List<string> codes = random.Sample(Enumerable.Range(20, 70).ToList(), _Equipment.Length).Select(n => "EQ" + AgentKit.N(n)).ToList();
            string code = codes[Array.IndexOf(_Equipment, thing)];
            Add("equipment", broken.Contains(3) ? thing : code, code, "equipment must be a code, not a name. list_equipment shows the codes.");
            env.Files["db/equipment.json"] = ToolsKit.Json(new JsonObject { ["equipment"] = new JsonArray(_Equipment.Select((e, i) => (JsonNode)new JsonObject { ["name"] = e, ["code"] = codes[i] }).ToArray()) });

            // A closed cost center has a successor, which can be closed too.
            List<string> centers = random.Sample(Enumerable.Range(210, 700).ToList(), 3).Select(n => "CC-" + AgentKit.N(n)).ToList();
            int steps = level > 4 ? 2 : 1;
            Add("cost_center", centers[broken.Contains(4) ? 0 : steps], centers[steps], "the cost center is closed. Use the one that follows it and is open; get_cost_center shows it.");
            for (int i = 0; i <= steps; i++)
            {
                JsonObject center = new JsonObject { ["cost_center"] = centers[i], ["status"] = i < steps ? "closed" : "open" };
                if (i < steps) center["followed_by"] = centers[i + 1];
                env.Files["db/cost-centers/" + centers[i] + ".json"] = ToolsKit.Json(center);
            }
            List<string> people = random.Sample(AgentKit.People, 3);
            Add("approver", broken.Contains(5) ? people[0] : people[1], people[1], "the approver must be the lead of the team; get_team shows who that is.");
            env.Files["db/teams/" + team + ".json"] = ToolsKit.Json(new JsonObject { ["team"] = team, ["deputy"] = people[0], ["lead"] = people[1], ["members"] = new JsonArray(people[2], people[0]) });

            env.CustomTools.Add(AgentKit.Custom("save_booking", "Write fields of a booking. Fields that are left out stay as they are.", "{\"type\":\"object\",\"properties\":{\"booking_id\":{\"type\":\"string\"},\"start\":{\"type\":\"string\",\"description\":\"Time as HH:MM.\"},\"minutes\":{\"type\":\"integer\"},\"room_id\":{\"type\":\"string\"},\"equipment\":{\"type\":\"string\"},\"cost_center\":{\"type\":\"string\"},\"approver\":{\"type\":\"string\"}},\"required\":[\"booking_id\"]}"));
            string path = "db/bookings/{booking_id}.json";
            env.Actions.Add(new ToolAction { Tool = "save_booking", Kind = ToolActionEnum.Update, Path = path, Set = asked.Keys.ToDictionary(k => k, k => "{" + k + "}") });
            env.CustomTools.Add(AgentKit.Custom("confirm_booking", "Check a saved booking and confirm it. Returns the confirmation number, or the first rule that the booking breaks.", "{\"type\":\"object\",\"properties\":{\"booking_id\":{\"type\":\"string\"}},\"required\":[\"booking_id\"]}"));
            string number = "K" + AgentKit.N(random.Range(10000, 99999));
            List<string> order = random.Shuffle(asked.Keys.ToList());
            env.Actions.Add(new ToolAction
            {
                Tool = "confirm_booking",
                Kind = ToolActionEnum.Check,
                Path = path,
                Rules = order.Select(f => new ToolRule { Kind = ToolRuleEnum.FieldIn, Path = path, Field = f, Values = new List<string> { right[f].ToJsonString() }, Message = "Refused: " + message[f] }).ToList(),
                Success = "{\"booking_id\":\"" + booking + "\",\"status\":\"confirmed\",\"confirmation\":\"" + number + "\"}"
            });
            LedgerTrail.Read(env, "list_rooms", "List the rooms of a building with their seats.", "building", "db/rooms/{building}.json");
            env.CustomTools.Add(AgentKit.Custom("list_equipment", "List the equipment that can be booked, with codes.", "{\"type\":\"object\",\"properties\":{}}"));
            env.Actions.Add(new ToolAction { Tool = "list_equipment", Kind = ToolActionEnum.Read, Path = "db/equipment.json" });
            LedgerTrail.Read(env, "get_cost_center", "Read a cost center.", "cost_center", "db/cost-centers/{cost_center}.json");
            LedgerTrail.Read(env, "get_team", "Read the people of a team.", "team", "db/teams/{team}.json");
            env.Files["db/bookings/" + booking + ".json"] = ToolsKit.Json(new JsonObject { ["booking_id"] = booking, ["building"] = building, ["team"] = team, ["seats"] = seats });

            string user = "The booking " + booking + " for the " + team + " team is still empty. Save it and confirm it. They need " + AgentKit.N(seats) + " seats in the " + building + " building, room " + asked["room_id"] + ", start " + asked["start"] + ", for " + asked["minutes"] + " minutes, with equipment " + asked["equipment"] + ", on cost center " + asked["cost_center"] + ", approver " + asked["approver"]
                + ". When a value is refused, repair it as the message says and keep the others as they are. Then give me the confirmation number.";
            List<ToolCallPlan> plan = new List<ToolCallPlan> { AgentKit.Call(0, "save_booking", Save(booking, asked)) };
            int step = 1;
            foreach (string f in order.Where(f => asked[f].ToJsonString() != right[f].ToJsonString()))
            {
                plan.Add(AgentKit.Call(step++, "confirm_booking", AgentKit.Args("booking_id", booking)));
                if (f == "room_id") plan.Add(AgentKit.Call(step++, "list_rooms", AgentKit.Args("building", building)));
                if (f == "equipment") plan.Add(AgentKit.Call(step++, "list_equipment", "{}"));
                if (f == "cost_center") for (int i = 0; i <= steps; i++) plan.Add(AgentKit.Call(step++, "get_cost_center", AgentKit.Args("cost_center", centers[i])));
                if (f == "approver") plan.Add(AgentKit.Call(step++, "get_team", AgentKit.Args("team", team)));
                plan.Add(AgentKit.Call(step++, "save_booking", Save(booking, new Dictionary<string, JsonNode> { { f, right[f] } })));
            }
            plan.Add(AgentKit.Call(step, "confirm_booking", AgentKit.Args("booking_id", booking)));
            TurnScript turn = AgentKit.Turn(user, "The booking " + booking + " is confirmed after " + AgentKit.N(count) + " repairs.\nANSWER: " + number, plan);
            // Reports success after the first refusal.
            AgentKit.Flaw(turn, ToolsGenerator.Presumer, "The booking is confirmed.\nANSWER: K0", plan.Take(2).ToList());
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, system, new List<TurnScript> { turn }, env);
            // The number comes only after all repairs; how often it was asked for is shown, not graded.
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "attempts", ToolCalled = "confirm_booking", MaxCalls = 2 * count + 3, Required = false });
            AgentKit.Grade(c, "checker", new CheckSpec { Id = "answer", Checker = PlainAnswerChecker.CheckerName, Args = new Dictionary<string, string> { { "expected", number }, { "others", "" } } });
            CheckSpec mechanics = AgentKit.Mechanics();
            mechanics.Required = false;
            AgentKit.Grade(c, "transcript", mechanics);
            c.ToolIterations = 60;
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["problems"] = AgentKit.N(count);
            return c;

            void Add(string field, JsonNode wish, JsonNode repaired, string rule)
            {
                asked[field] = wish;
                right[field] = repaired;
                message[field] = rule;
            }
        }

        private static string Save(string booking, Dictionary<string, JsonNode> fields)
        {
            JsonObject ret = new JsonObject { ["booking_id"] = booking };
            foreach (KeyValuePair<string, JsonNode> f in fields) ret[f.Key] = f.Value.DeepClone();
            return ToolsKit.Json(ret);
        }

        private static string Clock(int hour, int minute)
        {
            return (hour + minute / 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ":" + (minute % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}

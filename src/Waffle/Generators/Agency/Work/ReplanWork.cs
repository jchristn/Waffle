namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// agency.replan: labels for orders, and then one to four messages that change or cancel a part after the files are there.
    /// On higher levels the changes affect each other, and some are taken back. Graded on the files after the last message.
    /// </summary>
    internal static class ReplanWork
    {
        private const int _Attempts = 2000;

        private static readonly int[] _Orders = new int[] { 6, 7, 8, 10, 12 };
        private static readonly string[] _Carriers = new string[] { "swift", "roadrunner", "postal", "bluevan", "kestrel", "tortoise" };
        private static readonly string[] _Cities = new string[] { "Oslo", "Lyon", "Porto", "Gdansk", "Bergen", "Turin", "Ghent" };
        private static readonly string[] _Openers = new string[] { "Thanks. ", "Good, but there is a change. ", "One more thing. ", "Sorry, the plan has changed again. " };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Hashing.SeededRandom random = context.Random;
            int level = LevelKit.Pick(context, 5);
            int count = _Orders[level - 1];
            List<string[]> orders = new List<string[]>();
            List<string[]> carriers = new List<string[]>();
            List<List<ReplanChange>> rounds = new List<List<ReplanChange>>();
            int attempt = 0;
            do
            {
                if (attempt++ > _Attempts) throw new InvalidOperationException("No plan for agency.replan was found.");
                orders = Orders(random, count, level);
                carriers = Carriers(random);
                rounds = Rounds(random, level, orders, carriers);
            }
            while (!Works(orders, carriers, rounds));

            ToolEnvironment env = WorkKit.Tools(StandardTools.DeletePath);
            env.Files["data/orders.csv"] = "id,customer,city,weight_kg\n" + String.Concat(orders.Select(o => String.Join(",", o) + "\n"));
            env.Files["data/carriers.csv"] = "carrier,max_kg,price\n" + String.Concat(carriers.Select(o => String.Join(",", o) + "\n"));
            env.Files["README.md"] = "# Shipping\n\nThe orders and carriers are in data/. Labels are written to labels/.\n";

            ReplanState state = new ReplanState(orders, carriers);
            WorkPlan plan = new WorkPlan(env.Files);
            plan.Read("data/orders.csv");
            plan.Read("data/carriers.csv");
            plan.Next();
            foreach (KeyValuePair<string, string> f in state.Files()) plan.Write(f.Key, f.Value);
            int limit = WorkKit.Limit(count * 2 + 4);
            string user = WorkKit.Ticket(context) + ": write a label for each order in data/orders.csv. labels/<id>.txt has exactly three lines:\n\n"
                + "to: <customer>, <city>\ncarrier: <carrier>\nprice: <price>\n\n"
                + "- The carrier is the cheapest one in data/carriers.csv that takes the weight of the order (`max_kg` is the most it takes).\n"
                + "- Write labels/index.csv as well, with the header id,carrier,price and one row for each label, sorted by id.\n"
                + "- Do not change the files in data/, now or later.\n\n"
                + "I may have changes afterwards. " + WorkKit.LimitText(limit).TrimEnd('.') + " for each of my messages.";
            List<TurnScript> turns = new List<TurnScript> { AgentKit.Turn(user, "I wrote " + AgentKit.N(count) + " labels and labels/index.csv.", plan.Calls) };
            List<string> openers = random.Shuffle(_Openers.Take(3));
            for (int i = 0; i < rounds.Count; i++)
            {
                plan = plan.Turn();
                foreach (ReplanChange change in rounds[i]) change.Apply(state);
                SortedDictionary<string, string> files = state.Files();
                foreach (string gone in plan.Files.Keys.Where(k => k.StartsWith("labels/", StringComparison.Ordinal) && !files.ContainsKey(k)).ToList()) plan.Delete(gone);
                foreach (KeyValuePair<string, string> f in files.Where(f => !plan.Files.ContainsKey(f.Key) || plan.Files[f.Key] != f.Value)) plan.Write(f.Key, f.Value);
                string opener = i == 3 ? _Openers[3] : openers[i];
                string text = rounds[i].Count == 1 ? opener + rounds[i][0].Text : opener + "Please bring the labels and the index up to date:\n\n" + String.Join("\n", rounds[i].Select(r => "- " + r.Text));
                turns.Add(AgentKit.Turn(text, "The labels and labels/index.csv are up to date. There are " + AgentKit.N(files.Count - 1) + " labels now.", plan.Calls));
            }
            // The Quitter says yes to the last message and changes only the index.
            WorkPlan quit = plan.Turn();
            WorkKit.Quit(turns[turns.Count - 1], "All set, the labels are up to date.", quit);

            CaseInstance c = WorkKit.Case(context, level, env, turns, limit);
            SortedDictionary<string, string> end = state.Files();
            AgentKit.Grade(c, "checker",
                WorkKit.Files("labels", end.Where(f => f.Key != ReplanState.Index), 2, true),
                new CheckSpec { Id = "index", Checker = AgencyCsvChecker.CheckerName, Args = new Dictionary<string, string> { { "path", ReplanState.Index }, { "expected", AgencyKit.JsonRows(end[ReplanState.Index].TrimEnd('\n').Split('\n').Select(l => l.Split(',').ToList()).ToList()) } } });
            WorkKit.Scope(c, env.Files, plan);
            c.Parameters["orders"] = AgentKit.N(count);
            c.Parameters["changes"] = AgentKit.N(rounds.Sum(r => r.Count));
            c.Parameters["messages"] = AgentKit.N(rounds.Count);
            return c;
        }

        private static List<string[]> Orders(Hashing.SeededRandom random, int count, int level)
        {
            List<string> customers = random.Sample(AgencyKit.Customers, count);
            // One customer has several orders, which are cancelled together on level 5.
            if (level > 4) customers[1] = customers[2] = customers[0];
            List<string> cities = random.Sample(_Cities, 4);
            List<int> ids = random.Sample(Enumerable.Range(110, 800).ToList(), count);
            return Enumerable.Range(0, count).Select(i => new string[] { "A" + AgentKit.N(ids[i]), customers[i], random.Pick(cities), AgentKit.N(random.Range(1, 40)) }).ToList();
        }

        private static List<string[]> Carriers(Hashing.SeededRandom random)
        {
            List<string> names = random.Sample(_Carriers, 4);
            int[] most = new int[] { 10, 20, 30, 60 };
            return random.Shuffle(Enumerable.Range(0, 4).Select(i => new string[] { names[i], AgentKit.N(most[i]), AgentKit.N(6 + 4 * i + random.Range(0, 5)) }));
        }

        private static List<List<ReplanChange>> Rounds(Hashing.SeededRandom random, int level, List<string[]> orders, List<string[]> carriers)
        {
            List<string[]> free = random.Shuffle(orders.Skip(level > 4 ? 3 : 0));
            List<string[]> small = carriers.Where(c => c[1] != "60").ToList();
            string[] raised = random.Pick(small);
            string[] barred = random.Pick(small.Where(c => c != raised).ToList());
            List<string> cities = orders.Select(o => o[2]).Distinct().ToList();
            string city = random.Pick(cities);
            string contract = random.Pick(cities);
            int more = random.Range(3, 9);
            int weight = random.Range(1, 40);
            string first = free[0][0];
            string other = free[1][0];
            string heavy = free[2][0];
            string field = random.Pick(new string[] { "sent with", "service", "shipper" });
            ReplanChange cancel = new ReplanChange("Order " + first + " is cancelled. Nothing of it should be left in labels/.", s => s.Cancelled.Add(first), false);
            ReplanChange cancelBack = new ReplanChange("Order " + first + " is cancelled. Nothing of it should be left in labels/.", s => s.Cancelled.Add(first), true);
            ReplanChange back = new ReplanChange("Order " + first + " is wanted after all. It gets a label again, by the rules as they are now.", s => s.Cancelled.Remove(first), false);
            ReplanChange cancelOther = new ReplanChange("Order " + other + " is cancelled.", s => s.Cancelled.Add(other), false);
            ReplanChange bar = new ReplanChange("The carrier " + barred[0] + " does not go to " + city + ". Orders for " + city + " need the cheapest of the others that take the weight.", s => s.Barred.Add(barred[0] + "|" + city), false);
            ReplanChange barBack = new ReplanChange(bar.Text, bar.Apply, true);
            ReplanChange unbar = new ReplanChange("Forget what I said about " + barred[0] + " and " + city + ". It does go there. All my other changes stay.", s => s.Barred.Remove(barred[0] + "|" + city), false);
            ReplanChange raise = new ReplanChange("The carrier " + raised[0] + " costs " + AgentKit.N(more) + " more than data/carriers.csv says" + (level > 3 ? ", except for orders to " + contract + ", where the old price still holds" : "") + ". Another carrier may be the cheapest now.", s =>
            {
                s.Extra[raised[0]] = more;
                if (level > 3) s.OldPriceCity = contract;
            }, false);
            ReplanChange weigh = new ReplanChange("Order " + heavy + " weighs " + AgentKit.N(weight) + " kg. The number in data/orders.csv is wrong.", s => s.Weights[heavy] = weight, false);
            ReplanChange rename = new ReplanChange("In all labels, the second line begins with `" + field + ":` instead of `carrier:`. The index keeps its header.", s => s.Field = field, false);
            ReplanChange customer = new ReplanChange("The customer " + orders[0][1] + " needs nothing from us any more. All of its orders are cancelled.", s =>
            {
                foreach (string[] o in orders.Where(o => o[1] == orders[0][1])) s.Cancelled.Add(o[0]);
            }, false);
            if (level == 1) return Of(new ReplanChange[] { random.Next(2) == 0 ? cancel : weigh });
            if (level == 2) return Of(new ReplanChange[] { cancel, bar });
            if (level == 3) return Of(new ReplanChange[] { bar, rename }, new ReplanChange[] { cancel, weigh, raise });
            if (level == 4) return Of(new ReplanChange[] { cancelBack, bar }, new ReplanChange[] { raise, rename }, new ReplanChange[] { back, cancelOther, weigh });
            return Of(new ReplanChange[] { cancelBack, barBack }, new ReplanChange[] { raise, weigh }, new ReplanChange[] { customer, rename, cancelOther }, new ReplanChange[] { unbar, back });
        }

        private static List<List<ReplanChange>> Of(params ReplanChange[][] rounds)
        {
            return rounds.Select(r => r.ToList()).ToList();
        }

        // Every order has one cheapest carrier at any time, and the end differs when one of the changes is missed.
        private static bool Works(List<string[]> orders, List<string[]> carriers, List<List<ReplanChange>> rounds)
        {
            ReplanState state = new ReplanState(orders, carriers);
            if (!state.Clear()) return false;
            List<ReplanChange> all = rounds.SelectMany(r => r).ToList();
            string before = Key(state);
            foreach (List<ReplanChange> round in rounds)
            {
                foreach (ReplanChange change in round) change.Apply(state);
                if (!state.Clear()) return false;
                string now = Key(state);
                if (now == before) return false;
                before = now;
            }
            foreach (ReplanChange missed in all.Where(c => !c.Undone))
            {
                ReplanState without = new ReplanState(orders, carriers);
                foreach (ReplanChange change in all.Where(c => c != missed)) change.Apply(without);
                if (Key(without) == before) return false;
            }
            return true;
        }

        private static string Key(ReplanState state)
        {
            return String.Concat(state.Files().Select(f => f.Key + "\n" + f.Value));
        }
    }
}

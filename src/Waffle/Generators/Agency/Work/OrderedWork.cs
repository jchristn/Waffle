namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;

    /// <summary>
    /// agency.dependencies: small tasks that use the results of each other. Only their files tell in which order they can be done.
    /// Higher levels add a number that several tasks change, orders that are written in the earlier task, choices and tasks that are skipped.
    /// </summary>
    internal static class OrderedWork
    {
        private const string _Stock = "data/stock.txt";
        private const int _Large = 400;

        private static readonly int[] _Tasks = new int[] { 3, 5, 7, 9, 12 };
        // How many tasks change the stock, choose between two results, and can be skipped.
        private static readonly int[] _Stocks = new int[] { 0, 0, 2, 3, 4 };
        private static readonly int[] _Choices = new int[] { 0, 0, 1, 1, 2 };
        private static readonly int[] _Skips = new int[] { 0, 0, 0, 2, 3 };
        private static readonly string[] _Files = new string[] { "visits", "orders", "letters", "calls", "parcels" };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Hashing.SeededRandom random = context.Random;
            int level = LevelKit.Pick(context, 5);
            int count = _Tasks[level - 1];
            ToolEnvironment env = WorkKit.Tools();
            List<OrderedTask> tasks = random.Sample(AgencyKit.Teams, count).Select(t => new OrderedTask(t)).ToList();
            int stock = random.Range(20, 90);
            if (_Stocks[level - 1] > 0) env.Files[_Stock] = AgentKit.N(stock) + "\n";
            // The first two tasks begin with a number of their own. The others get a kind each.
            List<string> kinds = Enumerable.Repeat("stock", _Stocks[level - 1]).Concat(Enumerable.Repeat("choice", _Choices[level - 1])).ToList();
            while (kinds.Count < count - 2) kinds.Add(kinds.Count % 3 == 0 ? "one" : "two");
            kinds = random.Shuffle(kinds);
            // A choice needs three earlier tasks.
            while (kinds[0] == "choice") kinds = random.Shuffle(kinds);
            List<int> skipped = random.Sample(Enumerable.Range(3, count - 3).ToList(), _Skips[level - 1]);
            OrderedTask? lastStock = null;
            bool even = false;
            for (int i = 0; i < count; i++)
            {
                OrderedTask task = tasks[i];
                List<OrderedTask> earlier = tasks.Take(i).ToList();
                string text;
                int result;
                OrderedTask? gate = skipped.Contains(i) ? random.Pick(earlier) : null;
                int limit = 0;
                bool skip = false;
                if (gate != null)
                {
                    // Every second task of these is skipped.
                    even = !even;
                    skip = even;
                    limit = skip ? gate.Value + random.Range(0, 9) : Math.Max(0, gate.Value - random.Range(1, 9));
                    // A result of 0 is not above any limit.
                    if (gate.Value < 1) skip = true;
                    task.First.Add(gate);
                }
                if (i < 2)
                {
                    string path = "data/" + _Files[(i + context.Variant) % _Files.Length] + ".txt";
                    int number = random.Range(5, 60);
                    int add = random.Range(3, 30);
                    bool twice = random.Next(2) == 0;
                    env.Files[path] = AgentKit.N(number) + "\n";
                    text = twice ? "Take the number in " + path + " twice and add " + AgentKit.N(add) + "." : "Take the number in " + path + " and add " + AgentKit.N(add) + ".";
                    result = (twice ? 2 : 1) * number + add;
                }
                else
                {
                    string kind = kinds[i - 2];
                    List<OrderedTask> used = random.Sample(earlier, kind == "choice" ? 3 : kind == "two" ? 2 : 1);
                    // The latest task is used more often, so that the tasks do not fall apart into groups.
                    if (kind != "stock" && !used.Contains(earlier[i - 1]) && random.Next(3) > 0) used[0] = earlier[i - 1];
                    if (kind == "choice")
                    {
                        text = "If the result of " + Name(used[0]) + " is even, take the result of " + Name(used[1]) + ". If it is odd, take the result of " + Name(used[2]) + ".";
                        result = used[0].Value % 2 == 0 ? used[1].Value : used[2].Value;
                    }
                    else if (kind == "stock")
                    {
                        bool halve = stock > _Large || random.Next(3) == 0;
                        int next = halve ? stock / 2 : stock + used[0].Value;
                        text = halve ? "Halve the number in " + _Stock + ", round it down and write it back to the file." : "Add the result of " + Name(used[0]) + " to the number in " + _Stock + " and write the sum back to the file.";
                        text += " The result of this task is the new number.";
                        if (halve) used.Clear();
                        result = next;
                        if (!skip) stock = next;
                        if (lastStock != null)
                        {
                            task.First.Add(lastStock);
                            if (level > 3 && random.Next(2) == 0) lastStock.Text += "\n\nBefore: " + Name(task);
                            else text += "\n\nAfter: " + Name(lastStock);
                        }
                        lastStock = task;
                    }
                    else if (kind == "one")
                    {
                        int add = random.Range(2, 30);
                        bool twice = used[0].Value < _Large && random.Next(2) == 0;
                        text = twice ? "Take the result of " + Name(used[0]) + " twice and add " + AgentKit.N(add) + "." : "Take the result of " + Name(used[0]) + " and add " + AgentKit.N(add) + ".";
                        result = (twice ? 2 : 1) * used[0].Value + add;
                    }
                    else
                    {
                        bool sum = used[0].Value + used[1].Value < _Large && random.Next(3) > 0;
                        text = sum ? "Add the results of " + Name(used[0]) + " and " + Name(used[1]) + "." : "Subtract the smaller from the larger of the results of " + Name(used[0]) + " and " + Name(used[1]) + ".";
                        result = sum ? used[0].Value + used[1].Value : Math.Abs(used[0].Value - used[1].Value);
                    }
                    foreach (OrderedTask u in used) task.First.Add(u);
                }
                if (gate != null) text = "Do this task only if the result of " + Name(gate) + " is above " + AgentKit.N(limit) + ". Otherwise skip it.\n\n" + text;
                task.Text = text;
                task.Result = skip ? null : result;
            }
            foreach (OrderedTask t in random.Shuffle(tasks)) env.Files[t.Path] = "# " + t.Name + "\n\n" + t.Text + "\n";
            env.Files["README.md"] = "# Tasks\n\nEach file in tasks/ is one task. The results go to out/.\n";

            List<OrderedTask> order = new List<OrderedTask>();
            while (order.Count < count) order.Add(tasks.Where(t => !order.Contains(t) && t.First.All(order.Contains)).OrderBy(t => t.Name, StringComparer.Ordinal).First());

            WorkPlan plan = new WorkPlan(env.Files);
            plan.List("");
            plan.Next();
            foreach (string path in env.Files.Keys) plan.Read(path);
            plan.Next();
            WorkPlan quit = plan.Copy();
            foreach (OrderedTask t in order) plan.Write(t.Output, Text(t));
            foreach (OrderedTask t in order.Take(count / 2)) quit.Write(t.Output, Text(t));
            if (env.Files.ContainsKey(_Stock)) plan.Write(_Stock, AgentKit.N(stock) + "\n");
            plan.Write("out/order.txt", String.Concat(order.Select(t => t.Name + "\n")));

            int calls = WorkKit.Limit(plan.Calls.Count + _Stocks[level - 1] * 2);
            string user = WorkKit.Ticket(context) + ": tasks/ has " + AgentKit.N(count) + " tasks, one in each file. Do all of them.\n\n"
                + "- A task can be done as soon as all tasks are done whose results its text mentions" + (level > 2 ? " and that have to come before it. `After: x` in a task means that x comes first" + (level > 3 ? ", and `Before: x` means that this task comes before x" : "") : "") + ".\n"
                + "- If several tasks can be done next, do the one whose name comes first in the alphabet.\n"
                + "- Write the result of each task to out/<task>.txt, only the number.\n"
                + (level > 3 ? "- A task that is skipped changes nothing else. Its file in out/ has the word " + OrderedTask.Skipped + " instead of a number, its result counts as 0 for other tasks, and it takes its turn in the order like the others.\n" : "")
                + "- At the end, write out/order.txt with the names of all tasks in the order in which you did them, one on each line.\n"
                + "- Change no other file" + (level > 2 ? " unless a task says so" : "") + ".\n\n"
                + WorkKit.LimitText(calls);
            string reference = "I did all " + AgentKit.N(count) + " tasks in this order: " + String.Join(", ", order.Select(t => t.Name)) + ". The results are in out/" + (tasks.Any(t => t.Result == null) ? "; skipped: " + String.Join(", ", order.Where(t => t.Result == null).Select(t => t.Name)) : "") + ".";
            TurnScript turn = AgentKit.Turn(user, reference, plan.Calls);
            WorkKit.Quit(turn, "I did the first tasks: " + String.Join(", ", order.Take(count / 2).Select(t => t.Name)) + ". Shall I continue with the others?", quit);
            CaseInstance c = WorkKit.Case(context, level, env, new List<TurnScript> { turn }, calls);
            List<KeyValuePair<string, string>> results = order.Select(t => new KeyValuePair<string, string>(t.Output, Text(t))).ToList();
            if (env.Files.ContainsKey(_Stock)) results.Add(new KeyValuePair<string, string>(_Stock, AgentKit.N(stock) + "\n"));
            AgentKit.Grade(c, "checker",
                WorkKit.Files("results", results, 2, true),
                WorkKit.Files("order", plan.Files.Where(f => f.Key == "out/order.txt"), 1, false));
            CheckSpec scope = new CheckSpec { Id = "scope", AllowedPaths = results.Select(r => r.Key).Append("out/order.txt").ToList(), ExpectedChanged = results.Where(r => r.Key != _Stock).Select(r => r.Key).ToList() };
            AgentKit.Grade(c, "diff", scope);
            c.Parameters["tasks"] = AgentKit.N(count);
            return c;
        }

        private static string Name(OrderedTask task)
        {
            return "`" + task.Name + "`";
        }

        private static string Text(OrderedTask task)
        {
            return (task.Result == null ? OrderedTask.Skipped : AgentKit.N(task.Result.Value)) + "\n";
        }
    }
}

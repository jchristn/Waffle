namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Reasoning.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.constraints.schedule: assign N tasks to time slots with two rooms, ordering constraints and pairs
    /// that cannot share a slot. Built from a hidden valid schedule, so a solution exists; any valid schedule passes
    /// (checker scheduleValid).
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class ScheduleGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningSchedule"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int minTasks = context.GetInt("minTasks", 4);
            int maxTasks = context.GetInt("maxTasks", 7);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { SchedulePuzzles.Case(context, level) };
            int n = context.Random.Range(minTasks, maxTasks);
            int slots = (n + 1) / 2 + 1;
            const int capacity = 2;
            List<string> tasks = Enumerable.Range(0, n).Select(i => ((char)('A' + i)).ToString()).ToList();
            int[] slotOf = new int[n];
            List<int> free = new List<int>();
            for (int s = 1; s <= slots; s++) for (int k = 0; k < capacity; k++) free.Add(s);
            free = context.Random.Shuffle(free);
            for (int i = 0; i < n; i++) slotOf[i] = free[i];

            List<string> before = new List<string>();
            List<string> apart = new List<string>();
            List<int> order = context.Random.Shuffle(Enumerable.Range(0, n * n));
            foreach (int pair in order)
            {
                int a = pair / n;
                int b = pair % n;
                if (a == b) continue;
                if (slotOf[a] < slotOf[b] && before.Count < Math.Min(4, n - 1) && !before.Contains(tasks[b] + ">" + tasks[a])) before.Add(tasks[a] + ">" + tasks[b]);
                else if (a < b && slotOf[a] != slotOf[b] && apart.Count < 2) apart.Add(tasks[a] + "|" + tasks[b]);
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("Schedule ").Append(n).Append(" tasks (").Append(CaseKit.Series(tasks)).Append(") into time slots 1 to ").Append(slots).Append(". ");
            sb.Append("Each task takes exactly one slot. There are two rooms, so at most two tasks can share a slot.\n\nConstraints:\n");
            foreach (string b in before) sb.Append("- Task ").Append(b.Split('>')[0]).Append(" must be in an earlier slot than task ").Append(b.Split('>')[1]).Append(".\n");
            foreach (string p in apart) sb.Append("- Tasks ").Append(p.Split('|')[0]).Append(" and ").Append(p.Split('|')[1]).Append(" need the same person, so they cannot share a slot.\n");
            sb.Append("\nGive one line per task in the form <task>: <slot>, for example A: 1. Any schedule that meets every constraint is accepted.");

            StringBuilder reference = new StringBuilder();
            for (int i = 0; i < n; i++) reference.Append(tasks[i]).Append(": ").Append(slotOf[i]).Append('\n');
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), reference.ToString().TrimEnd());
            c.Parameters["tasks"] = CaseKit.I(n);
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            CaseKit.Grader(c, "checker", CaseKit.Checker("schedule", "scheduleValid", new Dictionary<string, string>
            {
                ["tasks"] = String.Join(",", tasks),
                ["slots"] = CaseKit.I(slots),
                ["capacity"] = CaseKit.I(capacity),
                ["before"] = String.Join(";", before),
                ["apart"] = String.Join(";", apart)
            }));
            return new List<CaseInstance> { c };
        }
    }
}

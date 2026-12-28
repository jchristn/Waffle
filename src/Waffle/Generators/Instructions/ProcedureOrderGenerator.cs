namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Instructions.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// instructions.procedure.order: a numbered procedure of 4 to 6 arithmetic steps that must be done and reported
    /// in order ("Step n: value"). Order-dependent operations make skipping or reordering visible. Graded by the
    /// procedureSteps checker (checks id.order and id.values).
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class ProcedureOrderGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsProcedure"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { StepProgram.Case(context, level) };
            int steps = context.Random.Range(4, 6);
            long value = context.Random.Range(3, 20);
            long start = value;
            List<string> text = new List<string>();
            List<long> results = new List<long>();
            List<long> flawResults = new List<long>();
            List<int> ops = new List<int>();
            for (int i = 0; i < steps; i++)
            {
                int op = i % 2 == 0 ? context.Random.Range(0, 1) : context.Random.Range(2, 3);
                int arg = op == 2 ? context.Random.Range(2, 4) : context.Random.Range(3, 15);
                ops.Add(op * 100 + arg);
                value = Apply(value, op, arg);
                text.Add(Describe(op, arg));
                results.Add(value);
            }
            // The Forgetter does the steps in the wrong order: second step first, then the rest.
            List<int> order = new List<int> { 1, 0 };
            order.AddRange(Enumerable.Range(2, steps - 2));
            long fv = start;
            StringBuilder flaw = new StringBuilder();
            foreach (int i in order)
            {
                fv = Apply(fv, ops[i] / 100, ops[i] % 100);
                flaw.Append("Step ").Append(i + 1).Append(": ").Append(fv).Append('\n');
            }

            StringBuilder prompt = new StringBuilder();
            prompt.Append("Start with the number ").Append(start).Append(" and carry out these steps in order, each on the result of the step before:\n\n");
            for (int i = 0; i < steps; i++) prompt.Append(i + 1).Append(". ").Append(text[i]).Append('\n');
            prompt.Append("\nAfter each step, report the result on its own line in the form Step <n>: <result>, in step order.");
            string reference = String.Join("\n", results.Select((r, i) => "Step " + (i + 1) + ": " + r));
            CaseInstance c = CaseKit.Single(context, null, null, prompt.ToString(), reference);
            c.Parameters["steps"] = CaseKit.I(steps);
            CaseKit.Grader(c, "checker", CaseKit.Checker("steps", "procedureSteps", new Dictionary<string, string> { ["expected"] = String.Join("|", results) }));
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, flaw.ToString().TrimEnd());
            if (level > 0)
            {
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            }
            return new List<CaseInstance> { c };
        }

        private static long Apply(long v, int op, int arg)
        {
            switch (op)
            {
                case 0: return v + arg;
                case 1: return v - arg;
                case 2: return v * arg;
                default: return v < 0 ? v * 10 - arg % 10 : v * 10 + arg % 10;
            }
        }

        private static string Describe(int op, int arg)
        {
            switch (op)
            {
                case 0: return "Add " + arg + ".";
                case 1: return "Subtract " + arg + ".";
                case 2: return "Multiply by " + arg + ".";
                default: return "Append the digit " + (arg % 10) + " to the end of the number (for example, 12 becomes 12" + (arg % 10) + ").";
            }
        }
    }
}

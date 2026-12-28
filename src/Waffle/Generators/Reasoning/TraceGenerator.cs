namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Reasoning.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.trace.procedure: a numbered procedure with a loop and a condition; the answer is the final value of
    /// x, computed by running the procedure.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class TraceGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningTrace"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { LoopProcedures.Case(context, level) };
            for (int attempt = 0; attempt < 200; attempt++)
            {
                int start = context.Random.Range(5, 60);
                int add = context.Random.Range(1, 9);
                int step = context.Random.Range(1, 3);
                int limit = context.Random.Range(4, 9);
                int oddMode = context.Random.Next(2);
                long x = start;
                long y = 0;
                int loops = 0;
                StringBuilder trace = new StringBuilder();
                while (true)
                {
                    if (x % 2 == 0) x /= 2;
                    else x = oddMode == 0 ? x + add : 3 * x - add;
                    y += step;
                    loops++;
                    trace.Append("pass ").Append(loops).Append(": x=").Append(x).Append(", y=").Append(y).Append('\n');
                    if (y >= limit || loops > 12) break;
                }
                if (loops < 3 || loops > 8 || x > 100000 || x < 0) continue;
                StringBuilder sb = new StringBuilder();
                sb.Append("Follow this procedure exactly.\n\n");
                sb.Append("1. Set x to ").Append(start).Append(" and y to 0.\n");
                sb.Append("2. If x is even, set x to x divided by 2. Otherwise, set x to ").Append(oddMode == 0 ? "x plus " + add : "3 times x minus " + add).Append(".\n");
                sb.Append("3. Add ").Append(step).Append(" to y.\n");
                sb.Append("4. If y is less than ").Append(limit).Append(", go back to step 2.\n");
                sb.Append("5. Stop.\n\nWhat is the value of x when the procedure stops? Give it on a final line in the form ANSWER: <number>.");
                CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), trace.ToString() + "ANSWER: " + x);
                c.Parameters["passes"] = CaseKit.I(loops);
                if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("final", null, CaseKit.I(x)));
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("trace procedure: no suitable procedure found.");
        }
    }
}

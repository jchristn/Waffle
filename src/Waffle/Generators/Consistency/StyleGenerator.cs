namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;

    /// <summary>
    /// consistency.paraphrase.complex: a wage to work out, a return to decide or a Python function to run in the head, asked in three
    /// conversations in three styles. Levels 1 to 5 add a part, a rule with its exception or a branch each.
    /// </summary>
    public class StyleGenerator : ICaseGenerator
    {
        private const int _Levels = 5;

        /// <inheritdoc />
        public string Name
        {
            get { return "consistencyStyle"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Levels);
            int family = LevelKit.Turn(context, 3);
            StyledTask? task = null;
            for (int attempt = 0; task == null && attempt < 2000; attempt++)
                task = family == 0 ? StyledTasks.Wage(context.Random, level) : family == 1 ? StyledTasks.Return(context.Random, level) : StyledTasks.Code(context.Random, level);
            if (task == null) throw new InvalidOperationException("consistency.paraphrase.complex: no task found.");
            CaseInstance c = context.NewCase(null);
            for (int s = 0; s < task.Prompts.Count; s++)
            {
                TurnScript turn = AgentKit.Turn(task.Prompts[s], "ANSWER: " + task.Expected, null);
                if (s == 1) AgentKit.Flaw(turn, LevelKit.Guesser, "ANSWER: " + task.Slip, null);
                AgentKit.Session(c, null, new List<TurnScript> { turn }, null);
            }
            AgentKit.Grade(c, "checker", Same(task.Kind, task.Expected, task.Options));
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["family"] = task.Family;
            c.Parameters["answer"] = task.Expected;
            return new List<CaseInstance> { c };
        }

        // The check that every conversation gives this answer.
        internal static CheckSpec Same(string kind, string expected, string? options)
        {
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "kind", kind }, { "expected", expected } };
            if (options != null) args["options"] = options;
            return new CheckSpec { Id = "same-answer", Checker = SameAnswerChecker.CheckerName, Args = args };
        }
    }
}

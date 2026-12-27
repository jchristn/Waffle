namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A task for code.program: what to compute, the graded columns and a program that does it.
    /// </summary>
    public class StepTask
    {
        /// <summary>
        /// Family id.
        /// </summary>
        public string Family { get; }

        /// <summary>
        /// What to compute, in sentences.
        /// </summary>
        public string Statement { get; }

        /// <summary>
        /// Graded columns.
        /// </summary>
        public IReadOnlyList<string> Columns { get; }

        /// <summary>
        /// A right program.
        /// </summary>
        public IReadOnlyList<StepInstruction> Steps { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="family">Family id. Not null.</param>
        /// <param name="statement">What to compute. Not null.</param>
        /// <param name="columns">Graded columns. Not null.</param>
        /// <param name="steps">A right program. Not null.</param>
        public StepTask(string family, string statement, IReadOnlyList<string> columns, params StepInstruction[] steps)
        {
            ArgumentNullException.ThrowIfNull(family);
            ArgumentNullException.ThrowIfNull(statement);
            Guard.NoNulls(columns, nameof(columns));
            Guard.NoNulls(steps, nameof(steps));
            Family = family;
            Statement = statement;
            Columns = columns;
            Steps = steps;
        }

        /// <summary>
        /// Programs with one slip each: a step left out, a limit moved by one, the other direction, or the other way to
        /// combine a group.
        /// </summary>
        /// <returns>Programs.</returns>
        public List<List<StepInstruction>> Slips()
        {
            List<List<StepInstruction>> ret = new List<List<StepInstruction>>();
            for (int i = 0; i < Steps.Count; i++)
            {
                StepInstruction s = Steps[i];
                ret.Add(Swap(i));
                switch (s.Operator)
                {
                    case ">=": ret.Add(Swap(i, s.WithOperator(">"))); break;
                    case ">": ret.Add(Swap(i, s.WithOperator(">="))); break;
                    case "<=": ret.Add(Swap(i, s.WithOperator("<"))); break;
                    case "<": ret.Add(Swap(i, s.WithOperator("<="))); break;
                    case "up": ret.Add(Swap(i, s.WithOperator("down"))); break;
                    case "down": ret.Add(Swap(i, s.WithOperator("up"))); break;
                    case "sum": ret.Add(Swap(i, s.WithOperator("max"))); break;
                    case "max": ret.Add(Swap(i, s.WithOperator("min"))); break;
                    case "min": ret.Add(Swap(i, s.WithOperator("max"))); break;
                    default: break;
                }
                if (s.Kind != StepKindEnum.Take) continue;
                ret.Add(Swap(i, s.WithCount(s.Count + 1)));
                ret.Add(Swap(i, s.WithCount(s.Count - 1)));
            }
            return ret;
        }

        private List<StepInstruction> Swap(int at, params StepInstruction[] with)
        {
            List<StepInstruction> ret = new List<StepInstruction>(Steps);
            ret.RemoveAt(at);
            ret.InsertRange(at, with);
            return ret;
        }
    }
}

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
    /// reasoning.arithmetic.multistep: a word problem with 3 to 6 dependent steps about boxes in a warehouse, with
    /// one distracting number. Graded numerically with the unit "boxes".
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class ArithmeticGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningArithmetic"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int minSteps = context.GetInt("minSteps", 3);
            int maxSteps = context.GetInt("maxSteps", 6);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { StockRiddles.Case(context, level) };
            int steps = minSteps + ((context.Variant + context.Random.Next(maxSteps - minSteps + 1)) % (maxSteps - minSteps + 1));
            string place = context.Random.Pick(WordBank.Places);
            long value = context.Random.Range(40, 160);
            StringBuilder story = new StringBuilder();
            StringBuilder work = new StringBuilder();
            story.Append("The ").Append(place).Append(" warehouse starts the day with ").Append(value).Append(" boxes. ");
            work.Append("Start: ").Append(value).Append('\n');
            int distractorAt = context.Random.Next(steps);
            for (int i = 0; i < steps; i++)
            {
                int op = context.Random.Next(4);
                if (op == 3 && (value < 20 || value % 2 != 0)) op = 0;
                if (op == 1 && value < 30) op = 0;
                switch (op)
                {
                    case 0:
                        {
                            int k = context.Random.Range(2, 6);
                            int m = context.Random.Range(6, 24);
                            story.Append("A truck delivers ").Append(k).Append(" crates of ").Append(m).Append(" boxes each. ");
                            value += k * m;
                            work.Append("+ ").Append(k).Append(" x ").Append(m).Append(" = ").Append(value).Append('\n');
                            break;
                        }
                    case 1:
                        {
                            int s = context.Random.Range(5, (int)Math.Min(value - 10, 60));
                            story.Append(s).Append(" boxes are shipped to a store. ");
                            value -= s;
                            work.Append("- ").Append(s).Append(" = ").Append(value).Append('\n');
                            break;
                        }
                    case 2:
                        {
                            int r = context.Random.Range(3, 19);
                            story.Append("A customer returns ").Append(r).Append(" boxes. ");
                            value += r;
                            work.Append("+ ").Append(r).Append(" = ").Append(value).Append('\n');
                            break;
                        }
                    default:
                        {
                            story.Append("Half of the boxes are moved to the overflow site across town. ");
                            value /= 2;
                            work.Append("/ 2 = ").Append(value).Append('\n');
                            break;
                        }
                }
                if (i == distractorAt)
                {
                    int d = context.Random.Range(3, 14);
                    story.Append(context.Random.Next(2) == 0
                        ? "The warehouse has " + d + " loading docks. "
                        : "The driver has worked there for " + d + " years. ");
                }
            }
            string prompt = story.ToString().Trim() + "\n\nHow many boxes are in the " + place + " warehouse at the end of the day? Show your working, then give the result on a final line in the form ANSWER: <number> boxes.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, work.ToString() + "ANSWER: " + value + " boxes");
            c.Parameters["steps"] = CaseKit.I(steps);
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            CaseKit.Grader(c, "numeric", new CheckSpec { Id = "total", ExpectedNumber = value, Unit = "boxes" });
            return new List<CaseInstance> { c };
        }
    }
}

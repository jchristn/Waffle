namespace Waffle.Generators.Code.Async
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.async.order: an asynchronous program in Python or JavaScript, for which the model says in which order its words
    /// are printed. The key comes from a simulated loop. Level 1 starts two functions that sleep; level 2 adds functions that
    /// are waited for alone or together; level 3 steps that only give way, and timers and promises in JavaScript; level 4 a
    /// function that starts another; level 5 functions that nobody waits for.
    /// </summary>
    public class AsyncOrderGenerator : ICaseGenerator
    {
        private static readonly int[] _Least = new int[] { 5, 7, 9, 11, 14 };

        /// <inheritdoc />
        public string Name
        {
            get { return "codeAsync"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            bool python = LevelKit.Turn(context, 2) == 0;
            for (int attempt = 0; attempt < 500; attempt++)
            {
                AsyncProgram program = new AsyncProgram(context.Random, level, python);
                AsyncLoop loop = new AsyncLoop(program.Functions, python);
                loop.Run(program.Last);
                List<string> naive = program.Naive();
                if (loop.Close || loop.Printed.Count < _Least[level - 1] || loop.Printed.Count > _Least[level - 1] + 6 || loop.Printed.SequenceEqual(naive)) continue;
                string answer = String.Join(", ", loop.Printed);
                string prompt = "In which order does this " + (python ? "Python" : "Node.js") + " program print its words?\n\n```" + (python ? "python" : "javascript") + "\n" + program.Text() + "\n```\n\n" +
                    "Everything apart from waiting takes no noticeable time. " + (python ? "It runs with Python 3.12 or later. " : "It runs with Node.js 20 or later, as a CommonJS file. ") + "List the printed words in order; leave out words that are never printed. End with the line ANSWER: <words, separated by commas>.";
                CaseInstance c = LevelKit.Answered(context, level, prompt, "The program prints one word after the other in this order.\nANSWER: " + answer, "sequence", String.Join(",", loop.Printed), String.Join(",", naive));
                c.Parameters["words"] = CaseKit.I(loop.Printed.Count);
                c.Parameters["language"] = python ? "python" : "javascript";
                CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "ANSWER: " + String.Join(", ", naive));
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(context.Template.Id + ": no program of level " + level + " found.");
        }
    }
}

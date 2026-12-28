namespace Waffle.Generators.Reasoning.Space
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Reasoning.State;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.space.layout: positions, turns and folds. A cube with six symbols is tipped over a board and prints on it,
    /// a sheet of paper is folded and punched, or things on a board are found from clues about their places. Levels 1 to 5
    /// have more steps, more folds and more things.
    /// </summary>
    public class SpaceGenerator : ICaseGenerator
    {
        private static readonly string[] _Scenarios = new string[] { "cube", "paper", "board" };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningSpace"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            int kind = LevelKit.Turn(context, _Scenarios.Length);
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                StateProblem? p = kind == 0 ? CubePuzzle.Build(context.Random, level) : kind == 1 ? PaperPuzzle.Build(context.Random, level) : BoardPuzzle.Build(context.Random, level);
                if (p == null) continue;
                CaseInstance c = LevelKit.Answered(context, level, p.Text, "ANSWER: " + p.Expected.Replace(",", ", ", StringComparison.Ordinal), p.Kind, p.Expected, p.Options);
                c.Parameters["scenario"] = _Scenarios[kind];
                CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ANSWER: " + p.Slip.Replace(",", ", ", StringComparison.Ordinal));
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("reasoning.space.layout: no puzzle found.");
        }
    }
}

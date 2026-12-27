namespace Waffle.Generators.Code.Locate
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Code.Sketch;

    /// <summary>
    /// One module of a code.locate program: a function, the rule it follows, and single-line slips that break the rule.
    /// Thread safe (immutable).
    /// </summary>
    public class LocateStage
    {
        /// <summary>
        /// File name without extension, also the stage id.
        /// </summary>
        public string File { get; }

        /// <summary>
        /// Function name in snake_case.
        /// </summary>
        public string Function { get; }

        /// <summary>
        /// Correct program.
        /// </summary>
        public SketchProgram Program { get; }

        /// <summary>
        /// The rule the module follows, as a sentence for the prompt.
        /// </summary>
        public string Rule { get; }

        /// <summary>
        /// Slips that break the rule.
        /// </summary>
        public IReadOnlyList<SketchEdit> Slips { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="file">File name without extension. Not null.</param>
        /// <param name="rule">Rule. Not null.</param>
        /// <param name="source">Source of one function. Not null.</param>
        /// <param name="slips">Slips. Not null.</param>
        public LocateStage(string file, string rule, string source, params SketchEdit[] slips)
        {
            ArgumentNullException.ThrowIfNull(file);
            ArgumentNullException.ThrowIfNull(rule);
            ArgumentNullException.ThrowIfNull(source);
            Guard.NoNulls(slips, nameof(slips));
            File = file;
            Rule = rule;
            Program = SketchProgram.FromText(source);
            Function = Program.Lines[0].Split(' ', '(')[1];
            Slips = slips.ToList();
        }
    }
}

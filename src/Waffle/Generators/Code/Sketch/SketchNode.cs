namespace Waffle.Generators.Code.Sketch
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One node of a parsed sketch program. Thread safe (immutable).
    /// </summary>
    public class SketchNode
    {
        /// <summary>
        /// Kind.
        /// </summary>
        public SketchNodeEnum Kind { get; }

        /// <summary>
        /// Name, operator or text literal; empty when the kind has none.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// Value of a number.
        /// </summary>
        public long Number { get; }

        /// <summary>
        /// One-based source line.
        /// </summary>
        public int Line { get; }

        /// <summary>
        /// Operands, arguments, parameters, or the expressions of a statement.
        /// </summary>
        public IReadOnlyList<SketchNode> Children { get; }

        /// <summary>
        /// Statements of a function, a loop or a condition. Filled by the parser.
        /// </summary>
        public List<SketchNode> Body { get; } = new List<SketchNode>();

        /// <summary>
        /// Statements of the else branch. Filled by the parser.
        /// </summary>
        public List<SketchNode> Otherwise { get; } = new List<SketchNode>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <param name="text">Name, operator or text. Not null.</param>
        /// <param name="number">Number. Any value is valid.</param>
        /// <param name="line">One-based source line.</param>
        /// <param name="children">Children. Not null.</param>
        public SketchNode(SketchNodeEnum kind, string text, long number, int line, params SketchNode[] children)
        {
            ArgumentNullException.ThrowIfNull(text);
            Guard.NoNulls(children, nameof(children));
            ArgumentOutOfRangeException.ThrowIfLessThan(line, 1);
            Kind = Guard.Defined(kind, nameof(kind));
            Text = text;
            Number = number;
            Line = line;
            Children = children;
        }
    }
}

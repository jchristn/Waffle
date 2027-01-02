namespace Waffle.Generators.Code.Types
{
    using System;

    /// <summary>
    /// A few statements that add a number to total, or stop the program. $v$ and $w$ stand for names of variables, $a$, $b$
    /// and $c$ for small numbers that differ.
    /// </summary>
    internal sealed class TypeBlock
    {
        /// <summary>
        /// Name of the trait of the language that it is about.
        /// </summary>
        internal string Trait { get; }

        /// <summary>
        /// The statements, one per line.
        /// </summary>
        internal string Text { get; }

        /// <summary>
        /// What it adds to total, from the numbers a, b and c. Null when a line stops the program.
        /// </summary>
        internal Func<int, int, int, int>? Adds { get; }

        /// <summary>
        /// Index of the line that stops the program, or -1.
        /// </summary>
        internal int Stops { get; }

        internal TypeBlock(string trait, string text, Func<int, int, int, int> adds)
        {
            Trait = trait;
            Text = text;
            Adds = adds;
            Stops = -1;
        }

        internal TypeBlock(string trait, string text, int stops)
        {
            Trait = trait;
            Text = text;
            Stops = stops;
        }
    }
}

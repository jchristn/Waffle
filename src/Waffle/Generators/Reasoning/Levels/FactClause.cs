namespace Waffle.Generators.Reasoning.Levels
{
    using System;
    using System.Linq;

    /// <summary>
    /// A fact of which at least one part is true. A part is a number that says that something holds, or its complement, that it does not.
    /// </summary>
    internal sealed class FactClause
    {
        private readonly int[] _Parts;

        internal FactClause(string text, params int[] parts)
        {
            Text = text;
            _Parts = parts ?? throw new ArgumentNullException(nameof(parts));
        }

        internal string Text { get; }

        // A world is a set of bits, one for each thing that holds.
        internal bool Holds(int world)
        {
            return _Parts.Any(p => True(p, world));
        }

        internal static bool True(int part, int world)
        {
            return part >= 0 ? (world >> part & 1) == 1 : (world >> ~part & 1) == 0;
        }

        // The parts that must hold when everything known holds: one is left, or none.
        internal int[] Left(int[] known)
        {
            return _Parts.Any(known.Contains) ? Array.Empty<int>() : _Parts.Where(p => !known.Contains(~p)).ToArray();
        }
    }
}

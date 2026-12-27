namespace Waffle.Generators.Reasoning.Zebra
{
    using System;

    /// <summary>
    /// One clue. A and B number the values of the puzzle: category times houses plus the index in the category.
    /// </summary>
    internal sealed class ZebraClue
    {
        internal ZebraClueEnum Kind { get; }

        internal int A { get; }

        internal int B { get; }

        internal int Number { get; }

        internal ZebraClue(ZebraClueEnum kind, int a, int b, int number)
        {
            Kind = Guard.Defined(kind);
            A = Guard.AtLeastZero(a);
            B = Guard.AtLeastZero(b);
            Number = Guard.AtLeastZero(number);
        }

        // Whether the clue holds with A in one house and B in another, both counted from 0.
        internal bool Holds(int a, int b)
        {
            switch (Kind)
            {
                case ZebraClueEnum.At: return a == Number;
                case ZebraClueEnum.NotAt: return a != Number;
                case ZebraClueEnum.Same: return a == b;
                case ZebraClueEnum.Different: return a != b;
                case ZebraClueEnum.DirectlyLeft: return a + 1 == b;
                case ZebraClueEnum.LeftOf: return a < b;
                case ZebraClueEnum.NextTo: return Math.Abs(a - b) == 1;
                default: return Math.Abs(a - b) == Number + 1;
            }
        }
    }
}

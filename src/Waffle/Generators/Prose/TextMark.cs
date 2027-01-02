namespace Waffle.Generators.Prose
{
    using System;

    /// <summary>
    /// A place in a text where something stands, with its value when it is a number.
    /// </summary>
    internal sealed class TextMark
    {
        private readonly int _Start;
        private readonly int _Length;

        internal TextMark(int start, int length, double value, double precision)
        {
            _Start = Guard.AtLeastZero(start);
            _Length = Guard.AtLeastZero(length);
            Value = value;
            Precision = Guard.AtLeastZero(precision);
        }

        // Index of the first character.
        internal int Start
        {
            get { return _Start; }
        }

        // Number of characters.
        internal int Length
        {
            get { return _Length; }
        }

        // Index after the last character.
        internal int End
        {
            get { return Start + Length; }
        }

        // The number, or 0 when the mark is no number. Any value is valid.
        internal double Value { get; }

        // Half a unit of the last digit that is written: 0.05 for 1.6, and 0 for a whole number.
        internal double Precision { get; }

        internal bool Is(double value)
        {
            return Math.Abs(Value - value) <= Precision + 1e-9;
        }
    }
}

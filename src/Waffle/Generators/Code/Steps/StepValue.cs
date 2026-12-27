namespace Waffle.Generators.Code.Steps
{
    using System;
    using System.Globalization;

    /// <summary>
    /// A value of the step language: a number or a text. Thread safe (immutable).
    /// </summary>
    public class StepValue
    {
        /// <summary>
        /// The text, or null for a number.
        /// </summary>
        public string? Text { get; }

        /// <summary>
        /// The number; 0 for a text.
        /// </summary>
        public decimal Number { get; }

        /// <summary>
        /// Instantiate a text.
        /// </summary>
        /// <param name="text">Text. Not null.</param>
        public StepValue(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            Text = text;
        }

        /// <summary>
        /// Instantiate a number.
        /// </summary>
        /// <param name="number">Number. Any value is valid.</param>
        public StepValue(decimal number)
        {
            Number = number;
        }

        /// <summary>
        /// Compare with a value of the same kind: numbers by size, texts by character codes.
        /// </summary>
        /// <param name="other">Other value. Not null.</param>
        /// <returns>Below zero, zero or above zero.</returns>
        /// <exception cref="StepProgramException">One is a text and the other a number.</exception>
        public int CompareTo(StepValue other)
        {
            ArgumentNullException.ThrowIfNull(other);
            if ((Text == null) != (other.Text == null)) throw new StepProgramException("the text '" + (Text ?? other.Text) + "' cannot be compared with a number");
            return Text != null ? String.CompareOrdinal(Text, other.Text) : Number.CompareTo(other.Number);
        }

        /// <summary>
        /// A key that is the same for equal values only.
        /// </summary>
        /// <returns>Key.</returns>
        public string Key()
        {
            return Text != null ? "t" + Text : "n" + Show();
        }

        /// <summary>
        /// The value as shown in a table.
        /// </summary>
        /// <returns>Text; numbers without zeros at the end of the fraction.</returns>
        public string Show()
        {
            return Text ?? Number.ToString("0.############################", CultureInfo.InvariantCulture);
        }
    }
}

namespace Waffle.Generators.Code
{
    using System;
    using System.Globalization;

    /// <summary>
    /// A value a generated function returns: an integer, a floating-point number, or nothing (None in Python,
    /// undefined in JavaScript).
    /// </summary>
    public class CodeValue
    {
        /// <summary>
        /// The integer value, or null.
        /// Any value is valid.
        /// </summary>
        public long? Integer { get; set; } = null;

        /// <summary>
        /// The floating-point value, or null.
        /// Any value is valid.
        /// </summary>
        public double? Real { get; set; } = null;

        /// <summary>
        /// True when the function returned nothing.
        /// </summary>
        public bool IsNone
        {
            get { return Integer == null && Real == null; }
        }

        /// <summary>
        /// An integer value.
        /// </summary>
        /// <param name="value">Value. Any value is valid.</param>
        /// <returns>Value.</returns>
        public static CodeValue Int(long value)
        {
            return new CodeValue { Integer = value };
        }

        /// <summary>
        /// A floating-point value (the result of true division).
        /// </summary>
        /// <param name="value">Value. Any value is valid.</param>
        /// <returns>Value.</returns>
        public static CodeValue Float(double value)
        {
            return new CodeValue { Real = value };
        }

        /// <summary>
        /// No value (a function that falls off its end).
        /// </summary>
        /// <returns>Value.</returns>
        public static CodeValue None()
        {
            return new CodeValue();
        }

        /// <summary>
        /// The value as the language prints it: Python prints a float with a fractional part (5.0) and None;
        /// JavaScript prints 5 and undefined. Floats use the shortest round-trip form, which both languages share
        /// for the moderate values the generators produce.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <returns>Text.</returns>
        public string Render(CodeLanguageEnum language)
        {
            Guard.Defined(language, nameof(language));
            if (Integer != null) return Integer.Value.ToString(CultureInfo.InvariantCulture);
            if (Real != null)
            {
                string s = Real.Value.ToString("R", CultureInfo.InvariantCulture);
                if (language == CodeLanguageEnum.Python && Math.Floor(Real.Value) == Real.Value) s += ".0";
                return s;
            }
            return language == CodeLanguageEnum.Python ? "None" : "undefined";
        }

        /// <summary>
        /// True when two values are the same kind and equal.
        /// </summary>
        /// <param name="other">Other value.</param>
        /// <returns>True when equal.</returns>
        public bool SameAs(CodeValue? other)
        {
            if (other == null) return false;
            if (IsNone || other.IsNone) return IsNone && other.IsNone;
            double a = Integer != null ? Integer.Value : Real!.Value;
            double b = other.Integer != null ? other.Integer.Value : other.Real!.Value;
            return a == b;
        }

        /// <summary>
        /// True for a float with a fractional part.
        /// </summary>
        public bool IsFractional
        {
            get { return Real != null && Math.Floor(Real.Value) != Real.Value; }
        }
    }
}

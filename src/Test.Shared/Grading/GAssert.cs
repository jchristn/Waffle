namespace Test.Shared.Grading
{
    using System;
    using System.Globalization;

    /// <summary>
    /// Assertions for grading tests. Failures throw InvalidOperationException with context.
    /// </summary>
    public static class GAssert
    {
        /// <summary>
        /// Fail unless the condition holds.
        /// </summary>
        /// <param name="condition">Condition.</param>
        /// <param name="message">Message.</param>
        public static void True(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        /// <summary>
        /// Fail unless the values are equal.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="expected">Expected.</param>
        /// <param name="actual">Actual.</param>
        /// <param name="what">What is compared.</param>
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!Equals(expected, actual)) throw new InvalidOperationException(what + ": expected " + expected + ", got " + actual + ".");
        }

        /// <summary>
        /// Fail unless the values are within the tolerance.
        /// </summary>
        /// <param name="expected">Expected.</param>
        /// <param name="actual">Actual.</param>
        /// <param name="tolerance">Tolerance.</param>
        /// <param name="what">What is compared.</param>
        public static void Near(double expected, double? actual, double tolerance, string what)
        {
            if (actual == null || Math.Abs(expected - actual.Value) > tolerance)
                throw new InvalidOperationException(what + ": expected " + expected.ToString("0.######", CultureInfo.InvariantCulture) + ", got "
                    + (actual == null ? "null" : actual.Value.ToString("0.######", CultureInfo.InvariantCulture)) + ".");
        }
    }
}

namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Assertions for the core suites. Failures throw InvalidOperationException with context.
    /// </summary>
    public static class CoreAssert
    {
        /// <summary>
        /// Fail unless the condition holds.
        /// </summary>
        /// <param name="condition">Condition.</param>
        /// <param name="message">Message on failure.</param>
        /// <exception cref="InvalidOperationException">Condition is false.</exception>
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
        /// <exception cref="InvalidOperationException">Values differ.</exception>
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidOperationException(what + ": expected <" + expected + "> but was <" + actual + ">.");
        }

        /// <summary>
        /// Fail unless the action throws an exception of the given type.
        /// </summary>
        /// <typeparam name="TException">Exception type.</typeparam>
        /// <param name="action">Action.</param>
        /// <param name="what">What is expected.</param>
        /// <returns>The exception.</returns>
        /// <exception cref="InvalidOperationException">No exception or a different type.</exception>
        public static TException Throws<TException>(Action action, string what) where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException ex)
            {
                return ex;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(what + ": expected " + typeof(TException).Name + " but got " + ex.GetType().Name + ": " + ex.Message);
            }
            throw new InvalidOperationException(what + ": expected " + typeof(TException).Name + " but nothing was thrown.");
        }
    }
}

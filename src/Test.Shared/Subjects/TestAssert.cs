namespace Test.Shared.Subjects
{
    using System;
    using System.Threading.Tasks;

    /// <summary>
    /// Minimal assertions that throw InvalidOperationException on failure.
    /// </summary>
    public static class TestAssert
    {
        /// <summary>
        /// Fail unless the condition holds.
        /// </summary>
        /// <param name="condition">Condition.</param>
        /// <param name="message">Failure message.</param>
        /// <exception cref="InvalidOperationException">The condition is false.</exception>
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
        /// <exception cref="InvalidOperationException">The values differ.</exception>
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!Object.Equals(expected, actual))
                throw new InvalidOperationException(what + ": expected '" + expected + "', got '" + actual + "'.");
        }

        /// <summary>
        /// Fail unless the text contains the fragment (ordinal).
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="fragment">Fragment.</param>
        /// <param name="what">What is checked.</param>
        /// <exception cref="InvalidOperationException">Not found.</exception>
        public static void Contains(string? text, string fragment, string what)
        {
            if (text == null || !text.Contains(fragment, StringComparison.Ordinal))
                throw new InvalidOperationException(what + ": expected to contain '" + fragment + "', got '" + Short(text) + "'.");
        }

        /// <summary>
        /// Fail if the text contains the fragment (ordinal).
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="fragment">Fragment.</param>
        /// <param name="what">What is checked.</param>
        /// <exception cref="InvalidOperationException">Found.</exception>
        public static void NotContains(string? text, string fragment, string what)
        {
            if (text != null && text.Contains(fragment, StringComparison.Ordinal))
                throw new InvalidOperationException(what + ": expected not to contain '" + fragment + "'.");
        }

        /// <summary>
        /// Fail unless the action throws the exception type (or a subtype).
        /// </summary>
        /// <typeparam name="TException">Exception type.</typeparam>
        /// <param name="action">Action.</param>
        /// <param name="what">What is checked.</param>
        /// <returns>The exception.</returns>
        /// <exception cref="InvalidOperationException">Nothing or something else was thrown.</exception>
        public static async Task<TException> ThrowsAsync<TException>(Func<Task> action, string what) where TException : Exception
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (TException ex)
            {
                return ex;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(what + ": expected " + typeof(TException).Name + ", got " + ex.GetType().Name + ": " + ex.Message);
            }
            throw new InvalidOperationException(what + ": expected " + typeof(TException).Name + ", nothing was thrown.");
        }

        /// <summary>
        /// Fail unless the action throws the exception type (or a subtype).
        /// </summary>
        /// <typeparam name="TException">Exception type.</typeparam>
        /// <param name="action">Action.</param>
        /// <param name="what">What is checked.</param>
        /// <returns>The exception.</returns>
        /// <exception cref="InvalidOperationException">Nothing or something else was thrown.</exception>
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
                throw new InvalidOperationException(what + ": expected " + typeof(TException).Name + ", got " + ex.GetType().Name + ": " + ex.Message);
            }
            throw new InvalidOperationException(what + ": expected " + typeof(TException).Name + ", nothing was thrown.");
        }

        private static string Short(string? s)
        {
            if (s == null) return "(null)";
            return s.Length > 300 ? s.Substring(0, 300) + "..." : s;
        }
    }
}

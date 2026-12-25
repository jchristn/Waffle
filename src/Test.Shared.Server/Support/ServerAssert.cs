namespace Test.Shared.Server.Support
{
    using System;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Assertions for the server suites.
    /// </summary>
    public static class ServerAssert
    {
        /// <summary>
        /// Fail unless the work throws a server error with a code.
        /// </summary>
        /// <param name="code">Expected code.</param>
        /// <param name="work">Work.</param>
        /// <param name="what">What is tested.</param>
        /// <returns>The error.</returns>
        public static async Task<ServerException> CodeAsync(string code, Func<Task> work, string what)
        {
            ArgumentNullException.ThrowIfNull(work);
            try
            {
                await work().ConfigureAwait(false);
            }
            catch (ServerException e)
            {
                CoreAssert.Equal(code, e.Code, what);
                return e;
            }
            throw new InvalidOperationException(what + ": expected the error " + code + ", but nothing was thrown.");
        }
    }
}

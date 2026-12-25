namespace Waffle.Server
{
    using System;
    using System.Threading.Tasks;
    using Waffle.Server.Core;

    /// <summary>
    /// Entry point.
    /// </summary>
    public static class Program
    {
        /// <summary>
        /// Run the server until it is stopped.
        /// </summary>
        /// <param name="args"><c>--settings</c> with the path of the settings file. Default: <c>waffle.json</c>.</param>
        /// <returns>0 after a normal stop, 75 when a restart was asked for, 1 when the server could not start.</returns>
        public static Task<int> Main(string[] args)
        {
            Require.NotNull(args, nameof(args));
            return ServerRunner.RunAsync(args, Environment.GetEnvironmentVariable, Console.Out, Console.Error);
        }
    }
}

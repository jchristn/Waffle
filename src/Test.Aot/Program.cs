namespace Test.Aot
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    using Test.Shared;
    using Test.Shared.Core;

    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            using CancellationTokenSource stop = new CancellationTokenSource();
            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                stop.Cancel();
            };
            return await TestHost.RunAsync(WaffleSuites.All, args, Environment.GetEnvironmentVariable, Console.Out, Console.Error, stop.Token).ConfigureAwait(false);
        }
    }
}

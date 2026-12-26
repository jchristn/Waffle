namespace Test.Automated
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Test.Shared;
    using Test.Shared.Core;
    using Touchstone.Core;

    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            IReadOnlyList<TestSuiteDescriptor> suites = WaffleJitSuites.All;
#if NET10_0_OR_GREATER
            if (args.Length == 2 && args[0] == "--example-model")
            {
                // Serves the model of the Postman collection for scripts/test-postman.sh.
                await Test.Shared.Server.Docs.ExampleModel.ServeAsync(args[1], Console.In, Console.Out, CancellationToken.None).ConfigureAwait(false);
                return 0;
            }
            suites = suites.Concat(Test.Shared.Server.ServerSuites.All).ToList();
#endif
            using CancellationTokenSource stop = new CancellationTokenSource();
            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                stop.Cancel();
            };
            return await TestHost.RunAsync(suites, args, Environment.GetEnvironmentVariable, Console.Out, Console.Error, stop.Token).ConfigureAwait(false);
        }
    }
}

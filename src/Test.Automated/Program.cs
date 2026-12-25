namespace Test.Automated
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    using Test.Shared;
    using Touchstone.Cli;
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
            List<string> rest = args.ToList();
            int at = rest.IndexOf("--shard");
            if (at >= 0)
            {
                // --shard 2/4 runs the second quarter of the suites, so that several processes can share the work.
                string[] parts = at + 1 < rest.Count ? rest[at + 1].Split('/') : Array.Empty<string>();
                int index;
                int count;
                if (parts.Length != 2 || !Int32.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out index)
                    || !Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out count) || index < 1 || index > count)
                {
                    Console.Error.WriteLine("--shard needs a value such as 1/4.");
                    return 3;
                }
                suites = suites.Where((s, i) => i % count == index - 1).ToList();
                rest.RemoveRange(at, 2);
            }
            return await ConsoleRunner.RunMainAsync(suites, rest.ToArray()).ConfigureAwait(false);
        }
    }
}

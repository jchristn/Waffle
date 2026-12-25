namespace Waffle.Cli
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            using (CancellationTokenSource cts = new CancellationTokenSource())
            {
                ConsoleCancelEventHandler handler = (sender, e) =>
                {
                    if (!cts.IsCancellationRequested)
                    {
                        e.Cancel = true;
                        global::System.Console.Error.WriteLine();
                        global::System.Console.Error.WriteLine((args.Length > 0 && args[0] == "runner" ? "Stopping; unfinished runs continue at the next start." : "Canceling; writing a partial report.") + " Press Ctrl+C again to stop immediately.");
                        cts.Cancel();
                    }
                };
                global::System.Console.CancelKeyPress += handler;
                try
                {
                    int code = await WaffleCli.RunAsync(args, CliEnvironment.FromProcess(), cts.Token).ConfigureAwait(false);
                    if (cts.IsCancellationRequested && code == ExitCodes.Success) code = ExitCodes.Canceled;
                    return code;
                }
                finally
                {
                    global::System.Console.CancelKeyPress -= handler;
                }
            }
        }
    }
}

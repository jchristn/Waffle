namespace Waffle.Cli
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            bool runner = args.Length > 0 && args[0] == "runner";
            // The TUI says it itself. A line on its screen would only disturb it.
            bool screen = args.Length < 1 || args[0] == "tui" || args[0] == "view";
            using (CancellationTokenSource cts = new CancellationTokenSource())
            {
                int asked = 0;
                Func<string, bool> stop = again =>
                {
                    if (Interlocked.Exchange(ref asked, 1) == 1) return false;
                    if (!screen) Say((runner ? "Stopping; unfinished runs continue at the next start." : "Canceling; writing a partial report.") + again);
                    cts.Cancel();
                    return true;
                };
                ConsoleCancelEventHandler handler = (sender, e) =>
                {
                    if (stop(" Press Ctrl+C again to stop immediately.")) e.Cancel = true;
                };
                global::System.Console.CancelKeyPress += handler;
                // The runner has a handler of its own.
                using (StopSignals? signals = runner ? null : new StopSignals(() => stop(" A second signal stops immediately.")))
                {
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

        private static void Say(string text)
        {
            try
            {
                global::System.Console.Error.WriteLine();
                global::System.Console.Error.WriteLine(text);
            }
            catch (IOException)
            {
                // The terminal was closed.
            }
        }
    }
}

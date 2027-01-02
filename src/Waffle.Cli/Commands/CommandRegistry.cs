namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Every CLI command. Thread safe (stateless).
    /// </summary>
    public static class CommandRegistry
    {
        /// <summary>
        /// All commands in usage order.
        /// </summary>
        /// <returns>New command instances.</returns>
        public static List<ICliCommand> All()
        {
            return new List<ICliCommand>
            {
                new RunCommand(),
                new ResumeCommand(),
                new JournalCommand(),
                new ListCommand(),
                new CheckCommand(),
                new PerfCommand(),
                new BenchmarkCommand(),
                new ValidateCommand(),
                new CompareCommand(),
                new RankCommand(),
                new ReportCommand(),
                new ReplayCommand(),
                new TraceCommand(),
                new JudgeCommand(),
                new ViewCommand(),
                new TuiCommand(),
                new ProfileCommand(),
                new TaskPackCommand(),
                new RunProfileCommand(),
                new RunnerCommand(),
                new PublishCommand()
            };
        }

        /// <summary>
        /// Find a command by name.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Command or null.</returns>
        public static ICliCommand? Find(string name)
        {
            CliGuard.NotNull(name, nameof(name));
            return All().FirstOrDefault(c => String.Equals(c.Name, name, StringComparison.Ordinal));
        }
    }
}

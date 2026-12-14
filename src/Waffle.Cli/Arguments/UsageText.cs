namespace Waffle.Cli.Arguments
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using Waffle.Cli.Commands;

    /// <summary>
    /// Usage text for the CLI and each command. Thread safe (stateless).
    /// </summary>
    public static class UsageText
    {
        /// <summary>
        /// General usage: the command list.
        /// </summary>
        /// <returns>Text.</returns>
        public static string General()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Usage: waffle <command> [options]");
            sb.AppendLine();
            sb.AppendLine("Waffle finds out where a language model holds up and where it gives way.");
            sb.AppendLine("With no arguments on an interactive terminal, waffle opens the TUI.");
            sb.AppendLine();
            sb.AppendLine("Commands:");
            foreach (ICliCommand c in CommandRegistry.All())
                sb.AppendLine("  " + c.Name.PadRight(10) + c.Summary);
            sb.AppendLine();
            sb.AppendLine("Run 'waffle <command> --help' for the options of a command.");
            sb.AppendLine("Exit codes: 0 success, 1 error or threshold missed or regression, 2 bad usage, 3 incomplete run, 130 canceled.");
            return sb.ToString();
        }

        /// <summary>
        /// Usage of one command with its option table.
        /// </summary>
        /// <param name="command">Command.</param>
        /// <returns>Text.</returns>
        public static string For(ICliCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Usage: waffle " + command.UsageLine);
            sb.AppendLine();
            sb.AppendLine(command.Summary);
            List<OptionDefinition> options = command.Options();
            if (options.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Options:");
                foreach (OptionDefinition o in options)
                {
                    string left = o.Name + (o.Kind == OptionKindEnum.Flag ? "" : " " + o.ValueName);
                    string help = o.Help;
                    if (o.Allowed != null) help += " One of: " + String.Join(", ", o.Allowed) + ".";
                    if ((o.Min != null || o.Max != null) && !(Bound(o.Min) == "any" && Bound(o.Max) == "any")) help += " Range " + Bound(o.Min) + " to " + Bound(o.Max) + ".";
                    if (!String.IsNullOrEmpty(o.DefaultText)) help += " Default: " + o.DefaultText + ".";
                    if (o.Repeatable && help.IndexOf("repeatable", StringComparison.OrdinalIgnoreCase) < 0) help += " Repeatable.";
                    if (left.Length > 32)
                    {
                        sb.AppendLine("  " + left);
                        sb.AppendLine("  " + new string(' ', 32) + help);
                    }
                    else
                    {
                        sb.AppendLine("  " + left.PadRight(32) + help);
                    }
                }
            }
            return sb.ToString();
        }

        private static string Bound(double? v)
        {
            if (v == null) return "any";
            if (v.Value <= Int32.MinValue) return "any";
            if (v.Value >= Int64.MaxValue / 2.0 || v.Value >= Int32.MaxValue) return "any";
            return v.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}

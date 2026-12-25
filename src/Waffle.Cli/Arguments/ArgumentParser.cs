namespace Waffle.Cli.Arguments
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Hand-rolled command line parser. Accepts "--name value" and "--name=value"; "--" ends options. Validates
    /// option names, value presence, numeric parsing, bounds, allowed values and repetition. Thread safe (stateless).
    /// </summary>
    public static class ArgumentParser
    {
        /// <summary>
        /// Parse arguments against an option table.
        /// </summary>
        /// <param name="args">Arguments after the command name.</param>
        /// <param name="options">Option table.</param>
        /// <returns>Parsed arguments.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="CliUsageException">The arguments are invalid.</exception>
        public static ParsedArguments Parse(IReadOnlyList<string> args, IReadOnlyList<OptionDefinition> options)
        {
            return Parse(args, options, Int32.MaxValue);
        }

        /// <summary>
        /// Parse arguments against an option table, allowing at most a number of positional arguments.
        /// </summary>
        /// <param name="args">Arguments after the command name.</param>
        /// <param name="options">Option table.</param>
        /// <param name="maxPositionals">Most positional arguments the command takes.</param>
        /// <returns>Parsed arguments.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="CliUsageException">The arguments are invalid.</exception>
        public static ParsedArguments Parse(IReadOnlyList<string> args, IReadOnlyList<OptionDefinition> options, int maxPositionals)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxPositionals);
            ArgumentNullException.ThrowIfNull(args);
            ArgumentNullException.ThrowIfNull(options);
            Dictionary<string, OptionDefinition> table = new Dictionary<string, OptionDefinition>(StringComparer.Ordinal);
            foreach (OptionDefinition o in options) table[o.Name] = o;

            ParsedArguments ret = new ParsedArguments();
            ret.Raw.AddRange(args);
            bool optionsEnded = false;
            for (int i = 0; i < args.Count; i++)
            {
                string arg = args[i] ?? "";
                if (optionsEnded || !arg.StartsWith("-", StringComparison.Ordinal) || arg == "-" || IsNegativeNumber(arg))
                {
                    ret.Positionals.Add(arg);
                    continue;
                }
                if (arg == "--")
                {
                    optionsEnded = true;
                    continue;
                }

                string name = arg;
                string? inline = null;
                int eq = arg.IndexOf('=');
                if (eq > 0)
                {
                    name = arg.Substring(0, eq);
                    inline = arg.Substring(eq + 1);
                }
                if (name == "-h") name = "--help";

                OptionDefinition? def;
                if (!table.TryGetValue(name, out def))
                {
                    if (name == "--help")
                    {
                        ret.Add("--help", "");
                        continue;
                    }
                    throw new CliUsageException("Unknown option '" + name + "'.");
                }

                if (!def.Repeatable && ret.Has(def.Name))
                    throw new CliUsageException("Option " + def.Name + " was given more than once.");

                if (def.Kind == OptionKindEnum.Flag)
                {
                    if (inline != null) throw new CliUsageException("Option " + def.Name + " does not take a value.");
                    ret.Add(def.Name, "");
                    continue;
                }

                string value;
                if (inline != null)
                {
                    value = inline;
                }
                else
                {
                    if (i + 1 >= args.Count) throw new CliUsageException("Option " + def.Name + " needs a value " + def.ValueName + ".");
                    string next = args[i + 1] ?? "";
                    if (next.StartsWith("--", StringComparison.Ordinal))
                        throw new CliUsageException("Option " + def.Name + " needs a value " + def.ValueName + ", but the next argument is the option '" + next
                            + "'. If you really mean that value, write " + def.Name + "=" + next + ".");
                    value = next;
                    i++;
                }
                Validate(def, value);
                ret.Add(def.Name, value);
            }
            if (ret.Positionals.Count > maxPositionals && !ret.Has("--help"))
            {
                List<string> extra = ret.Positionals.Skip(maxPositionals).ToList();
                throw new CliUsageException("Unexpected argument" + (extra.Count == 1 ? " '" : "s '") + String.Join("', '", extra) + "'."
                    + (extra.Any(x => x.StartsWith("--", StringComparison.Ordinal)) ? " Options after a bare -- are not read as options." : ""));
            }
            return ret;
        }

        private static bool IsNegativeNumber(string arg)
        {
            double d;
            return arg.Length > 1 && arg[0] == '-' && Char.IsDigit(arg[1]) && Double.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        }

        private static void Validate(OptionDefinition def, string value)
        {
            double numeric;
            switch (def.Kind)
            {
                case OptionKindEnum.Int:
                    int iv;
                    if (!Int32.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out iv))
                        throw new CliUsageException("Option " + def.Name + " needs a whole number, got '" + value + "'.");
                    numeric = iv;
                    break;
                case OptionKindEnum.Long:
                    long lv;
                    if (!Int64.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out lv))
                        throw new CliUsageException("Option " + def.Name + " needs a whole number, got '" + value + "'.");
                    numeric = lv;
                    break;
                case OptionKindEnum.Double:
                    if (!Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out numeric) || Double.IsNaN(numeric) || Double.IsInfinity(numeric))
                        throw new CliUsageException("Option " + def.Name + " needs a number, got '" + value + "'.");
                    break;
                case OptionKindEnum.Decimal:
                    decimal dv;
                    if (!Decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out dv))
                        throw new CliUsageException("Option " + def.Name + " needs a number, got '" + value + "'.");
                    numeric = (double)dv;
                    break;
                default:
                    if (def.Allowed != null && !def.Allowed.Contains(value, StringComparer.Ordinal))
                        throw new CliUsageException("Option " + def.Name + " must be one of " + String.Join(", ", def.Allowed) + ", got '" + value + "'.");
                    return;
            }
            if (def.Min != null && numeric < def.Min.Value)
                throw new CliUsageException("Option " + def.Name + " must be at least " + Fmt(def.Min.Value) + ", got " + value + ".");
            if (def.Max != null && numeric > def.Max.Value)
                throw new CliUsageException("Option " + def.Name + " must be at most " + Fmt(def.Max.Value) + ", got " + value + ".");
        }

        private static string Fmt(double d)
        {
            return d.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}

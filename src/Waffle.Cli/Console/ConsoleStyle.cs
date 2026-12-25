namespace Waffle.Cli.Console
{
    /// <summary>
    /// ANSI styling that turns itself off when colors are disabled. Thread safe (immutable).
    /// </summary>
    public class ConsoleStyle
    {
        /// <summary>
        /// True when ANSI codes are emitted.
        /// </summary>
        public bool Enabled { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="enabled">True to emit ANSI codes.</param>
        public ConsoleStyle(bool enabled)
        {
            Enabled = enabled;
        }

        /// <summary>
        /// Styles for stderr in an environment: colors only when stderr is a terminal and colors are not disabled.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="noColorFlag">True when --no-color was given.</param>
        /// <returns>Style.</returns>
        public static ConsoleStyle ForStderr(CliEnvironment env, bool noColorFlag)
        {
            CliGuard.NotNull(env, nameof(env));
            return new ConsoleStyle(!env.StderrRedirected && !env.NoColor && !noColorFlag);
        }

        /// <summary>
        /// Green text.
        /// </summary>
        /// <param name="s">Text.</param>
        /// <returns>Styled text.</returns>
        public string Green(string s)
        {
            CliGuard.NotNull(s, nameof(s));
            return Wrap("32", s);
        }

        /// <summary>
        /// Red text.
        /// </summary>
        /// <param name="s">Text.</param>
        /// <returns>Styled text.</returns>
        public string Red(string s)
        {
            CliGuard.NotNull(s, nameof(s));
            return Wrap("31", s);
        }

        /// <summary>
        /// Yellow text.
        /// </summary>
        /// <param name="s">Text.</param>
        /// <returns>Styled text.</returns>
        public string Yellow(string s)
        {
            CliGuard.NotNull(s, nameof(s));
            return Wrap("33", s);
        }

        /// <summary>
        /// Bold text.
        /// </summary>
        /// <param name="s">Text.</param>
        /// <returns>Styled text.</returns>
        public string Bold(string s)
        {
            CliGuard.NotNull(s, nameof(s));
            return Wrap("1", s);
        }

        /// <summary>
        /// Dim text.
        /// </summary>
        /// <param name="s">Text.</param>
        /// <returns>Styled text.</returns>
        public string Dim(string s)
        {
            CliGuard.NotNull(s, nameof(s));
            return Wrap("2", s);
        }

        private string Wrap(string code, string s)
        {
            if (!Enabled) return s;
            return "\u001b[" + code + "m" + s + "\u001b[0m";
        }
    }
}

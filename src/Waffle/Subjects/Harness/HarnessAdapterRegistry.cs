namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The built-in harness adapters. Thread safe (each call returns new adapter objects).
    /// </summary>
    public static class HarnessAdapterRegistry
    {
        /// <summary>
        /// Built-in adapters for real harnesses: claude-code, codex, gemini, cursor, opencode, pi, mux.
        /// </summary>
        public static List<IHarnessAdapter> All
        {
            get
            {
                return new List<IHarnessAdapter>
                {
                    new ClaudeCodeAdapter(),
                    new CodexAdapter(),
                    new GeminiCliAdapter(),
                    new CursorAdapter(),
                    new OpenCodeAdapter(),
                    new PiAdapter(),
                    new MuxAdapter()
                };
            }
        }

        /// <summary>
        /// Find an adapter by name, including the test adapters fake and fake-file.
        /// </summary>
        /// <param name="name">Adapter name (case-insensitive).</param>
        /// <returns>Adapter, or null.</returns>
        public static IHarnessAdapter? Find(string? name)
        {
            if (String.IsNullOrWhiteSpace(name)) return null;
            string n = name.Trim();
            if (String.Equals(n, "fake", StringComparison.OrdinalIgnoreCase)) return new FakeHarnessAdapter(false);
            if (String.Equals(n, "fake-file", StringComparison.OrdinalIgnoreCase)) return new FakeHarnessAdapter(true);
            if (String.Equals(n, "claude", StringComparison.OrdinalIgnoreCase)) n = "claude-code";
            return All.FirstOrDefault(a => String.Equals(a.Name, n, StringComparison.OrdinalIgnoreCase));
        }
    }
}

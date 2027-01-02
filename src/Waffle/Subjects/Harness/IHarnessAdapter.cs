namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Knows how to run one agent harness CLI non-interactively: the executable, how the prompt is passed (stdin or
    /// a prompt file, never a shell-interpreted argument), the model and reasoning flags, the permission mode that
    /// lets it work in the sandbox without prompting, and how to read the final message and usage.
    /// Implementations must be stateless.
    /// </summary>
    public interface IHarnessAdapter
    {
        /// <summary>
        /// Adapter name, for example claude-code.
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Executable looked up on PATH when no path is given.
        /// </summary>
        string DefaultExecutable { get; }

        /// <summary>
        /// One-line description for listings.
        /// </summary>
        string Description { get; }

        /// <summary>
        /// True when the harness can continue the previous episode (multi-turn cases).
        /// </summary>
        bool SupportsResume { get; }

        /// <summary>
        /// True when ParseOutput can read token usage.
        /// </summary>
        bool ReportsUsage { get; }

        /// <summary>
        /// True when the prompt goes through stdin; false when it goes through a prompt file.
        /// </summary>
        bool PromptViaStdin { get; }

        /// <summary>
        /// True when the adapter has no default executable and needs an explicit path.
        /// </summary>
        bool RequiresExecutablePath { get; }

        /// <summary>
        /// Environment variable that points the harness at a config folder (account), or null when the harness has none.
        /// </summary>
        string? ConfigDirectoryVariable { get; }

        /// <summary>
        /// True when the harness can take an MCP server for one run only, without a change to the files of the user, and can be
        /// told to use no other tools. Default false.
        /// </summary>
        bool SupportsToolServer
        {
            get { return false; }
        }

        /// <summary>
        /// Say how the harness takes the MCP server in invocation.ToolServer for this run. Called for every episode of an adapter
        /// with SupportsToolServer.
        /// </summary>
        /// <param name="invocation">Invocation with a tool server. Not null.</param>
        /// <returns>Files, environment variables and arguments.</returns>
        /// <exception cref="ArgumentNullException">Invocation or its tool server is null.</exception>
        /// <exception cref="NotSupportedException">The harness has no such way.</exception>
        HarnessToolSetup SetUpToolServer(HarnessInvocation invocation)
        {
            ArgumentNullException.ThrowIfNull(invocation);
            throw new NotSupportedException("Harness '" + Name + "' cannot take an MCP server for a single run.");
        }

        /// <summary>
        /// Build the argument list (literal arguments, no shell).
        /// </summary>
        /// <param name="invocation">Invocation. Not null.</param>
        /// <returns>Arguments.</returns>
        /// <exception cref="ArgumentNullException">Invocation is null.</exception>
        List<string> BuildArguments(HarnessInvocation invocation);

        /// <summary>
        /// Read the final message, usage and served model from the harness output.
        /// </summary>
        /// <param name="standardOutput">Captured stdout.</param>
        /// <param name="standardError">Captured stderr.</param>
        /// <returns>Parsed output.</returns>
        HarnessOutput ParseOutput(string standardOutput, string standardError);
    }
}

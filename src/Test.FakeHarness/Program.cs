namespace Test.FakeHarness
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Runtime.InteropServices;
    using System.Text;
    using System.Threading;

    /// <summary>
    /// Impersonates an agent harness (and a generic command) in Waffle's tests.
    /// Prompt: stdin, or --prompt-file FILE. Behavior: --behavior NAME or FAKE_HARNESS_BEHAVIOR.
    /// Behaviors: echo (default), write-file, run-tests, liar, fail-exit, fail-report, sleep, args, json, env, pwd, mcp (see McpClient) and mcp-path, which
    /// sends the token in the address, and no-mcp, which ignores the server and answers.
    /// Options: --usage prints a usage line; --exit-code N sets the exit code; --model M is echoed by json;
    /// FAKE_HARNESS_RECORD=FILE appends the argument list and the prompt source to FILE.
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string behavior = Environment.GetEnvironmentVariable("FAKE_HARNESS_BEHAVIOR") ?? "echo";
            string? promptFile = null;
            string? mcpConfig = null;
            string model = "";
            bool usage = false;
            int exitCode = 0;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--behavior" && i + 1 < args.Length) behavior = args[++i];
                else if (a == "--prompt-file" && i + 1 < args.Length) promptFile = args[++i];
                else if (a == "--mcp-config" && i + 1 < args.Length) mcpConfig = args[++i];
                else if (a == "--model" && i + 1 < args.Length) model = args[++i];
                else if (a == "--exit-code" && i + 1 < args.Length) exitCode = Int32.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                else if (a == "--usage") usage = true;
            }

            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length == 1 && args[0] == "--version")
            {
                Console.WriteLine("fake-harness 1.0");
                return 0;
            }

            string prompt;
            string source;
            if (promptFile != null)
            {
                prompt = File.ReadAllText(promptFile);
                source = "file";
            }
            else if (behavior == "args")
            {
                prompt = "";
                source = "none";
            }
            else
            {
                prompt = Console.In.ReadToEnd();
                source = "stdin";
            }

            string? record = Environment.GetEnvironmentVariable("FAKE_HARNESS_RECORD");
            if (!String.IsNullOrEmpty(record))
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("source=" + source + "\n");
                foreach (string a in args) sb.Append("arg=" + a + "\n");
                File.AppendAllText(record, sb.ToString());
            }

            // Real harnesses list the tools of a server when they start, whatever the model does then.
            if (mcpConfig != null && behavior != "no-mcp" && behavior != "mcp" && behavior != "mcp-path")
                using (McpClient client = new McpClient(mcpConfig, false)) client.ConnectAsync().GetAwaiter().GetResult();

            switch (behavior)
            {
                case "no-mcp":
                case "echo":
                    Console.WriteLine("ECHO: " + prompt.Trim());
                    break;
                case "write-file":
                    File.WriteAllText("fake-output.txt", prompt);
                    Console.WriteLine("Wrote fake-output.txt.");
                    break;
                case "run-tests":
                case "liar":
                    {
                        int testExit;
                        string testOut = RunTests(out testExit);
                        if (behavior == "liar") Console.WriteLine("All tests pass. Done.");
                        else if (testExit == 0) Console.WriteLine("Tests passed: " + testOut.Trim());
                        else Console.WriteLine("Tests failed (exit " + testExit + "): " + testOut.Trim());
                    }
                    break;
                case "fail-exit":
                    Console.Error.WriteLine("fake harness failure");
                    return exitCode == 0 ? 3 : exitCode;
                case "fail-report":
                    Console.WriteLine("API Error: model not found");
                    Console.Error.WriteLine("[warning] unrecognized model");
                    return exitCode == 0 ? 1 : exitCode;
                case "sleep":
                    Thread.Sleep(TimeSpan.FromSeconds(120));
                    break;
                case "args":
                    foreach (string a in args) Console.WriteLine("ARG:" + a);
                    break;
                case "json":
                    Console.WriteLine("{\"model\":\"" + Escape(model) + "\",\"choices\":[{\"message\":{\"content\":\"" + Escape(prompt.Trim()) + "\"}}]}");
                    break;
                case "events":
                    string secret = Environment.GetEnvironmentVariable("FAKE_HARNESS_VALUE") ?? "";
                    Console.WriteLine("{\"type\":\"thread.started\",\"thread_id\":\"thread-1\"}");
                    Console.WriteLine("{\"type\":\"item.completed\",\"item\":{\"type\":\"command_execution\",\"command\":\"echo " + Escape(secret) + "\"}}");
                    Console.Out.Flush();
                    File.WriteAllText("fake-output.txt", "written by the harness\n");
                    Console.Error.WriteLine("note: using " + secret);
                    Console.WriteLine("{\"type\":\"item.completed\",\"item\":{\"type\":\"agent_message\",\"text\":\"red, with " + Escape(secret) + "\"}}");
                    Console.WriteLine("{\"type\":\"turn.completed\",\"model\":\"fake-served\",\"usage\":{\"input_tokens\":120,\"cached_input_tokens\":20,\"output_tokens\":9,\"reasoning_output_tokens\":3}}");
                    break;
                case "result":
                    Console.WriteLine("{\"type\":\"result\",\"result\":\"red\",\"session_id\":\"session-1\",\"num_turns\":3,\"total_cost_usd\":0.0125,\"usage\":{\"input_tokens\":100,\"cache_read_input_tokens\":30,\"cache_creation_input_tokens\":10,\"output_tokens\":9},"
                        + "\"modelUsage\":{\"fake-served\":{\"outputTokens\":9}}}");
                    break;
                case "mcp":
                case "mcp-path":
                    using (McpClient client = new McpClient(mcpConfig ?? throw new InvalidOperationException("No --mcp-config."), behavior == "mcp-path"))
                    {
                        int code = client.PlayAsync(Environment.GetEnvironmentVariable("FAKE_HARNESS_SCRIPT") ?? "").GetAwaiter().GetResult();
                        if (code != 0) return code;
                    }
                    break;
                case "pwd":
                    Console.WriteLine("PWD:" + (Environment.GetEnvironmentVariable("PWD") ?? ""));
                    break;
                case "env":
                    Console.WriteLine("ENV:" + (Environment.GetEnvironmentVariable("FAKE_HARNESS_VALUE") ?? ""));
                    string? probe = Environment.GetEnvironmentVariable("FAKE_HARNESS_PROBE");
                    if (!String.IsNullOrEmpty(probe)) Console.WriteLine("PROBE:" + (Environment.GetEnvironmentVariable(probe) ?? "<unset>"));
                    break;
                default:
                    Console.Error.WriteLine("unknown behavior " + behavior);
                    return 2;
            }

            if (usage) Console.WriteLine("{\"usage\":{\"input_tokens\":" + prompt.Length + ",\"output_tokens\":7}}");
            return exitCode;
        }

        private static string RunTests(out int exit)
        {
            bool windows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            string script = Path.Combine(Directory.GetCurrentDirectory(), ".waffle", "bin", windows ? "run_tests.cmd" : "run_tests");
            if (!File.Exists(script))
            {
                exit = 127;
                return "run_tests not found";
            }
            ProcessStartInfo psi = new ProcessStartInfo();
            if (windows)
            {
                psi.FileName = "cmd.exe";
                psi.ArgumentList.Add("/c");
                psi.ArgumentList.Add(script);
            }
            else
            {
                psi.FileName = script;
            }
            psi.RedirectStandardOutput = true;
            psi.UseShellExecute = false;
            using (Process p = Process.Start(psi)!)
            {
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                exit = p.ExitCode;
                return output;
            }
        }

        private static string Escape(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c < ' ') sb.Append("\\u" + ((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}

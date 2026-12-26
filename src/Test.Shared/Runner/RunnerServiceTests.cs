namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using System.Diagnostics;
    using System.Xml.Linq;
    using Waffle.Exceptions;
    using Waffle.Runner.Service;
    using Waffle.Subjects;

    /// <summary>
    /// Service files for launchd, systemd and Windows, and the steps to install them. Nothing is installed.
    /// </summary>
    public static class RunnerServiceTests
    {
        private const string _Suite = "RunnerService";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner service", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Launchd", "The launchd file starts the program with its exact arguments", LaunchdAsync),
                new TestCaseDescriptor(_Suite, "LaunchdLint", "plutil accepts the launchd file", LaunchdLintAsync, null, Missing("/usr/bin/plutil")),
                new TestCaseDescriptor(_Suite, "SystemdQuoted", "A program with quotes in its path starts through the shell and keeps its process id", QuotedAsync, null, Missing("/bin/sh")),
                new TestCaseDescriptor(_Suite, "Systemd", "The systemd unit quotes paths, percent and dollar signs", SystemdAsync),
                new TestCaseDescriptor(_Suite, "SystemdVerify", "systemd-analyze accepts the unit", SystemdVerifyAsync, null, Missing("/usr/bin/systemd-analyze")),
                new TestCaseDescriptor(_Suite, "Windows", "The scheduled task has valid XML and Windows quoting", WindowsAsync),
                new TestCaseDescriptor(_Suite, "Hostile", "Special characters cannot add settings to a file", HostileAsync),
                new TestCaseDescriptor(_Suite, "Validation", "Missing values and control characters are refused", ValidationAsync),
                new TestCaseDescriptor(_Suite, "InstallLaunchd", "Installing with launchd replaces a running agent and retries while it stops", InstallLaunchdAsync),
                new TestCaseDescriptor(_Suite, "InstallSystemd", "Installing with systemd reloads, enables and restarts", InstallSystemdAsync),
                new TestCaseDescriptor(_Suite, "InstallWindows", "Installing on Windows creates and starts the task", InstallWindowsAsync),
                new TestCaseDescriptor(_Suite, "Failures", "A failing command is reported with its output", FailuresAsync),
                new TestCaseDescriptor(_Suite, "Uninstall", "Uninstalling stops the service, deletes its file only, and can be repeated", UninstallAsync)
            });
        }

        private const string _Odd = "/a b/50% \"x\" $HOME <&>'\\";

        private static string? Missing(string program)
        {
            return File.Exists(program) ? null : program + " does not exist on this system";
        }

        private static RunnerServiceOptions Options(string home)
        {
            return new RunnerServiceOptions
            {
                Executable = "/opt/my tools/waffle",
                Arguments = new List<string> { "runner", "run", "--runner-dir", _Odd },
                RunnerFolder = Path.Combine(home, "cfg"),
                HomeFolder = home,
                User = "OFFICE\\sam",
                Environment = new Dictionary<string, string> { { "PATH", "/usr/bin:/x y/%h/$bin" } }
            };
        }

        private static List<string> Strings(XElement array)
        {
            return array.Elements("string").Select(e => e.Value).ToList();
        }

        private static XElement After(XElement dict, string key)
        {
            return (XElement)dict.Elements("key").Single(k => k.Value == key).NextNode!.ElementsAfterSelfAndSelf().First();
        }

        private static IEnumerable<XElement> ElementsAfterSelfAndSelf(this XNode node)
        {
            if (node is XElement e) yield return e;
            foreach (XElement x in node.ElementsAfterSelf()) yield return x;
        }

        private static XDocument Parse(string xml)
        {
            using (StringReader text = new StringReader(xml))
            using (System.Xml.XmlReader reader = System.Xml.XmlReader.Create(text, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore })) return XDocument.Load(reader);
        }

        private static Task LaunchdAsync(CancellationToken ct)
        {
            XElement dict = Parse(RunnerServiceFile.Render(RunnerServiceKindEnum.Launchd, Options("/Users/sam"))).Root!.Element("dict")!;
            CoreAssert.Equal("eval.waffle.runner", After(dict, "Label").Value, "label");
            CoreAssert.Equal(String.Join("|", "/opt/my tools/waffle", "runner", "run", "--runner-dir", _Odd), String.Join("|", Strings(After(dict, "ProgramArguments"))), "arguments");
            CoreAssert.Equal("/usr/bin:/x y/%h/$bin", After(After(dict, "EnvironmentVariables"), "PATH").Value, "path");
            CoreAssert.Equal("true /Users/sam/cfg/credential.json true 45", After(dict, "RunAtLoad").Name + " " + After(After(dict, "KeepAlive"), "PathState").Element("key")!.Value + " " + After(After(dict, "KeepAlive"), "PathState").Element("true")!.Name + " " + After(dict, "ExitTimeOut").Value, "behavior");
            CoreAssert.Equal("/Users/sam/Library/LaunchAgents/eval.waffle.runner.plist", RunnerServiceFile.PathFor(RunnerServiceKindEnum.Launchd, Options("/Users/sam")), "file");
            return Task.CompletedTask;
        }

        private static async Task QuotedAsync(CancellationToken ct)
        {
            // What systemd starts once it has read the quotes, the doubled dollar signs and the doubled percent signs.
            string folder = Path.Combine(RunnerFixture.TempFolder(), "a 'b' \"c\" $HOME 5%\\d");
            Directory.CreateDirectory(folder);
            string program = Path.Combine(folder, "waffle");
            await File.WriteAllTextAsync(program, "#!/bin/sh\necho \"$#|$1|$2|$$|$PPID\"\nexit 7\n", ct).ConfigureAwait(false);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            RunnerServiceOptions o = Options("/home/sam");
            o.Executable = program;
            o.Arguments = new List<string> { "a $b", "" };
            string line = RunnerServiceFile.Render(RunnerServiceKindEnum.Systemd, o).Split('\n').Single(l => l.StartsWith("ExecStart=", StringComparison.Ordinal));
            List<string> words = System.Text.RegularExpressions.Regex.Matches(line.Substring(10), "\"((?:[^\"\\\\]|\\\\.)*)\"|(\\S+)")
                .Select(m => m.Groups[2].Success ? m.Groups[2].Value : System.Text.RegularExpressions.Regex.Replace(m.Groups[1].Value, "\\\\(.)", "$1").Replace("$$", "$", StringComparison.Ordinal).Replace("%%", "%", StringComparison.Ordinal)).ToList();
            CoreAssert.Equal("/bin/sh", words[0], "program");
            ProcessRunResult r = await new RunnerServiceCommand().RunAsync(words[0], words.Skip(1).ToList(), ct).ConfigureAwait(false);
            Directory.Delete(Path.GetDirectoryName(folder)!, true);
            string[] said = r.StandardOutput.Trim().Split('|');
            CoreAssert.True(r.ExitCode == 7 && said.Length == 5 && said[0] == "2" && said[1] == "a $b" && said[2] == "", "exit " + r.ExitCode + ": " + r.StandardOutput + r.StandardError);
            // Without exec the shell would stay between the service and the runner.
            CoreAssert.Equal(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture), said[4], "the parent of the program");
        }

        private static async Task CheckAsync(string program, RunnerServiceKindEnum kind, string name, List<string> arguments, CancellationToken ct)
        {
            string folder = RunnerFixture.TempFolder();
            string file = Path.Combine(folder, name);
            RunnerServiceOptions o = Options(folder);
            // The checker wants a program that exists. Its folder has characters that mean something in a service file.
            string programs = Path.Combine(folder, "a b $HOME 50%h 'c'");
            Directory.CreateDirectory(programs);
            o.Executable = Path.Combine(programs, "sh");
            File.Copy("/bin/sh", o.Executable);
            await File.WriteAllTextAsync(file, RunnerServiceFile.Render(kind, o), RunnerServiceFile.EncodingFor(kind), ct).ConfigureAwait(false);
            arguments.Add(file);
            ProcessRunResult r = await new RunnerServiceCommand().RunAsync(program, arguments, ct).ConfigureAwait(false);
            Directory.Delete(folder, true);
            CoreAssert.Equal(0, r.ExitCode, program + ": " + r.StandardOutput + r.StandardError);
        }

        private static Task LaunchdLintAsync(CancellationToken ct)
        {
            return CheckAsync("/usr/bin/plutil", RunnerServiceKindEnum.Launchd, "a.plist", new List<string> { "-lint" }, ct);
        }

        private static Task SystemdVerifyAsync(CancellationToken ct)
        {
            return CheckAsync("/usr/bin/systemd-analyze", RunnerServiceKindEnum.Systemd, "waffle-runner.service", new List<string> { "--user", "verify" }, ct);
        }

        private static Task SystemdAsync(CancellationToken ct)
        {
            List<string> lines = RunnerServiceFile.Render(RunnerServiceKindEnum.Systemd, Options("/home/sam")).Split('\n').ToList();
            CoreAssert.True(lines.Contains("ExecStart=\"/opt/my tools/waffle\" \"runner\" \"run\" \"--runner-dir\" \"/a b/50%% \\\"x\\\" $$HOME <&>'\\\\\""), "command: " + lines.Single(l => l.StartsWith("ExecStart", StringComparison.Ordinal)));
            CoreAssert.True(lines.Contains("Environment=\"PATH=/usr/bin:/x y/%%h/$bin\""), "environment: " + lines.Single(l => l.StartsWith("Environment", StringComparison.Ordinal)));
            RunnerServiceOptions odd = Options("/home/sam");
            odd.Executable = "/opt/$x 5%/waffle";
            string command = RunnerServiceFile.Render(RunnerServiceKindEnum.Systemd, odd).Split('\n').Single(l => l.StartsWith("ExecStart", StringComparison.Ordinal));
            odd.RunnerFolder = "/a b/5%/";
            CoreAssert.True(RunnerServiceFile.Render(RunnerServiceKindEnum.Systemd, odd).Contains("\nConditionPathExists=/a b/5%%/credential.json\n", StringComparison.Ordinal), "the condition takes a path without quotes");
            CoreAssert.True(command.StartsWith("ExecStart=\"/opt/$x 5%%/waffle\" ", StringComparison.Ordinal), "systemd replaces no variables in the path of the program: " + command);
            odd.Executable = "/opt/it's \"$x\" 5%\\/waffle";
            odd.Arguments = new List<string> { "run" };
            command = RunnerServiceFile.Render(RunnerServiceKindEnum.Systemd, odd).Split('\n').Single(l => l.StartsWith("ExecStart", StringComparison.Ordinal));
            CoreAssert.Equal("ExecStart=/bin/sh -c \"exec \\\"$$0\\\" \\\"$$@\\\"\" \"/opt/it's \\\"$$x\\\" 5%%\\\\/waffle\" \"run\"", command, "systemd refuses quotes and backslashes in the path of the program");
            foreach (string l in new string[] { "ConditionPathExists=/home/sam/cfg/credential.json", "Restart=always", "RestartSec=10", "KillMode=mixed", "TimeoutStopSec=45", "UMask=0077", "WantedBy=default.target" }) CoreAssert.True(lines.Contains(l), l);
            CoreAssert.Equal("/home/sam/.config/systemd/user/waffle-runner.service", RunnerServiceFile.PathFor(RunnerServiceKindEnum.Systemd, Options("/home/sam")), "file");
            return Task.CompletedTask;
        }

        private static Task WindowsAsync(CancellationToken ct)
        {
            RunnerServiceOptions o = Options("/w/sam");
            o.Executable = "C:\\Program Files\\waffle.exe";
            o.Arguments = new List<string> { "run", "", "C:\\my dir\\", "a\"b", "x\\\"y", "plain\\path" };
            XNamespace n = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            XElement task = Parse(RunnerServiceFile.Render(RunnerServiceKindEnum.TaskScheduler, o)).Root!;
            XElement exec = task.Descendants(n + "Exec").Single();
            CoreAssert.Equal("C:\\Program Files\\waffle.exe", exec.Element(n + "Command")!.Value, "program");
            CoreAssert.Equal("run \"\" \"C:\\my dir\\\\\" \"a\\\"b\" \"x\\\\\\\"y\" plain\\path", exec.Element(n + "Arguments")!.Value, "arguments");
            CoreAssert.Equal("OFFICE\\sam", task.Descendants(n + "LogonTrigger").Single().Element(n + "UserId")!.Value, "user");
            CoreAssert.Equal("PT0S LeastPrivilege", task.Descendants(n + "ExecutionTimeLimit").Single().Value + " " + task.Descendants(n + "RunLevel").Single().Value, "settings");
            CoreAssert.Equal("utf-16", RunnerServiceFile.EncodingFor(RunnerServiceKindEnum.TaskScheduler).WebName, "encoding");
            return Task.CompletedTask;
        }

        private static Task HostileAsync(CancellationToken ct)
        {
            RunnerServiceOptions o = Options("/home/sam");
            o.Arguments = new List<string> { "</string></array><key>UserName</key><string>root", "\" ; ExecStartPre=/bin/evil" };
            XElement dict = Parse(RunnerServiceFile.Render(RunnerServiceKindEnum.Launchd, o)).Root!.Element("dict")!;
            CoreAssert.True(!dict.Elements("key").Any(k => k.Value == "UserName"), "a key was added");
            CoreAssert.Equal(3, Strings(After(dict, "ProgramArguments")).Count, "arguments");
            CoreAssert.Equal(1, RunnerServiceFile.Render(RunnerServiceKindEnum.Systemd, o).Split('\n').Count(l => l.StartsWith("Exec", StringComparison.Ordinal)), "lines that start programs");
            return Task.CompletedTask;
        }

        private static Task ValidationAsync(CancellationToken ct)
        {
            RunnerServiceOptions o = Options("/home/sam");
            CoreAssert.Throws<ArgumentException>(() => o.Executable = "/a\nExecStartPre=/bin/evil", "a line break in the program");
            CoreAssert.Throws<ArgumentException>(() => o.Arguments = new List<string> { "a\nb" }, "a line break in an argument");
            CoreAssert.Throws<ArgumentException>(() => o.Environment = new Dictionary<string, string> { { "A", "1\n2" } }, "a line break in a variable");
            CoreAssert.Throws<ArgumentException>(() => o.Environment = new Dictionary<string, string> { { "A=B", "1" } }, "a variable name");
            CoreAssert.Throws<ArgumentNullException>(() => o.Environment = null!, "null");
            foreach (RunnerServiceKindEnum kind in Enum.GetValues<RunnerServiceKindEnum>())
            {
                RunnerServiceOptions late = Options("/home/sam");
                late.Environment["PATH"] = "/bin\nExecStartPre=/bin/evil";
                CoreAssert.Throws<ArgumentException>(() => RunnerServiceFile.Render(kind, late), kind + ": a line break put into the variables later");
                late = Options("/home/sam");
                late.Arguments.Add("a\nb");
                CoreAssert.Throws<ArgumentException>(() => RunnerServiceFile.Render(kind, late), kind + ": a line break put into the arguments later");
            }
            CoreAssert.Throws<ArgumentException>(() => RunnerServiceFile.Render(RunnerServiceKindEnum.Systemd, new RunnerServiceOptions()), "empty options");
            o.Executable = "waffle";
            CoreAssert.Throws<ArgumentException>(() => RunnerServiceFile.Render(RunnerServiceKindEnum.Launchd, o), "a relative program");
            return Task.CompletedTask;
        }

        private static async Task WithAsync(RunnerServiceKindEnum kind, Func<RunnerServiceInstaller, FakeServiceCommand, Task> test)
        {
            string home = RunnerFixture.TempFolder();
            FakeServiceCommand command = new FakeServiceCommand();
            await test(new RunnerServiceInstaller(kind, Options(home), command, TimeSpan.FromMilliseconds(1)), command).ConfigureAwait(false);
            Directory.Delete(home, true);
        }

        private static Task InstallLaunchdAsync(CancellationToken ct)
        {
            return WithAsync(RunnerServiceKindEnum.Launchd, async (installer, command) =>
            {
                int tries = 0;
                command.ExitCode = l => l.StartsWith("launchctl bootstrap", StringComparison.Ordinal) && (tries += 1) < 4 ? 5 : 0;
                await installer.InstallAsync(ct).ConfigureAwait(false);
                CoreAssert.Equal(installer.Content, File.ReadAllText(installer.FilePath), "file");
                CoreAssert.Equal("id -u|launchctl bootout gui/501/eval.waffle.runner|launchctl bootstrap gui/501 " + installer.FilePath, String.Join("|", command.Lines.Distinct()), "steps");
                CoreAssert.True(command.Lines.Count(l => l.Contains("bootstrap", StringComparison.Ordinal)) >= 2, "tried again while the old one stops");
            });
        }

        private static Task InstallSystemdAsync(CancellationToken ct)
        {
            return WithAsync(RunnerServiceKindEnum.Systemd, async (installer, command) =>
            {
                await installer.InstallAsync(ct).ConfigureAwait(false);
                CoreAssert.True(File.Exists(installer.FilePath), "file");
                CoreAssert.Equal("systemctl --user daemon-reload|systemctl --user enable waffle-runner.service|systemctl --user restart waffle-runner.service", String.Join("|", command.Lines), "steps");
            });
        }

        private static Task InstallWindowsAsync(CancellationToken ct)
        {
            return WithAsync(RunnerServiceKindEnum.TaskScheduler, async (installer, command) =>
            {
                await installer.InstallAsync(ct).ConfigureAwait(false);
                CoreAssert.Equal("schtasks /End /TN WaffleRunner|schtasks /Create /TN WaffleRunner /XML " + installer.FilePath + " /F|schtasks /Run /TN WaffleRunner", String.Join("|", command.Lines), "steps");
                byte[] bytes = File.ReadAllBytes(installer.FilePath);
                CoreAssert.True(bytes[0] == 0xFF && bytes[1] == 0xFE, "UTF-16 with its mark");
            });
        }

        private static async Task FailuresAsync(CancellationToken ct)
        {
            foreach (RunnerServiceKindEnum kind in Enum.GetValues<RunnerServiceKindEnum>())
            {
                await WithAsync(kind, async (installer, command) =>
                {
                    command.ExitCode = l => 7;
                    string message = "";
                    try { await installer.InstallAsync(ct).ConfigureAwait(false); }
                    catch (WaffleException ex) { message = ex.Message; }
                    CoreAssert.True(message.Contains("exit code 7", StringComparison.Ordinal) && message.Contains("no such thing", StringComparison.Ordinal), kind + ": " + message);
                }).ConfigureAwait(false);
            }
        }

        private static async Task UninstallAsync(CancellationToken ct)
        {
            foreach (RunnerServiceKindEnum kind in Enum.GetValues<RunnerServiceKindEnum>())
            {
                await WithAsync(kind, async (installer, command) =>
                {
                    CoreAssert.True(!await installer.UninstallAsync(ct).ConfigureAwait(false), "nothing to remove");
                    CoreAssert.Equal(0, command.Lines.Count, "no command without a file");
                    await installer.InstallAsync(ct).ConfigureAwait(false);
                    string neighbour = Path.Combine(Path.GetDirectoryName(installer.FilePath)!, "other.file");
                    File.WriteAllText(neighbour, "x");
                    command.Lines.Clear();
                    command.ExitCode = l => l.Contains(" print ", StringComparison.Ordinal) ? 113 : 0;
                    CoreAssert.True(await installer.UninstallAsync(ct).ConfigureAwait(false), "removed");
                    CoreAssert.True(!File.Exists(installer.FilePath) && File.Exists(neighbour), "only the own file is deleted");
                    CoreAssert.True(command.Lines.Exists(l => l.Contains("bootout", StringComparison.Ordinal) || l.Contains("disable --now", StringComparison.Ordinal) || l.Contains("/Delete", StringComparison.Ordinal)), "stopped: " + String.Join("|", command.Lines));
                }).ConfigureAwait(false);
            }
        }
    }
}

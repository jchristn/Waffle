namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Service;

    /// <summary>
    /// waffle runner install-service and uninstall-service.
    /// </summary>
    internal static class RunnerServiceActions
    {
        internal static async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, string folder, bool install, CancellationToken token)
        {
            RunnerServiceKindEnum kind = RunnerServiceInstaller.CurrentKind();
            RunnerServiceInstaller installer = new RunnerServiceInstaller(kind, Options(env, folder, kind), new RunnerServiceCommand());
            if (a.GetFlag("--dry-run"))
            {
                await env.Stdout.WriteLineAsync(install ? "Would write " + installer.FilePath + ":" : "Would stop the service and delete " + installer.FilePath).ConfigureAwait(false);
                if (install) await env.Stdout.WriteAsync(installer.Content).ConfigureAwait(false);
                return ExitCodes.Success;
            }
            if (!install)
            {
                bool removed = await installer.UninstallAsync(token).ConfigureAwait(false);
                await env.Stdout.WriteLineAsync(removed ? "The service was removed. The enrollment and policy are still in " + folder + "." : "No service is installed.").ConfigureAwait(false);
                return ExitCodes.Success;
            }
            if (new RunnerCredentialStore(folder).Load() == null) throw new WaffleConfigurationException("This computer is not enrolled. Enroll it before you install the service.");
            await installer.InstallAsync(token).ConfigureAwait(false);
            await env.Stdout.WriteLineAsync("The service is installed and started. It starts again when you log in.").ConfigureAwait(false);
            if (kind == RunnerServiceKindEnum.Systemd) await env.Stdout.WriteLineAsync("To keep it running after you log out, run: loginctl enable-linger").ConfigureAwait(false);
            else await env.Stdout.WriteLineAsync("Its log is " + LogFile(folder) + ".").ConfigureAwait(false);
            await env.Stdout.WriteLineAsync("Keys from your shell do not reach the service. Put those it needs in " + Path.Combine(folder, "keys.env") + ", readable only by you.").ConfigureAwait(false);
            return ExitCodes.Success;
        }

        private static string LogFile(string folder)
        {
            return Path.Combine(folder, "runner.log");
        }

        private static RunnerServiceOptions Options(CliEnvironment env, string folder, RunnerServiceKindEnum kind)
        {
            string program = Environment.ProcessPath ?? throw new WaffleConfigurationException("The path of the waffle program is unknown.");
            List<string> arguments = new List<string>();
            if (String.Equals(Path.GetFileNameWithoutExtension(program), "dotnet", StringComparison.OrdinalIgnoreCase)) arguments.Add(Path.Combine(AppContext.BaseDirectory, "Waffle.Cli.dll"));
            arguments.AddRange(new string[] { "runner", "run", "--runner-dir", folder });
            // The systemd journal keeps the log on Linux.
            if (kind != RunnerServiceKindEnum.Systemd) arguments.AddRange(new string[] { "--log-file", LogFile(folder) });
            RunnerServiceOptions options = new RunnerServiceOptions
            {
                Executable = program,
                Arguments = arguments,
                RunnerFolder = folder,
                HomeFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                User = Environment.UserDomainName + "\\" + Environment.UserName
            };
            // Harnesses are found on the PATH. Nothing else of the shell is copied, because it may hold keys.
            foreach (string name in new string[] { "PATH", "DOTNET_ROOT" })
            {
                string? value = env.GetEnvironmentVariable(name);
                if (!String.IsNullOrEmpty(value)) options.Environment[name] = value;
            }
            return options;
        }
    }
}

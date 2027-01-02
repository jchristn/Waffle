namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Settings;
    using Waffle.Server.Events;
    using Waffle.Server.Http;

    /// <summary>
    /// The files that build, start and publish Waffle use the names, ports, paths and version of the code. They are read as
    /// text, so nothing here needs Docker.
    /// </summary>
    public static class DeploymentTests
    {
        private const string _Suite = "ServerDeployment";
        private const string _Compose = "docker/compose.yaml";
        private const string _Nginx = "dashboard/nginx.conf.template";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? skip = RepoPaths.FindRoot() == null ? "repository not found next to the test binary" : null;
            return new TestSuiteDescriptor(_Suite, "Docker, CI and release files", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "ServerSettings", "Variables and factory settings of the stack exist and are accepted by the server", ServerSettings, skip),
                ServerSuites.Case(_Suite, "ComposeVariables", "compose.yaml and .env.example have the same variables and defaults", ComposeVariables, skip),
                ServerSuites.Case(_Suite, "Ports", "Ports agree between the code, Compose, the images, Prometheus and the documents", Ports, skip),
                ServerSuites.Case(_Suite, "Proxy", "nginx and Vite pass on every route but /metrics, with room for uploads and sockets", Proxy, skip),
                ServerSuites.Case(_Suite, "ImageFiles", "Everything the server is built from is in the build context", ImageFiles, skip),
                ServerSuites.Case(_Suite, "Images", "Compose runs named images with a tag and builds none, and the build scripts make them", Images, skip),
                ServerSuites.Case(_Suite, "Version", "Every file names the version in Directory.Build.props", Version, skip),
                ServerSuites.Case(_Suite, "Scripts", "Shell scripts have LF, Windows scripts CRLF and ASCII, and each has its partner", Scripts, skip),
                ServerSuites.Case(_Suite, "Workflow", "CI runs every check and requires PostgreSQL", Workflow, skip),
                ServerSuites.Case(_Suite, "DashboardTests", "Every test file of the dashboard belongs to a test run", DashboardTests, skip)
            });
        }

        private static string Root()
        {
            return RepoPaths.FindRoot() ?? throw new InvalidOperationException("The repository was not found.");
        }

        private static string Read(string path)
        {
            return File.ReadAllText(Path.Combine(Root(), path)).Replace("\r\n", "\n", StringComparison.Ordinal);
        }

        private static List<string> All(string text, string pattern)
        {
            return Regex.Matches(text, pattern, RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
        }

        private static string One(string text, string pattern, string what)
        {
            List<string> found = All(text, pattern).Distinct().ToList();
            CoreAssert.True(found.Count == 1, what + ": expected one value but found " + String.Join(", ", found));
            return found[0];
        }

        private static string Service(string name)
        {
            return One(Read(_Compose), "^(  " + Regex.Escape(name) + ":\\n(?:(?:    .*| *#.*)?\\n)+)", "service " + name);
        }

        private static void Same(IEnumerable<string> expected, IEnumerable<string> actual, string what)
        {
            CoreAssert.Equal(String.Join(", ", expected.Distinct().Order(StringComparer.Ordinal)), String.Join(", ", actual.Distinct().Order(StringComparer.Ordinal)), what);
        }

        private static Task ServerSettings(CancellationToken ct)
        {
            HashSet<string> known = SettingsCatalog.All.Select(d => d.EnvironmentVariable).Append("WAFFLE_SETTINGS").ToHashSet(StringComparer.Ordinal);
            string server = Service("server");
            List<string> names = All(server, "^      (WAFFLE_[A-Z_]+):");
            names.AddRange(All(Read("src/Waffle.Server/Dockerfile"), "\\b(WAFFLE_[A-Z_]+)="));
            names.AddRange(All(Read("scripts/test-postman.sh"), "\\b(WAFFLE_[A-Z_]+)="));
            CoreAssert.True(names.Count >= 12, "variables found: " + names.Count);
            Same(new List<string>(), names.Where(n => !known.Contains(n)), "variables that the server does not read");

            string factory = Path.Combine(Root(), "docker", "factory", "waffle", "waffle.json");
            CoreAssert.True(Service("server").Contains("- ./factory/waffle:/app/factory:ro", StringComparison.Ordinal) && Read("src/Waffle.Server/docker-entrypoint.sh").Contains("cp /app/factory/waffle.json", StringComparison.Ordinal), "the factory settings are mounted where the server looks for them");
            foreach (string database in new string[] { "sqlite", "postgresql" })
            {
                Dictionary<string, string> values = Regex.Matches(server, "^      (WAFFLE_[A-Z_]+): (.*)$", RegexOptions.Multiline).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
                values["WAFFLE_SECURITY_MASTER_KEY"] = new string('a', 64);
                values["WAFFLE_DATABASE_PASSWORD"] = new string('b', 64);
                values["WAFFLE_DATABASE_TYPE"] = database;
                values["WAFFLE_REST_HOSTNAME"] = "0.0.0.0";
                ServerSettings settings = SettingsManager.Load(factory, n => values.GetValueOrDefault(n)).Current;
                CoreAssert.Equal(database + " postgres waffle waffle", settings.Database.Type + " " + settings.Database.Hostname + " " + settings.Database.Name + " " + settings.Database.Username, "database");
                // The collector of the stack, on the port that it opens for this protocol.
                Uri collector = new Uri(settings.Metrics.OtlpEndpoint!);
                CoreAssert.True(Service(collector.Host).Length > 0 && settings.Metrics.OtlpProtocol == "grpc", "telemetry goes to a service of the stack");
                CoreAssert.Equal(One(Read("docker/observability/collector.yaml"), "grpc: \\{ endpoint: 0\\.0\\.0\\.0:(\\d+) \\}", "port of the collector"), collector.Port.ToString(CultureInfo.InvariantCulture), "port of the collector");
            }
            Same(new List<string> { "waffle" }, All(Service("postgres"), "POSTGRES_(?:DB|USER): (.*)"), "name and user of the database");
            return Task.CompletedTask;
        }

        private static Task ComposeVariables(CancellationToken ct)
        {
            string compose = Read(_Compose);
            string example = Read("docker/.env.example");
            // Compose itself reads this one.
            Same(All(compose, "\\$\\{([A-Z_]+)").Append("COMPOSE_PROFILES"), All(example, "^([A-Z_]+)="), "variables");
            foreach (Match m in Regex.Matches(compose, "\\$\\{([A-Z_]+):-([^}]*)\\}"))
            {
                string value = One(example, "^" + m.Groups[1].Value + "=(.*)$", m.Groups[1].Value);
                // The sign-in is shown only while .env has it.
                if (m.Groups[1].Value != "WAFFLE_GRAFANA_SIGN_IN") CoreAssert.Equal(value, m.Groups[2].Value, "default of " + m.Groups[1].Value);
            }
            string scripts = String.Join("\n", Directory.GetFiles(Path.Combine(Root(), "docker"), "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".sh", StringComparison.Ordinal) || f.EndsWith(".ps1", StringComparison.Ordinal)).Select(File.ReadAllText));
            Same(new List<string>(), All(scripts, "\\b(WAFFLE_[A-Z_]+)\\b").Except(All(example, "^([A-Z_]+)=")), "variables of the scripts that .env.example lacks");
            return Task.CompletedTask;
        }

        private static Task Ports(CancellationToken ct)
        {
            string port = new RestSettings().Port.ToString(CultureInfo.InvariantCulture);
            string dockerfile = Read("src/Waffle.Server/Dockerfile");
            CoreAssert.Equal(port, One(dockerfile, "^EXPOSE (\\d+)", "port of the image"), "port of the image");
            CoreAssert.Equal(port, One(dockerfile, "http://127\\.0\\.0\\.1:(\\d+)/ready", "health check of the image"), "health check of the image");
            CoreAssert.Equal(port, One(Service("server"), "http://127\\.0\\.0\\.1:(\\d+)/ready", "health check"), "health check");
            CoreAssert.Equal(port, One(Service("dashboard"), "WAFFLE_API_UPSTREAM: http://server:(\\d+)", "upstream"), "upstream");
            string web = One(Read("dashboard/Dockerfile"), "^EXPOSE (\\d+)", "port of the dashboard");
            CoreAssert.Equal(web, One(Read(_Nginx), "^    listen (\\d+);", "port of nginx"), "port of nginx");

            Dictionary<string, string> inside = new Dictionary<string, string>();
            Dictionary<string, string> outside = new Dictionary<string, string>();
            string document = Read("docker/PORTS.md") + Read("docs/DOCKER.md");
            string compose = Read(_Compose);
            foreach (string name in new string[] { "server", "dashboard", "grafana", "prometheus", "tempo", "loki" })
            {
                Match m = Regex.Match(Service(name), "ports: \\[\"(.*):\\$\\{WAFFLE_" + name.ToUpperInvariant() + "_PORT:-(\\d+)\\}:(\\d+)\"\\]");
                CoreAssert.True(m.Success, name + " has no port setting of its own");
                CoreAssert.Equal(name == "server" || name == "dashboard" ? "${WAFFLE_BIND_ADDRESS:-127.0.0.1}" : "127.0.0.1", m.Groups[1].Value, name + ": address");
                outside[name] = m.Groups[2].Value;
                inside[name] = m.Groups[3].Value;
                CoreAssert.True(document.Contains("| " + m.Groups[2].Value + " | ", StringComparison.Ordinal) && document.Contains("| `" + name + "` | <http://127.0.0.1:" + m.Groups[2].Value + "> |", StringComparison.Ordinal), name + ": port " + m.Groups[2].Value + " is missing in PORTS.md or DOCKER.md");
                Same(new List<string> { m.Groups[2].Value }, All(compose, "WAFFLE_" + name.ToUpperInvariant() + "_PORT:-(\\d+)"), name + ": defaults");
            }
            CoreAssert.Equal("8840 8841 8842 8843 8844 8845", String.Join(" ", outside.Values), "ports on this computer");
            CoreAssert.Equal(port + " " + web, inside["server"] + " " + inside["dashboard"], "ports in the containers");
            CoreAssert.Equal(inside["tempo"], One(Read("docker/observability/tempo.yaml"), "http_listen_port: (\\d+)", "tempo"), "tempo");
            CoreAssert.Equal(inside["loki"], One(Read("docker/observability/loki.yaml"), "http_listen_port: (\\d+)", "loki"), "loki");

            inside["otel-collector"] = One(Read("docker/observability/collector.yaml"), "host: 0\\.0\\.0\\.0, port: (\\d+)", "metrics of the collector");
            List<string> targets = All(Read("docker/observability/prometheus.yaml"), "targets: \\[\"([^\"]+)\"\\]");
            Same(new string[] { "server", "otel-collector", "tempo", "loki", "grafana" }.Select(n => n + ":" + inside[n]).Append("127.0.0.1:" + inside["prometheus"]), targets, "targets of Prometheus");
            Same(new List<string> { "http://127.0.0.1:" + outside["dashboard"], "http://localhost:" + outside["dashboard"] }, new RestSettings().CorsOrigins, "allowed origins");
            return Task.CompletedTask;
        }

        private static bool Passes(List<string> locations, string path)
        {
            return locations.Any(l => l.StartsWith("= ", StringComparison.Ordinal) ? path == l.Substring(2) : path.StartsWith(l, StringComparison.Ordinal));
        }

        private static Task Proxy(CancellationToken ct)
        {
            string nginx = Read(_Nginx);
            List<string> passed = All(nginx, "location ([^{]+?) \\{ proxy_pass \\$\\{WAFFLE_API_UPSTREAM\\}; \\}");
            List<string> paths = RouteTable.All.Select(r => r.Path).Concat(new string[] { EventSocket.Path, "/" + RunnerProtocol.LinkPath, "/" + RunnerProtocol.EnrollmentPath }).ToList();
            // Metrics have no sign-in, so they stay inside the stack.
            Same(new List<string> { "/metrics" }, paths.Where(p => !Passes(passed, p)), "routes that the proxy does not pass on");

            string vite = Read("dashboard/vite.config.ts");
            List<string> development = All(vite, "^  '([^']+)': \\{ target").Select(p => p.StartsWith('^') ? p.EndsWith('$') ? "= " + p.Substring(1, p.Length - 2) : p.Substring(1) : "= " + p).ToList();
            Same(passed, development, "paths of nginx and Vite");
            CoreAssert.True(vite.Contains("'^/api/': { target, changeOrigin: false, ws: true }", StringComparison.Ordinal), "Vite passes sockets on");

            CoreAssert.Equal(new RestSettings().MaxUploadBytes, Int64.Parse(One(nginx, "client_max_body_size (\\d+)m;", "body limit"), CultureInfo.InvariantCulture) * 1048576, "body limit");
            foreach (string line in new string[] { "proxy_http_version 1.1;", "proxy_set_header Host $http_host;", "proxy_set_header Upgrade $http_upgrade;", "proxy_set_header Connection $connection_upgrade;", "proxy_buffering off;" })
                CoreAssert.True(nginx.Contains("\n    " + line + "\n", StringComparison.Ordinal), "missing: " + line);
            // A header or limit of its own in a location would replace those above.
            Same(new List<string>(), All(nginx, "location [^{]+\\{[^}]*((?:proxy_set_header|add_header|client_max_body_size)[^;]*);"), "settings inside locations");
            foreach (string wait in All(nginx, "proxy_(?:read|send)_timeout (\\d+)s;")) CoreAssert.True(Int32.Parse(wait, CultureInfo.InvariantCulture) >= 600, "a socket or a long answer may be quiet for a while: " + wait);
            return Task.CompletedTask;
        }

        private static void References(string project, HashSet<string> found)
        {
            string full = Path.GetFullPath(project);
            if (!found.Add(full)) return;
            foreach (string next in All(File.ReadAllText(full), "<ProjectReference Include=\"([^\"]+)\"")) References(Path.Combine(Path.GetDirectoryName(full)!, next.Replace('\\', Path.DirectorySeparatorChar)), found);
        }

        private static Task ImageFiles(CancellationToken ct)
        {
            HashSet<string> projects = new HashSet<string>(StringComparer.Ordinal);
            References(Path.Combine(Root(), "src", "Waffle.Server", "Waffle.Server.csproj"), projects);
            string dockerfile = Read("src/Waffle.Server/Dockerfile");
            string server = Path.GetFullPath(Root());
            Same(projects.Select(p => Path.GetRelativePath(server, p).Replace('\\', '/')), All(dockerfile, "^COPY (src/\\S+\\.csproj) "), "projects that are copied before the restore");

            List<string> allowed = All(Read(".dockerignore"), "^!(.+)$");
            List<string> needed = projects.SelectMany(p => All(File.ReadAllText(p), "Include=\"\\.\\.[\\\\/]\\.\\.[\\\\/]([^\"]+)\"")).Select(p => p.Replace('\\', '/')).ToList();
            CoreAssert.True(needed.Count >= 5, "files outside src: " + needed.Count);
            // COPY from the folder of the build, not from another stage.
            needed.AddRange(All(dockerfile, "^COPY (?:--chmod=\\d+ )?([^\\s-]\\S*[^\\s.]) "));
            Same(new List<string>(), needed.Where(n => !allowed.Any(a => n == a || n.StartsWith(a + "/", StringComparison.Ordinal))), "files that .dockerignore leaves out");
            Same(new List<string>(), allowed.Where(a => !Path.Exists(Path.Combine(Root(), a))), "names in .dockerignore that do not exist");
            foreach (string mount in All(Read(_Compose), "- (\\.\\.?/[^:]+):")) CoreAssert.True(Path.Exists(Path.Combine(Root(), "docker", mount)), "Compose mounts " + mount + ", which does not exist");
            return Task.CompletedTask;
        }

        private static Task Images(CancellationToken ct)
        {
            string compose = Read(_Compose);
            CoreAssert.True(!Regex.IsMatch(compose, "^\\s*build:", RegexOptions.Multiline), "Compose must not build images");
            List<string> services = All(One(compose, "^services:\\n((?:(?: .*|#.*)?\\n)+)", "services"), "^  ([a-z-]+):$");
            CoreAssert.True(services.Count >= 8, "services: " + String.Join(", ", services));
            foreach (string service in services) CoreAssert.True(Regex.IsMatch(One(Service(service), "^    image: (.+)$", "image of " + service), "^[a-z0-9./-]+:(\\$\\{[A-Z_]+:-)?v?[0-9][^:]*$"), service + " needs an image with a tag that names a version");
            string stack = Read("docker/start.sh") + Read("docker/update.sh") + Read("docker/common/stack.ps1");
            CoreAssert.True(!Regex.IsMatch(stack, "compose (?:up .*--build|build)"), "the scripts of the stack must not build images");
            foreach (string part in new string[] { "server", "dashboard" })
            {
                string image = "jchristn77/waffle-" + part;
                CoreAssert.True(Service(part).Contains("    image: " + image + ":${WAFFLE_IMAGE_TAG:-", StringComparison.Ordinal), "image of " + part);
                CoreAssert.Equal(image, One(Read("build-" + part + ".sh"), "^image=\"(.+)\"$", "build-" + part + ".sh"), "build-" + part + ".sh");
                CoreAssert.Equal(image, One(Read("build-" + part + ".bat"), "^set IMAGE=(.+)$", "build-" + part + ".bat"), "build-" + part + ".bat");
            }
            return Task.CompletedTask;
        }

        private static Task Version(CancellationToken ct)
        {
            string version = One(Read("src/Directory.Build.props"), "<Version>(.+)</Version>", "version");
            using (JsonDocument package = JsonDocument.Parse(Read("dashboard/package.json")))
            using (JsonDocument locked = JsonDocument.Parse(Read("dashboard/package-lock.json")))
            {
                CoreAssert.Equal(version, package.RootElement.GetProperty("version").GetString(), "dashboard/package.json");
                CoreAssert.Equal(version, locked.RootElement.GetProperty("version").GetString(), "dashboard/package-lock.json");
                CoreAssert.Equal(version, locked.RootElement.GetProperty("packages").GetProperty("").GetProperty("version").GetString(), "dashboard/package-lock.json, packages");
            }
            CoreAssert.Equal(version, One(Read("src/Test.Consumer/Test.Consumer.csproj"), "<WaffleEvalVersion [^>]*>(.+)</WaffleEvalVersion>", "consumer"), "Test.Consumer.csproj");
            CoreAssert.Equal(version, One(Read("dashboard/mock/openapi.ts"), "title: 'Waffle', version: '([^']+)'", "OpenAPI of the mock"), "OpenAPI of the mock");
            string tags = Read(_Compose) + Read("docker/.env.example") + Read("docs/DOCKER.md") + Read("src/Waffle.Server/Dockerfile");
            Same(new List<string> { "v" + version }, All(tags, "\\b(v\\d+\\.\\d+\\.\\d+)\\b").Where(t => !Regex.IsMatch(tags, "prometheus:" + Regex.Escape(t))), "image tags");
            return Task.CompletedTask;
        }

        private static Task Scripts(CancellationToken ct)
        {
            List<string> files = Directory.GetFiles(Root(), "*.*").Concat(new string[] { "docker", "scripts" }.SelectMany(f => Directory.GetFiles(Path.Combine(Root(), f), "*.*", SearchOption.AllDirectories)))
                .Append(Path.Combine(Root(), "src", "Waffle.Server", "docker-entrypoint.sh")).ToList();
            int count = 0;
            foreach (string file in files)
            {
                string name = Path.GetRelativePath(Root(), file);
                string text = File.ReadAllText(file);
                int lines = text.Count(c => c == '\n');
                int windows = Regex.Matches(text, "\r\n").Count;
                switch (Path.GetExtension(file))
                {
                    case ".sh":
                        CoreAssert.True(!text.Contains('\r', StringComparison.Ordinal) && text.StartsWith('#'), name + " must have LF line endings");
                        // The files in "common" are read by others, not run.
                        if (!OperatingSystem.IsWindows() && text.StartsWith("#!", StringComparison.Ordinal) && !name.Contains("common", StringComparison.Ordinal) && !name.Contains("entrypoint", StringComparison.Ordinal)) CoreAssert.True((File.GetUnixFileMode(file) & UnixFileMode.UserExecute) != 0, name + " cannot be run");
                        break;
                    case ".bat":
                    case ".ps1":
                        CoreAssert.True(lines > 0 && lines == windows, name + " must have CRLF line endings");
                        CoreAssert.True(text.All(Char.IsAscii), name + " must be plain ASCII, because Windows PowerShell and cmd read other characters differently");
                        break;
                    default: continue;
                }
                count++;
            }
            CoreAssert.True(count >= 25, "scripts found: " + count);
            foreach (string script in files.Where(f => Path.GetExtension(f) == ".bat" && !f.Contains(Path.Combine("scripts", "windows"), StringComparison.Ordinal))) CoreAssert.True(File.Exists(Path.ChangeExtension(script, ".sh")), script + " has no .sh file");
            foreach (string name in new string[] { "build-all", "build-server", "build-dashboard", "docker/start", "docker/update", "docker/factory/reset" }) CoreAssert.True(File.Exists(Path.Combine(Root(), name + ".sh")), name + ".sh is missing");
            foreach (string script in files.Where(f => Path.GetDirectoryName(f) == Path.GetFullPath(Root()) && Path.GetExtension(f) == ".sh").Concat(Directory.GetFiles(Path.Combine(Root(), "docker"), "*.sh", SearchOption.AllDirectories)).Where(f => !f.Contains("common", StringComparison.Ordinal))) CoreAssert.True(File.Exists(Path.ChangeExtension(script, ".bat")), script + " has no .bat file");
            return Task.CompletedTask;
        }

        private static Task Workflow(CancellationToken ct)
        {
            string text = Read(".github/workflows/tests.yaml");
            string postgres = One(text, "^(  postgres:\\n(?:(?:    .*)?\\n)+)", "job postgres");
            CoreAssert.True(postgres.Contains("      " + TestHost.RequirePostgresVariable + ": \"1\"\n", StringComparison.Ordinal) && postgres.Contains("      WAFFLE_TEST_POSTGRES: Host=", StringComparison.Ordinal), "the job must require PostgreSQL");
            foreach (string command in new string[]
            {
                "dotnet build src/Waffle.sln", "--project src/Test.Automated -f ${{ matrix.framework }} -- --shard ${{ matrix.part }}/2", "dotnet publish src/Test.Aot", "scripts/test-consumer.sh", "scripts/test-packages.sh", "scripts/test-docker-scripts.sh",
                "scripts/validate-packs.sh --docker", "npm run check", "npm run contract:check", "npm run build", "npm run test:e2e", "scripts/test-postman.sh", "file: src/Waffle.Server/Dockerfile", "context: dashboard", "actionlint"
            }) CoreAssert.True(text.Contains(command, StringComparison.Ordinal), "CI does not run: " + command);
            // Every part of every framework, and a failed one does not stop the others.
            string full = One(text, "^(  test:\\n(?:(?:    .*)?\\n)+)", "job test");
            foreach (string job in new string[] { full, postgres }) CoreAssert.True(job.Contains("        part: [1, 2]\n", StringComparison.Ordinal) && job.Contains("      fail-fast: false\n", StringComparison.Ordinal) && job.Contains("--shard ${{ matrix.part }}/2 ", StringComparison.Ordinal), "both parts must run");
            CoreAssert.True(full.Contains("        framework: [net8.0, net10.0]\n", StringComparison.Ordinal) && full.Contains("        os: [ubuntu-latest, windows-latest, macos-latest]\n", StringComparison.Ordinal), "every system and framework must run");
            CoreAssert.True(postgres.Contains("--project src/Test.Automated -f net10.0 ", StringComparison.Ordinal), "the suites of the server need net10.0");
            CoreAssert.True(!text.Contains("continue-on-error", StringComparison.Ordinal), "a step may not hide its failure");
            string check = Read("dashboard/package.json");
            foreach (string part in new string[] { "npm run typecheck", "npm run lint", "npm run i18n:check", "npm test" }) CoreAssert.True(One(check, "\"check\": \"(.+)\"", "check").Contains(part, StringComparison.Ordinal), "npm run check lacks " + part);
            // Suites for PostgreSQL are found by the end of their id, and each has one for SQLite.
            List<string> ids = ServerSuites.All.Select(s => s.SuiteId).ToList();
            List<string> external = ids.Where(i => i.EndsWith(TestHost.PostgresSuffix, StringComparison.Ordinal)).Select(i => i.Substring(0, i.Length - TestHost.PostgresSuffix.Length)).ToList();
            CoreAssert.True(external.Count >= 14, "suites for PostgreSQL: " + external.Count);
            Same(ids.Where(i => i.EndsWith("Sqlite", StringComparison.Ordinal)).Select(i => i.Substring(0, i.Length - 6)).Where(i => external.Contains(i)), external, "suites for both databases");
            return Task.CompletedTask;
        }

        private static Task DashboardTests(CancellationToken ct)
        {
            string tests = Path.Combine(Root(), "dashboard", "tests");
            List<string> listed = All(Read("dashboard/playwright.config.ts"), "'([a-z0-9-]+\\.spec\\.ts)'");
            string real = Path.Combine(tests, "real") + Path.DirectorySeparatorChar;
            List<string> specs = Directory.GetFiles(tests, "*.spec.ts", SearchOption.AllDirectories).ToList();
            Same(specs.Where(f => !f.StartsWith(real, StringComparison.Ordinal)).Select(f => Path.GetFileName(f)), listed, "browser tests");
            CoreAssert.True(specs.Any(f => f.StartsWith(real, StringComparison.Ordinal)) && Read("dashboard/playwright.real.config.ts").Contains("testDir: 'tests/real'", StringComparison.Ordinal), "browser tests with the real server");
            string workflow = Read(".github/workflows/tests.yaml");
            foreach (string script in new string[] { "npm run check", "npm run test:e2e", "npm run test:real" }) CoreAssert.True(workflow.Contains("run: " + script + "\n", StringComparison.Ordinal), "CI runs " + script);
            CoreAssert.True(Read("dashboard/vitest.config.ts").Contains("include: ['tests/unit/**/*.test.{ts,tsx}']", StringComparison.Ordinal), "pattern of the unit tests");
            string units = Path.Combine(tests, "unit") + Path.DirectorySeparatorChar;
            Same(new List<string>(), Directory.GetFiles(tests, "*.test.*", SearchOption.AllDirectories).Where(f => !f.StartsWith(units, StringComparison.Ordinal)), "unit tests outside tests/unit");
            return Task.CompletedTask;
        }
    }
}

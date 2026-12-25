namespace Waffle.Runner.Policy
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Subjects;

    /// <summary>
    /// Applies one version of the policy to requests of the server. Everything the server cannot choose (paths, arguments,
    /// variables) comes from the policy. Thread safe while the policy is not changed.
    /// </summary>
    public class RunnerPolicyChecker
    {
        // With these the server could address another site behind an allowed host, or change where a request ends.
        private static readonly HashSet<string> _Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Host", "Connection", "Content-Length", "Transfer-Encoding", "TE", "Trailer", "Upgrade", "Keep-Alive", "Expect"
        };

        private readonly RunnerPolicy _Policy;
        private readonly RunnerEnvironment _Environment;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="policy">Policy. Not null.</param>
        /// <param name="environment">Key lookup. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public RunnerPolicyChecker(RunnerPolicy policy, RunnerEnvironment environment)
        {
            _Policy = RunnerGuard.NotNull(policy, nameof(policy));
            _Environment = RunnerGuard.NotNull(environment, nameof(environment));
        }

        /// <summary>
        /// What the runner can do: the abilities of the executor, less what the policy denies.
        /// </summary>
        /// <param name="executor">Abilities of the executor. Not null.</param>
        /// <returns>Capability flags.</returns>
        /// <exception cref="ArgumentNullException">Executor is null.</exception>
        public List<string> Capabilities(IEnumerable<string> executor)
        {
            executor = RunnerGuard.NoNulls(executor, nameof(executor));
            return executor.Where(c => c switch
            {
                RunnerCapabilities.Api => _Policy.Endpoints.Count > 0,
                RunnerCapabilities.Judge => _Policy.Endpoints.Count > 0,
                RunnerCapabilities.Harness => _Policy.Harnesses.Count > 0,
                RunnerCapabilities.Command => _Policy.Commands.Count > 0,
                RunnerCapabilities.Packs => _Policy.Packs.Count > 0,
                _ => true
            }).ToList();
        }

        /// <summary>
        /// The limits for an offer: what the server asks for, lowered to what the owner allows.
        /// </summary>
        /// <param name="offer">Offer. Not null.</param>
        /// <returns>Limits.</returns>
        /// <exception cref="ArgumentNullException">Offer is null.</exception>
        public RunnerRunLimits Limits(RunnerRunOffer offer)
        {
            ArgumentNullException.ThrowIfNull(offer);
            return new RunnerRunLimits
            {
                Concurrency = Math.Min(Wanted(offer), _Policy.MaxConcurrency),
                MaxRunMinutes = _Policy.MaxRunMinutes,
                TelemetryLevel = (RunnerTelemetryLevelEnum)Math.Min((int)offer.TelemetryLevel, (int)_Policy.MaxTelemetryLevel)
            };
        }

        /// <summary>
        /// Check everything an offer asks for, except whether the approved packs still have the approved content.
        /// </summary>
        /// <param name="offer">Offer. Not null.</param>
        /// <param name="executor">Abilities of the executor. Not null.</param>
        /// <returns>Decision.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public RunnerDecision CheckOffer(RunnerRunOffer offer, IReadOnlyCollection<string> executor)
        {
            ArgumentNullException.ThrowIfNull(offer);
            RunnerGuard.NoNulls(executor, nameof(executor));
            RunnerDecision subject = Resolve(offer.Subject).Decision;
            if (!subject.Allowed) return subject;
            if (offer.Judge != null)
            {
                RunnerDecision judge = Resolve(offer.Judge.Subject).Decision;
                if (!judge.Allowed) return judge;
            }
            foreach (RunnerPackRef pack in offer.Packs) if (_Policy.FindPack(pack.Sha256) == null) return NotApproved(pack);
            string access = offer.Subject.Access == RunnerAccessEnum.Api ? RunnerCapabilities.Api : offer.Subject.Access == RunnerAccessEnum.Harness ? RunnerCapabilities.Harness : RunnerCapabilities.Command;
            List<string> needed = new List<string> { access };
            if (offer.Judge != null) needed.Add(RunnerCapabilities.Judge);
            if (offer.Packs.Count > 0) needed.Add(RunnerCapabilities.Packs);
            if (offer.Profile != null) needed.Add(RunnerCapabilities.Profiles);
            if (offer.Settings.Suites.Count > 0) needed.Add(RunnerCapabilities.Suites);
            string? missing = needed.FirstOrDefault(n => !executor.Contains(n, StringComparer.Ordinal));
            if (missing != null) return RunnerDecision.Refuse(RunnerErrorCodes.Unsupported, "This runner does not support '" + missing + "'.");
            if (offer.Packs.Count > 0 && offer.Subject.Access == RunnerAccessEnum.Api)
                return RunnerDecision.Refuse(RunnerErrorCodes.Unsupported, "Task packs need a harness or a command that works on files. An API endpoint cannot run them.");
            if (offer.Packs.Select(p => p.Sha256).Distinct(StringComparer.Ordinal).Count() != offer.Packs.Count)
                return RunnerDecision.Refuse(RunnerErrorCodes.InvalidConfiguration, "The offer names a pack more than once.");
            try
            {
                RunnerProfileReader.Read(offer);
                RunnerRequestMapper.ToRequest(offer.Settings);
            }
            catch (Exception ex) when (ex is WaffleConfigurationException || ex is ArgumentException)
            {
                return RunnerDecision.Refuse(RunnerErrorCodes.InvalidConfiguration, ex.Message);
            }
            return RunnerDecision.Allow;
        }

        /// <summary>
        /// Check a pack: it must be approved, and the folder must still have the approved content.
        /// </summary>
        /// <param name="pack">Pack. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Decision.</returns>
        /// <exception cref="ArgumentNullException">Pack is null.</exception>
        public async Task<RunnerDecision> CheckPackAsync(RunnerPackRef pack, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(pack);
            RunnerPackRule? rule = _Policy.FindPack(pack.Sha256);
            if (rule == null) return NotApproved(pack);
            try
            {
                await RunnerPackFiles.LoadApprovedAsync(rule, token).ConfigureAwait(false);
            }
            catch (WaffleConfigurationException ex)
            {
                return RunnerDecision.Refuse(RunnerErrorCodes.PackChanged, ex.Message, "waffle runner allow pack <folder>");
            }
            return RunnerDecision.Allow;
        }

        /// <summary>
        /// Check everything an offer asks for, including the content of the packs on disk.
        /// </summary>
        /// <param name="offer">Offer. Not null.</param>
        /// <param name="executor">Abilities of the executor. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Decision.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public async Task<RunnerDecision> CheckOfferAsync(RunnerRunOffer offer, IReadOnlyCollection<string> executor, CancellationToken token)
        {
            RunnerGuard.NoNulls(executor, nameof(executor));
            RunnerDecision ret = CheckOffer(offer, executor);
            foreach (RunnerPackRef pack in offer.Packs)
            {
                if (!ret.Allowed) return ret;
                ret = await CheckPackAsync(pack, token).ConfigureAwait(false);
            }
            return ret;
        }

        /// <summary>
        /// Check a subject and build its specification from the policy.
        /// </summary>
        /// <param name="subject">Subject of the server. Not null.</param>
        /// <returns>Decision and specification.</returns>
        /// <exception cref="ArgumentNullException">Subject is null.</exception>
        public RunnerResolvedSubject Resolve(RunnerSubject subject)
        {
            ArgumentNullException.ThrowIfNull(subject);
            switch (subject.Access)
            {
                case RunnerAccessEnum.Harness: return Harness(subject);
                case RunnerAccessEnum.Command: return Command(subject);
                default: return Api(subject);
            }
        }

        private static RunnerDecision NotApproved(RunnerPackRef pack)
        {
            return RunnerDecision.Refuse(RunnerErrorCodes.PackNotAllowed, "Pack '" + pack.Name + "' with this content is not approved on this runner.", "waffle runner allow pack <folder>");
        }

        private static int Wanted(RunnerRunOffer offer)
        {
            if (offer.Settings.Concurrency != null) return offer.Settings.Concurrency.Value;
            RunProfile? profile = null;
            try
            {
                profile = RunnerProfileReader.Read(offer);
            }
            catch (WaffleConfigurationException)
            {
                // The offer is refused for it.
            }
            int wanted = RunnerProfileReader.Concurrency(profile, RunStepEnum.Behavior) ?? 4;
            return offer.Packs.Count < 1 ? wanted : Math.Max(wanted, RunnerProfileReader.Concurrency(profile, RunStepEnum.Packs) ?? 4);
        }

        private static RunnerResolvedSubject Refused(string code, string reason, string? remedy)
        {
            return new RunnerResolvedSubject(RunnerDecision.Refuse(code, reason, remedy), null);
        }

        private static string Argument(string value, string placeholder)
        {
            // The text came from the server and may be pasted into a shell, so only harmless characters are repeated.
            return value.All(c => Char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_' || c == '.' || c == ':') && !value.StartsWith('-') ? value : placeholder;
        }

        private RunnerResolvedSubject Harness(RunnerSubject subject)
        {
            string name = subject.Harness ?? "";
            RunnerHarnessRule? rule = _Policy.FindHarness(name);
            if (rule == null) return Refused(RunnerErrorCodes.HarnessNotAllowed, "Harness '" + name + "' is not allowed on this runner.", "waffle runner allow harness " + Argument(name, "<name>"));
            string model = subject.Model ?? "";
            if (model.StartsWith('-')) return Refused(RunnerErrorCodes.InvalidConfiguration, "A model name must not start with a dash.", null);
            foreach (string pair in rule.Environment)
            {
                string variable = pair.Substring(pair.IndexOf('=') + 1).Trim();
                RunnerDecision value = HasValue(variable, "The variable " + variable + " for harness '" + rule.Name + "' has no value on this runner.");
                if (!value.Allowed) return new RunnerResolvedSubject(value, null);
            }
            return new RunnerResolvedSubject(RunnerDecision.Allow, new SubjectSpec
            {
                Access = "harness",
                Harness = rule.Name,
                HarnessPath = rule.ExecutablePath,
                HarnessArgs = new List<string>(rule.Arguments),
                HarnessConfigDir = rule.ConfigDirectory,
                HarnessEnv = new List<string>(rule.Environment),
                HarnessCleanEnv = rule.CleanEnvironment,
                Model = model,
                TimeoutSeconds = subject.TimeoutSeconds,
                EpisodeTimeoutSeconds = subject.EpisodeTimeoutSeconds
            });
        }

        private RunnerResolvedSubject Command(RunnerSubject subject)
        {
            string name = subject.Command ?? "";
            RunnerCommandRule? rule = _Policy.FindCommand(name);
            if (rule == null) return Refused(RunnerErrorCodes.CommandNotAllowed, "No command '" + name + "' is defined on this runner.", "waffle runner allow command " + Argument(name, "<name>") + " --command <file>");
            return new RunnerResolvedSubject(RunnerDecision.Allow, new SubjectSpec
            {
                Access = "command",
                Command = rule.Executable,
                CommandArgs = new List<string>(rule.Arguments),
                CommandInput = rule.Input,
                CommandOutput = rule.Output,
                CommandOutputPath = rule.OutputPath,
                Model = rule.Name,
                TimeoutSeconds = subject.TimeoutSeconds
            });
        }

        private RunnerResolvedSubject Api(RunnerSubject subject)
        {
            SubjectSpec spec = new SubjectSpec
            {
                Access = "api",
                Provider = subject.Provider,
                Endpoint = subject.Endpoint,
                Model = subject.Model ?? "",
                Auth = subject.Auth,
                AuthHeader = subject.AuthHeader,
                TimeoutSeconds = subject.TimeoutSeconds,
                EnableTools = subject.EnableTools
            };
            Uri endpoint;
            try
            {
                // The subject knows the provider's default address.
                using (ISubject probe = SubjectFactory.Create(new SubjectSpec { Provider = spec.Provider, Endpoint = spec.Endpoint, Model = "x", Auth = "none" }, n => null, null).Subject!)
                    endpoint = new Uri(probe.Info.Endpoint!, UriKind.Absolute);
            }
            catch (Exception ex) when (ex is WaffleConfigurationException || ex is UriFormatException || ex is ArgumentNullException)
            {
                return Refused(RunnerErrorCodes.InvalidConfiguration, "The endpoint is not an absolute http or https URL.", null);
            }
            // The subject removes credentials from the address it reports, so look at the address the server sent.
            Uri? sent;
            bool credentials = Uri.TryCreate(subject.Endpoint, UriKind.Absolute, out sent) && sent.UserInfo.Length > 0;
            if (credentials || endpoint.UserInfo.Length > 0) return Refused(RunnerErrorCodes.InvalidConfiguration, "The endpoint must not contain a user name or password.", null);
            string host = endpoint.Host + (endpoint.IsDefaultPort ? "" : ":" + endpoint.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (!RunnerHostPattern.Matches(endpoint, _Policy.Endpoints))
                return Refused(RunnerErrorCodes.EndpointNotAllowed, "The endpoint host " + host + " is not allowed on this runner.", "waffle runner allow endpoint " + host);
            IPAddress? address;
            if (IPAddress.TryParse(endpoint.Host.Trim('[', ']'), out address) && RunnerHttpTransport.IsBlocked(address))
                return Refused(RunnerErrorCodes.EndpointNotAllowed, "Link-local and metadata addresses are never allowed.", null);

            if (subject.ApiKeyRef != null)
            {
                string variable = subject.ApiKeyRef.Substring(4);
                RunnerDecision key = Key(variable, endpoint, host);
                if (!key.Allowed) return new RunnerResolvedSubject(key, null);
                spec.ApiKeyEnv = variable;
            }
            else if (subject.ApiKey != null)
            {
                spec.ApiKey = subject.ApiKey;
            }
            foreach (string name in subject.Headers.Select(h => h.Name).Append(subject.AuthHeader ?? "x"))
            {
                if (_Reserved.Contains(name) || name.StartsWith("Proxy-", StringComparison.OrdinalIgnoreCase))
                    return Refused(RunnerErrorCodes.InvalidConfiguration, "The header " + name + " belongs to the connection and cannot be set.", null);
            }
            foreach (RunnerHeader h in subject.Headers)
            {
                if (h.ValueRef != null)
                {
                    string variable = h.ValueRef.Substring(4);
                    RunnerDecision key = Key(variable, endpoint, host);
                    if (!key.Allowed) return new RunnerResolvedSubject(key, null);
                    spec.HeaderEnv.Add(h.Name + "=" + variable);
                }
                else
                {
                    spec.Headers.Add(h.Name + ": " + h.Value);
                }
            }
            return new RunnerResolvedSubject(RunnerDecision.Allow, spec);
        }

        private RunnerDecision Key(string variable, Uri endpoint, string host)
        {
            RunnerKeyRule? rule = _Policy.FindKey(variable);
            if (rule == null || !RunnerHostPattern.Matches(endpoint, rule.Hosts))
                return RunnerDecision.Refuse(RunnerErrorCodes.KeyNotAllowed, "The key " + variable + " may not be sent to " + host + ".", "waffle runner allow key " + variable + " --host " + host);
            string withPort = endpoint.Host + ":" + endpoint.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (endpoint.Scheme != Uri.UriSchemeHttps && !endpoint.IsLoopback && (endpoint.Port == 443 || !rule.Hosts.Contains(withPort, StringComparer.OrdinalIgnoreCase)))
                return RunnerDecision.Refuse(RunnerErrorCodes.KeyNotAllowed, "The key " + variable + " would cross the network unencrypted to " + withPort + ". Use https, or allow this host with its port.", "waffle runner allow key " + variable + " --host " + withPort);
            return HasValue(variable, "The key " + variable + " has no value on this runner. Set it in the environment or in keys.env.");
        }

        private RunnerDecision HasValue(string variable, string missing)
        {
            try
            {
                return String.IsNullOrEmpty(_Environment.Get(variable)) ? RunnerDecision.Refuse(RunnerErrorCodes.KeyMissing, missing) : RunnerDecision.Allow;
            }
            catch (WaffleConfigurationException ex)
            {
                return RunnerDecision.Refuse(RunnerErrorCodes.KeyMissing, ex.Message);
            }
        }
    }
}

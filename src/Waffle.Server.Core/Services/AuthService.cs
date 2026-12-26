namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Sign-in, sessions and the check of every request.
    /// </summary>
    public sealed class AuthService
    {
        /// <summary>
        /// Address of the administrator of a new server.
        /// </summary>
        public const string DefaultEmail = "admin@waffle";

        /// <summary>
        /// Password of the administrator of a new server.
        /// </summary>
        public const string DefaultPassword = "password";

        private readonly object _DefaultLock = new object();
        private string? _CheckedHash = null;
        private bool _CheckedResult = false;
        private readonly IDatabase _Database;
        private readonly SecuritySettings _Settings;
        private readonly LoginLimiter _Limiter;
        private readonly AuditService _Audit;
        private readonly Lazy<string> _DummyHash;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="settings">Settings.</param>
        /// <param name="limiter">Attempt limits.</param>
        /// <param name="audit">Audit log.</param>
        public AuthService(IDatabase database, SecuritySettings settings, LoginLimiter limiter, AuditService audit)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Settings = Require.NotNull(settings, nameof(settings));
            _Limiter = Require.NotNull(limiter, nameof(limiter));
            _Audit = Require.NotNull(audit, nameof(audit));
            _DummyHash = new Lazy<string>(() => PasswordHasher.Hash("no such user", settings.PasswordIterations));
        }

        /// <summary>
        /// Create the default tenant and administrator when the server has no users. A later start changes nothing, so a
        /// changed password stays.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the records were created.</returns>
        public async Task<bool> SeedAsync(CancellationToken token = default)
        {
            if (await _Database.Users.CountAsync(TenantScope.All, new UserFilter(), token).ConfigureAwait(false) > 0) return false;
            Tenant tenant = (await _Database.Tenants.EnumerateAsync(TenantScope.All, new TenantFilter { Search = "default" }, false, token).ConfigureAwait(false)).Objects.FirstOrDefault(t => t.Name == "default")
                ?? await _Database.Tenants.CreateAsync(new Tenant { Name = "default", Protected = true }, token).ConfigureAwait(false);
            await _Database.Users.CreateAsync(new User
            {
                TenantId = tenant.Id,
                Email = DefaultEmail,
                Role = RoleEnum.SystemAdministrator,
                Protected = true,
                PasswordHash = PasswordHasher.Hash(DefaultPassword, _Settings.PasswordIterations)
            }, token).ConfigureAwait(false);
            return true;
        }

        /// <summary>
        /// What the sign-in page may show. The answer says only whether the address and password of a new server still work, which
        /// anybody can find out by trying them.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Options.</returns>
        public async Task<SignInOptions> OptionsAsync(CancellationToken token = default)
        {
            foreach (User user in await _Database.Users.ReadByEmailAsync(DefaultEmail, token).ConfigureAwait(false))
            {
                if (!user.Active || !HasDefaultPassword(user.PasswordHash)) continue;
                Tenant? tenant = await _Database.Tenants.ReadAsync(TenantScope.All, user.TenantId, token).ConfigureAwait(false);
                if (tenant != null && tenant.Active) return new SignInOptions { DefaultSignIn = true };
            }
            return new SignInOptions();
        }

        /// <summary>
        /// Sign in.
        /// </summary>
        /// <param name="request">Email address and password.</param>
        /// <param name="info">Where the call came from.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Session with its token.</returns>
        public async Task<LoginResponse> LoginAsync(LoginRequest request, RequestInfo info, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(info, nameof(info));
            string email = Input.Text(request.Email, "email", true)!.ToLowerInvariant();
            string password = String.IsNullOrEmpty(request.Password) ? throw ServerException.Invalid("password", "required", "The password is required.") : request.Password;
            await LimitAsync(email, info, token).ConfigureAwait(false);

            List<User> users = await _Database.Users.ReadByEmailAsync(email, token).ConfigureAwait(false);
            if (!String.IsNullOrEmpty(request.TenantId)) users = users.Where(u => u.TenantId == request.TenantId).ToList();
            List<User> matches = users.Where(u => PasswordHasher.Verify(password, u.PasswordHash)).ToList();
            // Checking a password takes as long for an unknown address as for a known one.
            if (users.Count < 1) PasswordHasher.Verify(password, _DummyHash.Value);

            List<Tenant> tenants = new List<Tenant>();
            foreach (User match in matches.Where(u => u.Active).ToList())
            {
                Tenant? tenant = await _Database.Tenants.ReadAsync(TenantScope.All, match.TenantId, token).ConfigureAwait(false);
                if (tenant != null && tenant.Active) tenants.Add(tenant);
            }
            if (tenants.Count < 1)
            {
                _Limiter.Fail(email);
                await _Audit.RecordAsync(info, "loginFailed", "failure", email, users.Count < 1 ? "unknown address" : matches.Count < 1 ? "wrong password" : "not active", users.FirstOrDefault()?.TenantId, users.FirstOrDefault()?.Id, token: token).ConfigureAwait(false);
                throw new ServerException(ErrorCodes.InvalidCredentials, "The email address or password is wrong.");
            }
            if (tenants.Count > 1) throw new ServerException(ErrorCodes.TenantRequired, "This address belongs to several tenants. Send the tenant id.").With("tenantIds", String.Join(",", tenants.Select(t => t.Id)));

            _Limiter.Succeed(email);
            User user = matches.First(u => u.TenantId == tenants[0].Id);
            string secret = Tokens.New(Tokens.SessionPrefix);
            Session session = await _Database.Sessions.CreateAsync(new Session
            {
                TenantId = user.TenantId,
                UserId = user.Id,
                TokenHash = Tokens.Hash(secret),
                SourceIp = info.SourceIp,
                UserAgent = info.UserAgent,
                ExpiresUtc = Require.Now().AddHours(_Settings.SessionHours)
            }, token).ConfigureAwait(false);
            user.LastLoginUtc = Require.Now();
            await _Database.Users.UpdateAsync(user, token).ConfigureAwait(false);
            await _Audit.RecordAsync(info, "loginSucceeded", "success", email, null, user.TenantId, user.Id, token: token).ConfigureAwait(false);
            return new LoginResponse { Token = secret, ExpiresUtc = session.ExpiresUtc, User = user, Tenant = tenants[0] };
        }

        /// <summary>
        /// Find the caller of a request.
        /// </summary>
        /// <param name="header">Reads a request header. Names ignore case.</param>
        /// <param name="info">Where the call came from.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Caller, or null when the credentials are missing or not valid.</returns>
        public async Task<Caller?> AuthenticateAsync(Func<string, string?> header, RequestInfo info, CancellationToken token = default)
        {
            Require.NotNull(info, nameof(info));
            Require.NotNull(header, nameof(header));
            string? accessKey = header("x-access-key");
            string? secretKey = header("x-secret-key");
            string? sessionToken = header("x-token");
            string? authorization = header("authorization");
            if (authorization != null && authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                string bearer = authorization.Substring(7).Trim();
                int at = bearer.IndexOf(':', StringComparison.Ordinal);
                if (at < 0) sessionToken = bearer;
                else
                {
                    accessKey = bearer.Substring(0, at);
                    secretKey = bearer.Substring(at + 1);
                }
            }
            if (!String.IsNullOrEmpty(accessKey)) return await ByCredentialAsync(accessKey, secretKey ?? "", info, token).ConfigureAwait(false);
            return String.IsNullOrEmpty(sessionToken) ? null : await BySessionAsync(sessionToken, info, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Check that a caller is still allowed in, for connections that stay open.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The caller with its current role, or null.</returns>
        public async Task<Caller?> RecheckAsync(Caller caller, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            if (caller.Session != null)
            {
                Session? session = await _Database.Sessions.ReadAsync(TenantScope.All, caller.Session.Id, token).ConfigureAwait(false);
                return session == null ? null : await SessionCallerAsync(session, caller.Request, token).ConfigureAwait(false);
            }
            Credential? credential = await _Database.Credentials.ReadAsync(TenantScope.All, caller.Credential!.Id, token).ConfigureAwait(false);
            return credential == null ? null : await CredentialCallerAsync(credential, caller.Request, token).ConfigureAwait(false);
        }

        /// <summary>
        /// End the session of the caller.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task LogoutAsync(Caller caller, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Session session = NeedSession(caller);
            session.RevokedUtc = Require.Now();
            session.RevocationReason = "signed out";
            await _Database.Sessions.UpdateAsync(session, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "loggedOut", "session", session.Id, token: token).ConfigureAwait(false);
        }

        /// <summary>
        /// Change the password of the caller and end their other sessions.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Passwords.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task ChangePasswordAsync(Caller caller, PasswordChangeRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            Session session = NeedSession(caller);
            if (String.IsNullOrEmpty(request.CurrentPassword)) throw ServerException.Invalid("currentPassword", "required", "The current password is required.");
            string next = Input.Password(request.NewPassword, "newPassword");
            await LimitAsync(caller.User.Email, caller.Request, token).ConfigureAwait(false);
            User user = await _Database.Users.ReadAsync(TenantScope.All, caller.User.Id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("user", caller.User.Id);
            if (!PasswordHasher.Verify(request.CurrentPassword, user.PasswordHash))
            {
                _Limiter.Fail(user.Email);
                await _Audit.RecordAsync(caller, "passwordChanged", "user", user.Id, user.Email, "wrong current password", "failure", token: token).ConfigureAwait(false);
                throw new ServerException(ErrorCodes.InvalidCredentials, "The current password is wrong.", 400).Field("currentPassword", "incorrect", "The current password is wrong.");
            }
            _Limiter.Succeed(user.Email);
            user.PasswordHash = PasswordHasher.Hash(next, _Settings.PasswordIterations);
            user.UpdatedUtc = Require.Now();
            await _Database.Users.UpdateAsync(user, token).ConfigureAwait(false);
            await _Database.Sessions.RevokeForUserAsync(user.Id, session.Id, "password changed", token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "passwordChanged", "user", user.Id, user.Email, token: token).ConfigureAwait(false);
        }

        /// <summary>
        /// Describe the caller.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <returns>Identity.</returns>
        public static IdentityResponse Describe(Caller caller)
        {
            Require.NotNull(caller, nameof(caller));
            return new IdentityResponse
            {
                User = caller.User,
                Tenant = caller.Tenant,
                Role = caller.Role,
                CredentialId = caller.Credential?.Id,
                SessionId = caller.Session?.Id,
                ExpiresUtc = caller.Session?.ExpiresUtc ?? caller.Credential?.ExpiresUtc,
                CanReadContent = caller.CanReadContent
            };
        }

        private bool HasDefaultPassword(string hash)
        {
            // Checking a password is slow on purpose, and everybody may ask. So a hash is checked once.
            lock (_DefaultLock)
            {
                if (_CheckedHash == hash) return _CheckedResult;
                _CheckedResult = PasswordHasher.Verify(DefaultPassword, hash);
                _CheckedHash = hash;
                return _CheckedResult;
            }
        }

        private static Session NeedSession(Caller caller)
        {
            Require.NotNull(caller, nameof(caller));
            return caller.Session ?? throw new ServerException(ErrorCodes.ValidationFailed, "This needs a sign-in session, not a credential.");
        }

        private async Task LimitAsync(string email, RequestInfo info, CancellationToken token)
        {
            int? wait = _Limiter.Begin(email, info.SourceIp ?? "");
            if (wait == null) return;
            await _Audit.RecordAsync(info, "loginLimited", "denied", email, "too many attempts", token: token).ConfigureAwait(false);
            throw new ServerException(ErrorCodes.TooManyAttempts, "Too many attempts. Try again later.", null, wait).With("retryAfterSeconds", wait.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private async Task<Caller?> BySessionAsync(string secret, RequestInfo info, CancellationToken token)
        {
            Session? session = await _Database.Sessions.ReadByTokenHashAsync(Tokens.Hash(secret), token).ConfigureAwait(false);
            if (session == null) return null;
            Caller? ret = await SessionCallerAsync(session, info, token).ConfigureAwait(false);
            if (ret != null && Stale(session.LastUsedUtc)) await _Database.Sessions.TouchAsync(session.Id, Require.Now(), token).ConfigureAwait(false);
            return ret;
        }

        private async Task<Caller?> SessionCallerAsync(Session session, RequestInfo info, CancellationToken token)
        {
            if (session.RevokedUtc != null || session.ExpiresUtc <= Require.Now()) return null;
            User? user = await _Database.Users.ReadAsync(TenantScope.All, session.UserId, token).ConfigureAwait(false);
            Tenant? tenant = user == null ? null : await _Database.Tenants.ReadAsync(TenantScope.All, user.TenantId, token).ConfigureAwait(false);
            if (user == null || tenant == null || !user.Active || !tenant.Active) return null;
            return new Caller(user, tenant, user.Role, session, null, info);
        }

        private async Task<Caller?> ByCredentialAsync(string accessKey, string secretKey, RequestInfo info, CancellationToken token)
        {
            Credential? credential = await _Database.Credentials.ReadByAccessKeyAsync(accessKey, token).ConfigureAwait(false);
            if (credential == null || !Tokens.Same(Tokens.Hash(secretKey), credential.SecretHash)) return null;
            Caller? ret = await CredentialCallerAsync(credential, info, token).ConfigureAwait(false);
            if (ret != null && Stale(credential.LastUsedUtc)) await _Database.Credentials.TouchAsync(credential.Id, Require.Now(), token).ConfigureAwait(false);
            return ret;
        }

        private async Task<Caller?> CredentialCallerAsync(Credential credential, RequestInfo info, CancellationToken token)
        {
            if (!credential.Active || (credential.ExpiresUtc != null && credential.ExpiresUtc <= Require.Now())) return null;
            User? user = await _Database.Users.ReadAsync(TenantScope.All, credential.UserId, token).ConfigureAwait(false);
            Tenant? tenant = user == null ? null : await _Database.Tenants.ReadAsync(TenantScope.All, user.TenantId, token).ConfigureAwait(false);
            if (user == null || tenant == null || !user.Active || !tenant.Active) return null;
            // The owner may have lost a role since the credential was made.
            RoleEnum role = (RoleEnum)Math.Max((int)credential.Role, (int)user.Role);
            return new Caller(user, tenant, role, null, credential, info);
        }

        private static bool Stale(DateTime? lastUsedUtc)
        {
            return lastUsedUtc == null || lastUsedUtc.Value < DateTime.UtcNow.AddMinutes(-1);
        }
    }
}

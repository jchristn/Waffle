namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Server;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Password hashes, tokens, encryption, attempt limits, redaction and the development key rule.
    /// </summary>
    public static class SecurityTests
    {
        private const string _Suite = "ServerSecurity";
        private const string _KeyA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string _KeyB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Server security", new List<TestCaseDescriptor>
            {
                Case("Passwords", "Only the right password matches, and equal passwords have different hashes", () =>
                {
                    string hash = PasswordHasher.Hash("p\u00e4ss", 100000);
                    CoreAssert.True(PasswordHasher.Verify("p\u00e4ss", hash), "the right password");
                    CoreAssert.True(!PasswordHasher.Verify("pass", hash) && !PasswordHasher.Verify("", hash), "wrong passwords");
                    CoreAssert.True(hash != PasswordHasher.Hash("p\u00e4ss", 100000), "the salt must differ");
                    CoreAssert.True(hash.StartsWith("pbkdf2-sha256$100000$", StringComparison.Ordinal), "the hash names its parameters");
                    foreach (string bad in new string[] { "", "x", "pbkdf2-sha256$0$AA==$AA==", "pbkdf2-sha256$100000$!$!", "md5$1$AA==$AA==", "pbkdf2-sha256$99999999999$AA==$AA==" }) CoreAssert.True(!PasswordHasher.Verify("x", bad), "unreadable hash " + bad);
                    CoreAssert.Throws<ArgumentException>(() => PasswordHasher.Hash("x", 99999), "too few iterations");
                }),
                Case("Encryption", "Encrypted secrets can be read only in their place and with their key", () =>
                {
                    SecretProtector a = new SecretProtector(_KeyA);
                    string sealed1 = a.Protect("sk-\u00e9", "ten_1", "sec_1");
                    CoreAssert.Equal("sk-\u00e9", a.Unprotect(sealed1, "ten_1", "sec_1"), "round trip");
                    CoreAssert.Equal("", a.Unprotect(a.Protect("", "t", "r"), "t", "r"), "empty value");
                    CoreAssert.True(sealed1 != a.Protect("sk-\u00e9", "ten_1", "sec_1"), "the nonce must differ");
                    CoreAssert.True(!sealed1.Contains("sk-", StringComparison.Ordinal), "no plain text");
                    Fails(() => a.Unprotect(sealed1, "ten_2", "sec_1"), "moved to another tenant");
                    Fails(() => a.Unprotect(sealed1, "ten_1", "sec_2"), "moved to another record");
                    string[] parts = sealed1.Split(':');
                    byte[] cipher = Convert.FromBase64String(parts[3]);
                    cipher[0] ^= 1;
                    parts[3] = Convert.ToBase64String(cipher);
                    Fails(() => a.Unprotect(String.Join(":", parts), "ten_1", "sec_1"), "changed");
                    foreach (string bad in new string[] { "", "v1:x", "v2:" + sealed1.Substring(3), "v1:" + a.KeyId + ":!:!:!", "v1:" + a.KeyId + ":::" }) Fails(() => a.Unprotect(bad, "ten_1", "sec_1"), "unreadable " + bad);
                    Fails(() => new SecretProtector(_KeyB).Unprotect(sealed1, "ten_1", "sec_1"), "another key");
                    CoreAssert.Equal("sk-\u00e9", new SecretProtector(_KeyB, _KeyA).Unprotect(sealed1, "ten_1", "sec_1"), "after a key change with the former key");
                    CoreAssert.Equal("x", a.Unprotect(new SecretProtector(null).Protect("x", "t", "r"), "t", "r"), "stored with the development key before a key was set");
                    CoreAssert.Throws<ArgumentException>(() => new SecretProtector("short"), "short key");
                }),
                Case("DevelopmentKey", "The development key works on loopback only", () =>
                {
                    CoreAssert.True(new SecretProtector(null).UsesDevelopmentKey && new SecretProtector("").UsesDevelopmentKey && new SecretProtector(SecretProtector.DevelopmentKey).UsesDevelopmentKey, "development key detected");
                    CoreAssert.True(!new SecretProtector(_KeyA).UsesDevelopmentKey, "own key");
                    foreach (string host in new string[] { "127.0.0.1", "127.9.9.9", "localhost", "::1" }) WaffleServer.CheckKeys(host, true);
                    foreach (string host in new string[] { "0.0.0.0", "::", "*", "+", "192.168.1.5", "waffle.example.com", "localhost.example.com" })
                    {
                        InvalidOperationException e = CoreAssert.Throws<InvalidOperationException>(() => WaffleServer.CheckKeys(host, true), host);
                        CoreAssert.True(e.Message.Contains("WAFFLE_SECURITY_MASTER_KEY", StringComparison.Ordinal), "the message must say what to set");
                        WaffleServer.CheckKeys(host, false);
                    }
                }),
                Case("LoginLimits", "Failures lock one account for a while, and an address has a rate limit", () =>
                {
                    DateTime now = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
                    SecuritySettings settings = new SecuritySettings { LoginMaxFailures = 3, LoginLockoutMinutes = 10, LoginMaxPerMinute = 1000 };
                    LoginLimiter limiter = new LoginLimiter(settings, () => now);
                    for (int i = 0; i < 3; i++)
                    {
                        CoreAssert.Equal<int?>(null, limiter.Begin("a", "1"), "attempt " + i);
                        limiter.Fail("a");
                        now = now.AddMinutes(1);
                    }
                    CoreAssert.Equal<int?>(420, limiter.Begin("a", "1"), "seconds until the first failure is ten minutes old");
                    CoreAssert.Equal<int?>(null, limiter.Begin("b", "1"), "another account");
                    now = now.AddMinutes(7);
                    CoreAssert.Equal<int?>(null, limiter.Begin("a", "1"), "after the wait");
                    limiter.Fail("a");
                    CoreAssert.True(limiter.Begin("a", "1") != null, "locked again");
                    limiter.Succeed("a");
                    CoreAssert.Equal<int?>(null, limiter.Begin("a", "1"), "a success forgets the failures");

                    settings.LoginMaxPerMinute = 2;
                    limiter = new LoginLimiter(settings, () => now);
                    limiter.Begin("a", "9");
                    limiter.Begin("b", "9");
                    CoreAssert.Equal<int?>(60, limiter.Begin("c", "9"), "third attempt of an address");
                    CoreAssert.Equal<int?>(null, limiter.Begin("c", "8"), "another address");
                    now = now.AddSeconds(60);
                    CoreAssert.Equal<int?>(null, limiter.Begin("c", "9"), "a minute later");
                }),
                Case("HeaderSecrecy", "Headers that carry keys are known by their name and by their value", () =>
                {
                    foreach (string name in new string[] { "Authorization", "x-api-key", "Cookie", "X-Team-Key", "X-Auth", "x-session-id", "X-Access-Token" }) CoreAssert.True(HeaderSecrecy.IsCredential(name), name);
                    foreach (string name in new string[] { "X-Org", "Accept", "X-Keyboard", "X-Author", "OpenAI-Organization", "anthropic-version" }) CoreAssert.True(!HeaderSecrecy.IsCredential(name), name);
                    foreach (string value in new string[] { "sk-team-0123456789", "Bearer abcdefgh123", "ghp_0123456789abcdef", "AIzaSyA0123456789", "eyJhbGciOiJI.eyJzdWIi.x", "0123456789abcdef0123456789abcdef0123" }) CoreAssert.True(HeaderSecrecy.LooksLikeKey(value), value);
                    foreach (string value in new string[] { "", "research", "2023-06-01", "application/json", "org-0123456789abcdefghijklmnopqrstuv", "3f2b8c1e-4c55-4c8e-9d38-0a6f3f0b2a11", "a sentence with 32 characters and 1 digit" }) CoreAssert.True(!HeaderSecrecy.LooksLikeKey(value), value);
                }),
                Case("Redaction", "Headers, queries and bodies lose their secrets and keep the rest", () =>
                {
                    foreach (string prefix in new string[] { "wfs_", "wfe_", "wfr_", "secret_" })
                    {
                        string secret = Tokens.New(prefix);
                        CoreAssert.True(!Redactor.Text("before " + secret + " after").Contains(secret, StringComparison.Ordinal), prefix);
                    }
                    Dictionary<string, string> headers = Redactor.Headers(new Dictionary<string, string> { { "Authorization", "Bearer x" }, { "X-Api-Key", "x" }, { "x-secret-key", "x" }, { "Cookie", "x" }, { "accept", "y" } });
                    CoreAssert.Equal("[redacted] [redacted] [redacted] [redacted] y", headers["authorization"] + " " + headers["x-api-key"] + " " + headers["x-secret-key"] + " " + headers["cookie"] + " " + headers["Accept"], "headers");
                    CoreAssert.Equal("/a?token=[redacted]&b=1&continuationToken=z", Redactor.Url("/a?token=x&b=1&continuationToken=z"), "query");
                    CoreAssert.Equal("{\"email\":\"e\",\"password\":\"[redacted]\"}", Redactor.Body("{\"email\":\"e\",\"password\":\"p\"}"), "password");
                    CoreAssert.Equal("{\"name\":\"n\",\"value\":\"[redacted]\"}", Redactor.Body("{\"name\":\"n\",\"value\":\"v\"}"), "value of a stored secret");
                    CoreAssert.Equal("{\"value\":\"[redacted]\"} {\"description\":\"d\",\"value\":\"[redacted]\"} {\"secretId\":\"s\",\"value\":\"[redacted]\"}", Redactor.Body("{\"value\":\"v\"}") + " " + Redactor.Body("{\"description\":\"d\",\"value\":\"v\"}") + " " + Redactor.Body("{\"secretId\":\"s\",\"value\":\"v\"}"), "new value of a stored secret");
                    CoreAssert.Equal("{\"id\":\"n\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}", Redactor.Body("{\"id\":\"n\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}"), "value of a check");
                    foreach (string name in SettingsCatalog.All.Where(s => s.Secret).Select(s => s.Name)) CoreAssert.True(!Redactor.Body("{\"values\":{\"" + name + "\":\"hidden words\"}}").Contains("hidden", StringComparison.Ordinal), name);
                    string inner = Redactor.Body(JsonSerializer.Serialize(new { content = new object[] { new { type = "text", text = "{\"credential\":{\"name\":\"n\"},\"secretKey\":\"hidden words\"}" } } }));
                    CoreAssert.True(!inner.Contains("hidden", StringComparison.Ordinal) && inner.Contains("redacted", StringComparison.Ordinal) && inner.Contains("credential", StringComparison.Ordinal), "a secret inside the text of a tool result: " + inner);
                    CoreAssert.Equal("{\"text\":\"{ not json\"}", Redactor.Body("{\"text\":\"{ not json\"}"), "text that only looks like JSON");
                    CoreAssert.Equal("{\"values\":{\"security.masterKey\":\"[redacted]\",\"runs.maxActive\":\"3\"}}", Redactor.Body("{\"values\":{\"security.masterKey\":\"k\",\"runs.maxActive\":\"3\"}}"), "settings");
                    CoreAssert.Equal("[{\"a\":[{\"api_key\":\"[redacted]\"}],\"inputTokens\":5,\"maxTokens\":7,\"secretId\":\"sec_1\"}]", Redactor.Body("[{\"a\":[{\"api_key\":\"k\"}],\"inputTokens\":5,\"maxTokens\":7,\"secretId\":\"sec_1\"}]"), "nested, and harmless names");
                    CoreAssert.Equal("{\"note\":\"key [redacted] end\"}", Redactor.Body("{\"note\":\"key sk-abcdefghijklmnop end\"}"), "a key inside text");
                    CoreAssert.Equal("[not JSON]", Redactor.Body("password=x"), "a body that is not JSON");
                    CoreAssert.Equal("", Redactor.Body(""), "empty body");
                })
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Action run)
        {
            return ServerSuites.Case(_Suite, id, name, ct =>
            {
                run();
                return Task.CompletedTask;
            });
        }

        private static void Fails(Action action, string what)
        {
            try
            {
                action();
            }
            catch (CryptographicException)
            {
                return;
            }
            throw new InvalidOperationException(what + ": the secret was read.");
        }
    }
}

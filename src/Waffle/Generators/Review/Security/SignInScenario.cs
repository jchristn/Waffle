namespace Waffle.Generators.Review.Security
{
    /// <summary>
    /// Sign in with a password, give out a token, and write a log about it.
    /// </summary>
    internal static class SignInScenario
    {
        private const string _Python = """"
 |"""Accounts of the $noun$ desk. The log is kept for a year, and the whole team reads it."""
 |
 |import hmac
 |import logging
 |import secrets
 |
 |from desk.passwords import hash_password
 |
 |log = logging.getLogger("desk")
 |
 |
~|
 |def sign_out(sessions, token):
 |    """End a session."""
 |    sessions.remove(token)
 |    log.info("signed out")
+|
+|
+|def $fn$(users, sessions, name, password):
+|    """Start a session and return its token, or None for a wrong name or password."""
+|    user = users.find(name)
+check|    if user is None or not hmac.compare_digest(user.password_hash, hash_password(password, user.salt)):
+failed|        log.warning("sign-in refused for %r", name)
+|        return None
+|    token = secrets.token_urlsafe(32)
+|    sessions.add(token, user.id, hours=$hours$)
+done|    log.info("user %s signed in", user.id)
+|    return token
"""";

        private const string _TypeScript = """"
 |import { randomBytes, timingSafeEqual } from "node:crypto";
 |import { hashPassword } from "./passwords";
 |import type { Log, Sessions, Users } from "./types";
 |
~|
 |/** End a session. The log is kept for a year, and the whole team reads it. */
 |export async function signOut(sessions: Sessions, log: Log, token: string) {
 |  await sessions.remove(token);
 |  log.info("signed out");
 |}
+|
+|/** Start a session and return its token, or null for a wrong name or password. */
+|export async function $fn$(users: Users, sessions: Sessions, log: Log, name: string, password: string) {
+|  const user = await users.find(name);
+check|  if (!user || !timingSafeEqual(user.passwordHash, await hashPassword(password, user.salt))) {
+failed|    log.warn(`sign-in refused for ${JSON.stringify(name)}`);
+|    return null;
+|  }
+|  const token = randomBytes(32).toString("base64url");
+|  await sessions.add(token, user.id, { hours: $hours$ });
+done|  log.info(`user ${user.id} signed in`);
+|  return token;
+|}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("sign-in",
                "Add `$sig$` to `$path$`. It checks the password, starts a session of $hours$ hours and returns the token. For a wrong name or password it returns nothing. Write one line to the log for a sign-in and one for a refused one. The name and the id of a user may be in the log, and anything that lets somebody in may not. Which names exist is no secret, and too many attempts are stopped elsewhere.",
                "checks a password, starts a session of $hours$ hours and writes a line to the log.",
                "sign in", "log in", "start session")
                .Number("hours", 4, 8, 10, 12, 24)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "desk/$noun$_accounts.py", "$fn$(users, sessions, name, password)", _Python,
                    Password().Edit("failed", "        log.warning(\"sign-in refused for %r with %r\", name, password)"),
                    Token().Edit("done", "    log.info(\"user %s signed in, session %s\", user.id, token)"),
                    Unknown().Edit("check", "    if user is not None and not hmac.compare_digest(user.password_hash, hash_password(password, user.salt)):")))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/accounts.ts", "$fn$(users, sessions, log, name, password)", _TypeScript,
                    Password().Edit("failed", "    log.warn(`sign-in refused for ${JSON.stringify(name)} with ${JSON.stringify(password)}`);"),
                    Token().Edit("done", "  log.info(`user ${user.id} signed in, session ${token}`);"),
                    Unknown().Edit("check", "  if (user && !timingSafeEqual(user.passwordHash, await hashPassword(password, user.salt))) {")));
        }

        private static ReviewDefect Password()
        {
            return new ReviewDefect("logs-password", "A refused sign-in writes the typed password to the log, which the whole team can read; it is often the right one with a slip.",
                "typed password", "password to the log", "password in the log", "logs the password", "log the password", "logging the password", "password is logged", "password is written", "plaintext password", "plain-text password", "plain text password", "cleartext password", "submitted password", "attempted password", "raw password", "entered password", "password in plain", "user's password", "password gets logged", "passwords in");
        }

        private static ReviewDefect Token()
        {
            return new ReviewDefect("logs-token", "The session token goes into the log, so whoever reads the log can take over the session.",
                "session token", "the token", "token is", "logs token", "session secret", "take over the session", "hijack", "bearer");
        }

        private static ReviewDefect Unknown()
        {
            return new ReviewDefect("unknown-name-passes", "A name that does not exist is not refused: the condition is false for a missing user, and the code goes on and fails when it reads the id.",
                "does not exist", "unknown name", "unknown user", "nonexistent", "non-existent", "missing user", "no such user", "user is none", "user is null", "null user", "user not found", "wrong name", "attributeerror", "typeerror", "not refused");
        }
    }
}

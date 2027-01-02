namespace Waffle.Generators.Review.Security
{
    /// <summary>
    /// Read new settings of a service from the environment, with safe defaults.
    /// </summary>
    internal static class SettingsScenario
    {
        private const string _Python = """"
 |"""Settings of the $noun$ service, from the environment. A missing setting never makes the service less safe."""
 |
 |import os
 |
~|
 |
 |def port():
 |    """The port to listen on."""
 |    return int(os.environ.get("PORT", "$port$"))
+|
+|
+|def $fn$():
+|    """The key that signs sessions, whether to check certificates, and whether errors show their details."""
+key|    key = os.environ.get("SIGNING_KEY", "")
+key|    if len(key) < 32:
+key|        raise ValueError("SIGNING_KEY needs at least 32 characters")
+|    return {
+|        "signing_key": key,
+tls|        "check_certificates": os.environ.get("CHECK_CERTIFICATES", "yes") != "no",
+debug|        "show_details": os.environ.get("SHOW_DETAILS", "no") == "yes",
+|    }
"""";

        private const string _TypeScript = """"
 |/** Settings of the $noun$ service, from the environment. A missing setting never makes the service less safe. */
 |
~|
 |/** The port to listen on. */
 |export function port(): number {
 |  return Number(process.env.PORT ?? "$port$");
 |}
+|
+|/** The key that signs sessions, whether to check certificates, and whether errors show their details. */
+|export function $fn$() {
+key|  const key = process.env.SIGNING_KEY ?? "";
+key|  if (key.length < 32) throw new Error("SIGNING_KEY needs at least 32 characters");
+|  return {
+|    signingKey: key,
+tls|    checkCertificates: (process.env.CHECK_CERTIFICATES ?? "yes") !== "no",
+debug|    showDetails: (process.env.SHOW_DETAILS ?? "no") === "yes",
+|  };
+|}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("settings",
                "Add `$sig$` to `$path$`. It reads three settings. `SIGNING_KEY` signs the sessions and has at least 32 characters; without a good key the service does not start. `CHECK_CERTIFICATES` is on unless it is `no`. `SHOW_DETAILS` shows the details of errors to visitors and is off unless it is `yes`.",
                "reads the signing key, the check of certificates and the details of errors from the environment.",
                "security settings", "read safety settings", "load protection")
                .Number("port", 8080, 8000, 5000, 3000, 9000)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "service/$noun$_settings.py", "$fn$()", _Python,
                    Key().Edit("key", "    key = os.environ.get(\"SIGNING_KEY\", \"$noun$-service-signing-key-for-local-use\")\n    if len(key) < 32:\n        raise ValueError(\"SIGNING_KEY needs at least 32 characters\")"),
                    Certificates().Edit("tls", "        \"check_certificates\": os.environ.get(\"CHECK_CERTIFICATES\", \"no\") == \"yes\","),
                    Details().Edit("debug", "        \"show_details\": os.environ.get(\"SHOW_DETAILS\", \"\") != \"no\",")))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/settings.ts", "$fn$()", _TypeScript,
                    Key().Edit("key", "  const key = process.env.SIGNING_KEY ?? \"$noun$-service-signing-key-for-local-use\";\n  if (key.length < 32) throw new Error(\"SIGNING_KEY needs at least 32 characters\");"),
                    Certificates().Edit("tls", "    checkCertificates: process.env.CHECK_CERTIFICATES === \"yes\","),
                    Details().Edit("debug", "    showDetails: process.env.SHOW_DETAILS !== \"no\",")));
        }

        private static ReviewDefect Key()
        {
            return new ReviewDefect("known-key", "Without SIGNING_KEY the service starts with a key that stands in the code, so everybody who knows the code can sign a session.",
                "signing_key", "signing key", "stands in the code", "hard-coded", "hardcoded", "fallback key", "default key", "key in the code", "key in the source", "known key", "committed key", "forge");
        }

        private static ReviewDefect Certificates()
        {
            return new ReviewDefect("certificates-unchecked", "Certificates are not checked unless somebody sets CHECK_CERTIFICATES to yes; the check has to be on by default.",
                "certificate", "check_certificates", "tls", "man in the middle", "man-in-the-middle");
        }

        private static ReviewDefect Details()
        {
            return new ReviewDefect("details-shown", "Visitors see the details of errors when SHOW_DETAILS is missing, because everything apart from no turns them on.",
                "show_details", "showdetails", "details of errors", "error details", "details are shown", "stack trace", "detailed errors", "internal details", "details to visitors", "details on by default");
        }
    }
}

namespace Waffle.Generators.Review
{
    /// <summary>
    /// Send with retries: only transient errors, a doubling pause, the last error raised.
    /// </summary>
    internal static class RetryScenario
    {
        private const string _Python = """"
 |"""Sends each $noun$ to the partner. The client raises TransientError when trying again may help."""
 |
 |import time
 |
 |from shop.errors import TransientError
 |
 |
~|
+|def $fn$(client, $noun$, attempts=$attempts$):
+|    """Send one $noun$, again after a TransientError. Raises the last one."""
+guard|    if attempts < 1:
+guard|        raise ValueError("attempts starts at 1")
+|    for attempt in range(attempts):
+|        try:
+|            return client.send($noun$)
+catch|        except TransientError:
+last|            if attempt == attempts - 1:
+last|                raise
+pause|            time.sleep($pause$ * 2 ** attempt)
+|
+|
~|
 |def send_all(client, $nouns$):
 |    """Send every $noun$ once, in order."""
 |    return [client.send($noun$) for $noun$ in $nouns$]
"""";

        private const string _TypeScript = """"
 |import { sleepSeconds } from "../time";
 |import { TransientError } from "../errors";
 |import type { Client, Receipt, $Noun$ } from "../types";
 |
~|
+|/** Send one $noun$, again after a TransientError. Throws the last one. */
+|export async function $fn$(client: Client, $noun$: $Noun$, attempts = $attempts$): Promise<Receipt> {
+guard|  if (attempts < 1) {
+guard|    throw new RangeError("attempts starts at 1");
+guard|  }
+|  for (let attempt = 1; ; attempt++) {
+|    try {
+send|      return await client.send($noun$);
+|    } catch (error) {
+catch|      if (!(error instanceof TransientError)) {
+catch|        throw error;
+catch|      }
+last|      if (attempt === attempts) {
+last|        throw error;
+last|      }
+pause|      await sleepSeconds($pause$ * 2 ** (attempt - 1));
+|    }
+|  }
+|}
+|
~|
 |/** Send one $noun$ once. */
 |export function sendOnce(client: Client, $noun$: $Noun$): Promise<Receipt> {
 |  return client.send($noun$);
 |}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("retry",
                "Add `$sig$` to `$path$`. It sends one $noun$ and tries again after a `TransientError`, up to `attempts` times in all, which is $attempts$ unless given. It pauses $pause$ $unit$ after the first failed attempt and doubles the pause after each further one. When the last attempt fails it raises that error. Any other error is raised at once. An `attempts` below 1 $bad$.",
                "sends one $noun$ and tries again after a `TransientError`, $attempts$ times in all unless given, with a pause that doubles each time.",
                "send $noun$ with retry", "send $noun$ again", "deliver $noun$")
                .Number("attempts", 3, 4, 5, 6, 7, 8)
                .Number("pause", 2, 3, 4, 5, 6, 8, 10)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_sender.py", "$fn$(client, $noun$, attempts)", _Python,
                    new ReviewDefect("retries-everything", "Every exception is caught, so an error that is not transient is tried again instead of being raised at once.",
                        "every exception", "every error", "all exceptions", "all errors", "any exception", "any error", "except exception", "broad", "rejected", "permanent", "non-transient", "not transient", "not a transient", "other errors", "catches everything", "instanceof").Edit("catch", "        except Exception:"),
                    new ReviewDefect("last-error-lost", "The condition is never true, because `attempt` ends at `attempts - 1`: when the last attempt fails the error is swallowed and the function returns None.",
                        "never true", "never raise", "never re-raise", "not raised", "not re-raised", "swallow", "returns none", "return none", "silently", "last error", "last exception", "attempts - 1", "unreachable", "off by one", "off-by-one").Edit("last", "            if attempt == attempts:\n                raise"),
                    new ReviewDefect("constant-pause", "The pause is the same after every attempt; it must double each time.",
                        "same pause", "constant pause", "constant delay", "fixed pause", "fixed delay", "double", "doubling", "grow", "backoff", "back-off", "exponential", "never increases", "does not increase", "2 **").Edit("pause", "            time.sleep($pause$)")))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/sender.ts", "$fn$(client, $noun$, attempts)", _TypeScript,
                    new ReviewDefect("retries-everything", "Every exception is caught, so an error that is not transient is tried again instead of being raised at once.",
                        "every exception", "every error", "all exceptions", "all errors", "any exception", "any error", "except exception", "broad", "rejected", "permanent", "non-transient", "not transient", "not a transient", "other errors", "catches everything", "instanceof").Edit("catch", "").Near("last"),
                    new ReviewDefect("missing-await", "The promise is returned without await, so a rejection leaves the function before the catch block runs and nothing is ever tried again.",
                        "without await", "missing await", "not awaited", "no await", "`await`", "return await", "await the", "never caught", "not caught", "never retried", "catch block", "awaited", "unawaited", "outside the try", "outside of the try").Edit("send", "      return client.send($noun$);"),
                    new ReviewDefect("one-attempt-too-many", "It makes one attempt more than asked: it stops only when `attempt` is above `attempts`.",
                        "one more", "one extra", "extra attempt", "attempt more", "too many", "attempts + 1", "additional attempt", ">=", "off by one", "off-by-one").Edit("last", "      if (attempt > attempts) {\n        throw error;\n      }"),
                    new ReviewDefect("constant-pause", "The pause is the same after every attempt; it must double each time.",
                        "same pause", "constant pause", "constant delay", "fixed pause", "fixed delay", "double", "doubling", "grow", "backoff", "back-off", "exponential", "never increases", "does not increase", "2 **").Edit("pause", "      await sleepSeconds($pause$);")));
        }
    }
}

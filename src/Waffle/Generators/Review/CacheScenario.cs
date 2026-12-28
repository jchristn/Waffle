namespace Waffle.Generators.Review
{
    /// <summary>
    /// Read through a cache with a time limit.
    /// </summary>
    internal static class CacheScenario
    {
        private const string _Python = """"
 |"""A cache of $nouns$ in memory."""
 |
 |
~|
 |class $Noun$Cache:
 |    """Keeps each $noun$ with the time it was stored, as (stored, value)."""
 |
 |    def __init__(self, clock):
 |        self._clock = clock
 |        self._entries = {}
 |
 |    def forget(self, key):
 |        """Drop one entry, if there is one."""
 |        self._entries.pop(key, None)
+|
+|    def $fn$(self, key, load):
+|        """The $noun$ of a key, loaded again after $ttl$ seconds."""
+|        now = self._clock()
+|        entry = self._entries.get(key)
+fresh|        if entry is not None and now - entry[0] < $ttl$:
+|            return entry[1]
+|        value = load(key)
+store|        self._entries[key] = (now, value)
+|        return value
"""";

        private const string _TypeScript = """"
 |import type { $Noun$ } from "../types";
 |
 |interface Entry {
 |  stored: number;
 |  value: $Noun$;
 |}
 |
~|
 |/** Keeps each $noun$ in memory with the time it was stored. */
 |export class $Noun$Cache {
 |  private readonly entries = new Map<string, Entry>();
 |
 |  constructor(private readonly clock: () => number) {}
 |
 |  /** Drop one entry, if there is one. */
 |  forget(key: string): void {
 |    this.entries.delete(key);
 |  }
+|
+|  /** The $noun$ of a key, loaded again after $ttl$ seconds. */
+|  async $fn$(key: string, load: (key: string) => Promise<$Noun$>): Promise<$Noun$> {
+|    const now = this.clock();
+|    const entry = this.entries.get(key);
+fresh|    if (entry !== undefined && now - entry.stored < $ttl$) {
+|      return entry.value;
+|    }
+load|    const value = await load(key);
+store|    this.entries.set(key, { stored: now, value });
+|    return value;
+|  }
 |}
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("cache",
                "Add `$sig$` to `$Noun$Cache` in `$path$`. It returns the stored $noun$ of `key` when it was stored less than $ttl$ seconds ago. Otherwise it calls `load` with the key, stores the result with the time at which the call to `$fn$` began, and returns it. An error from `load` is passed on, and then nothing is stored. The clock counts seconds.",
                "returns the stored $noun$ of a key when it is less than $ttl$ seconds old, and otherwise loads and stores it.",
                "get or load", "fetch", "read through")
                .Number("ttl", 30, 45, 60, 90, 120, 180, 240, 300, 600, 900)
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_cache.py", "$fn$(key, load)", _Python,
                    new ReviewDefect("reversed-age", "The comparison is reversed: a fresh entry is loaded again and an expired one is returned.",
                        "reversed", "inverted", "backwards", "wrong way", "expired", "stale", "fresh", "older than", "too old", "opposite").Edit("fresh", "        if entry is not None and now - entry[0] > $ttl$:"),
                    new ReviewDefect("never-stored", "The loaded value is never stored, so every call loads it again.",
                        "never stored", "not stored", "never saved", "not saved", "never cached", "not cached", "does not store", "doesn't store", "nothing is stored", "never written", "never put", "every call", "always load", "isn't cached", "isn't stored", "isn't saved", "is not put", "doesn't cache", "does not cache", "store the", "every time", "each time", "each call").Edit("store", ""),
                    new ReviewDefect("swapped-entry", "The entry is stored as (value, now), but it is read as (stored, value): the time and the value are swapped.",
                        "swap", "reversed order", "wrong order", "order of the tuple", "(value, now)", "(now, value)", "entry[0]", "tuple", "mixed up", "wrong way", "order is wrong", "incorrect order", "inverted").Edit("store", "        self._entries[key] = (value, now)").Near("fresh")))
                .In(new ReviewSnippet(ReviewLanguageEnum.TypeScript, "src/$nouns$/cache.ts", "$fn$(key, load)", _TypeScript,
                    new ReviewDefect("reversed-age", "The comparison is reversed: a fresh entry is loaded again and an expired one is returned.",
                        "reversed", "inverted", "backwards", "wrong way", "expired", "stale", "fresh", "older than", "too old", "opposite").Edit("fresh", "    if (entry !== undefined && now - entry.stored > $ttl$) {"),
                    new ReviewDefect("never-stored", "The loaded value is never stored, so every call loads it again.",
                        "never stored", "not stored", "never saved", "not saved", "never cached", "not cached", "does not store", "doesn't store", "nothing is stored", "never written", "never put", "every call", "always load", "isn't cached", "isn't stored", "isn't saved", "is not put", "doesn't cache", "does not cache", "store the", "every time", "each time", "each call").Edit("store", "").Near("load"),
                    new ReviewDefect("wrong-key", "The entry is stored under the fixed text \"key\" instead of the key, so entries overwrite each other and a lookup never finds its own.",
                        "\"key\"", "'key'", "literal", "fixed text", "same key", "wrong key", "string key", "constant key").Edit("store", "    this.entries.set(\"key\", { stored: now, value });")));
        }
    }
}

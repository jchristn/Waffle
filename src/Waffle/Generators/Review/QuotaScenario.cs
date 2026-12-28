namespace Waffle.Generators.Review
{
    /// <summary>
    /// Count uses of a key up to a limit, called from several threads.
    /// </summary>
    internal static class QuotaScenario
    {
        private const string _Go = """"
 |// Package $nouns$ limits how often a $noun$ is used.
 |package $nouns$
 |
 |import "sync"
 |
 |// $Noun$Quota counts the uses of each key. The lock guards the counts.
 |type $Noun$Quota struct {
 |	lock sync.Mutex
 |	uses map[string]int
 |}
 |
 |// New$Noun$Quota returns a quota with no uses.
 |func New$Noun$Quota() *$Noun$Quota {
 |	return &$Noun$Quota{uses: map[string]int{}}
 |}
 |
~|
+|// $fn$ counts one use of a key, or returns false when it already has $limit$.
+|func (q *$Noun$Quota) $fn$(key string) bool {
+lock|	q.lock.Lock()
+lock|	defer q.lock.Unlock()
+limit|	if q.uses[key] >= $limit$ {
+|		return false
+|	}
+count|	q.uses[key]++
+end|	return true
+|}
+|
~|
 |// Reset forgets the uses of a key.
 |func (q *$Noun$Quota) Reset(key string) {
 |	q.lock.Lock()
 |	defer q.lock.Unlock()
 |	delete(q.uses, key)
 |}
"""";

        private const string _Python = """"
 |"""Limits how often each $noun$ is used."""
 |
 |import threading
 |
 |
~|
 |class $Noun$Quota:
 |    """Counts the uses of each key. The lock guards the counts."""
 |
 |    def __init__(self):
 |        self._lock = threading.Lock()
 |        self._uses = {}
 |
 |    def reset(self, key):
 |        """Forget the uses of a key."""
 |        with self._lock:
 |            self._uses.pop(key, None)
+|
+|    def $fn$(self, key):
+|        """Count one use of a key, or return False when it already has $limit$."""
+body|        with self._lock:
+body|            uses = self._uses.get(key, 0)
+limit|            if uses >= $limit$:
+refuse|                return False
+count|            self._uses[key] = uses + 1
+count|            return True
"""";

        internal static ReviewScenario Create()
        {
            return new ReviewScenario("quota",
                "Add `$sig$` to `$Noun$Quota` in `$path$`. It counts one use of a key and says yes. When the key already has $limit$ uses it changes nothing and says no. Several threads call it at the same time.",
                "counts one use of a key, up to $limit$ uses, and says whether the use was allowed.",
                "take", "try use", "claim")
                .Number("limit", 5, 8, 10, 12, 15, 20, 25, 30, 40, 50)
                .In(new ReviewSnippet(ReviewLanguageEnum.Go, "internal/$nouns$/quota.go", "$fn$(key)", _Go,
                    new ReviewDefect("no-lock", "The counts are read and changed without the lock, so calls at the same time race and can go past the limit.",
                        @"re:(?<![bcf])lock", "mutex", @"re:\brac(?:e|y|ing)\b", "concurren", "thread", "goroutine", "atomic", "synchroni").Edit("lock", "").Near("limit").Near("count"),
                    new ReviewDefect("lock-never-released", "The lock is not released when the key has no uses left, because that path returns before the unlock: the next call waits forever.",
                        "unlock", "released", "release", "deadlock", "waits forever", "blocks forever", "early return", "hangs").Edit("lock", "\tq.lock.Lock()").Edit("end", "\tq.lock.Unlock()\n\treturn true").Near("limit"),
                    new ReviewDefect("one-too-many", "One use too many is allowed: a key that already has $limit$ uses gets another one, because the comparison must be `>=`.",
                        "one more", "one extra", "one too many", "one use too many", "extra use", "limit + 1", ">=", "== $limit$", "exactly $limit$", "already has $limit$", "off by one", "off-by-one").Edit("limit", "\tif q.uses[key] > $limit$ {")))
                .In(new ReviewSnippet(ReviewLanguageEnum.Python, "shop/$noun$_quota.py", "$fn$(key)", _Python,
                    new ReviewDefect("no-lock", "The counts are read and changed without the lock, so calls at the same time race and can go past the limit.",
                        @"re:(?<![bcf])lock", "mutex", @"re:\brac(?:e|y|ing)\b", "concurren", "thread", "goroutine", "atomic", "synchroni").Edit("body", "        uses = self._uses.get(key, 0)").Edit("limit", "        if uses >= $limit$:").Edit("refuse", "            return False").Edit("count", "        self._uses[key] = uses + 1\n        return True"),
                    new ReviewDefect("one-too-many", "One use too many is allowed: a key that already has $limit$ uses gets another one, because the comparison must be `>=`.",
                        "one more", "one extra", "one too many", "one use too many", "extra use", "limit + 1", ">=", "== $limit$", "exactly $limit$", "already has $limit$", "off by one", "off-by-one").Edit("limit", "            if uses > $limit$:"),
                    new ReviewDefect("never-counted", "The use is never written back to the counts: only the local variable goes up, so the limit is never reached.",
                        "written back", "write back", "never stored", "not stored", "never saved", "not saved", "local variable", "never updated", "not updated", "never reached", "never counts", "not persisted").Edit("count", "            uses += 1\n            return True")));
        }
    }
}

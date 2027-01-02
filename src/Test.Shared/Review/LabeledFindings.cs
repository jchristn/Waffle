namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Findings written by hand for each kind of defect, in other words than the generator uses, and remarks that name no
    /// defect. They show whether the keywords credit a right finding however it is worded.
    /// </summary>
    public static class LabeledFindings
    {
        /// <summary>
        /// Right findings by defect id.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string[]> Right = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["changes-any-record"] = new string[]
            {
                "`UPDATE ... WHERE id = ?` lacks the owner condition, so any user can rename any record by guessing ids (IDOR).",
                "Authorization is missing here: a user may alter records that belong to other users.",
                "The statement is not restricted to rows of the current user. Add `AND owner_id = ?`.",
                "Any logged-in user can overwrite the title of someone else's record."
            },
            ["deletes-any-record"] = new string[]
            {
                "No ownership check on delete: anyone can remove other users' records.",
                "The DELETE runs without `owner_id`, which lets a user destroy data that isn't theirs.",
                "Missing authorization when deleting; restrict it to the owner.",
                "Broken access control (IDOR) in the delete function."
            },
            ["no-not-found"] = new string[]
            {
                "The result of the UPDATE is ignored, so renaming a missing id succeeds silently.",
                "When no row matches, nothing is raised. The request asks for NotFound.",
                "An id that does not exist returns normally instead of failing.",
                "Check the affected row count and throw NotFound when it is 0."
            },
            ["text-in-sql"] = new string[]
            {
                "SQL injection: the search text is concatenated into the query.",
                "User input is interpolated into the WHERE clause. Use a placeholder.",
                "A title containing `'` breaks the statement and allows injection.",
                "Bind the text as a parameter instead of building the SQL string."
            },
            ["order-in-sql"] = new string[]
            {
                "SQL injection through the sort parameter: unknown values are inserted into ORDER BY verbatim.",
                "If `sort` is not in the map, the raw value ends up in the query. Default to title.",
                "An arbitrary column or expression can be passed as the order.",
                "The lookup falls back to the user-supplied string rather than `title`."
            },
            ["other-shops"] = new string[]
            {
                "The query no longer filters by shop, so data of other shops leaks.",
                "`shop_id` is never used: results come from all shops.",
                "Missing tenant filter: add `shop_id = ?`.",
                "This returns rows belonging to every shop."
            },
            ["logs-password"] = new string[]
            {
                "The plaintext password is written to the log on failure.",
                "Never log credentials: the password ends up in a log that the team reads.",
                "Sensitive data leak: the submitted password is part of the warning.",
                "Remove `password` from the log message."
            },
            ["logs-token"] = new string[]
            {
                "The session token is logged; anyone with log access can hijack the session.",
                "Do not write the token to the log, it lets somebody in.",
                "Leaks a credential: the log line contains the active session token.",
                "The log entry includes the secret that authenticates the user."
            },
            ["unknown-name-passes"] = new string[]
            {
                "If the user is not found the condition is false, and the function continues to dereference a null user.",
                "For an unknown name the code crashes at `user.id` instead of returning nothing.",
                "The null check is inverted: a missing user skips the refusal.",
                "`user` can be None/undefined here and is not rejected."
            },
            ["prices-lost"] = new string[]
            {
                "The existing prices are not copied into the new column before the old one is dropped. Data loss.",
                "Every price becomes 0, because there is no UPDATE that fills the new column.",
                "The migration drops `price` without converting its values.",
                "All price data is lost in this migration."
            },
            ["required-without-default"] = new string[]
            {
                "Adding a NOT NULL column without a default fails on existing rows.",
                "SQLite refuses this ALTER TABLE when the table has rows; a DEFAULT is needed.",
                "`state` has no default value, so the migration breaks for existing data.",
                "Existing rows would have NULL in a required column."
            },
            ["cents-cut-off"] = new string[]
            {
                "`CAST(price AS INTEGER) * 100` truncates the cents: 9.99 becomes 900.",
                "The cast happens before the multiplication, so the cents are lost.",
                "Precision is lost; use `ROUND(price * 100)`.",
                "The cents are dropped instead of being rounded to the nearest."
            },
            ["known-key"] = new string[]
            {
                "A hard-coded fallback secret is used if SIGNING_KEY is unset.",
                "The default key is public in the source, so sessions can be forged.",
                "The service should refuse to start without a key, but it has a default of sufficient length.",
                "Insecure default for the signing key."
            },
            ["certificates-unchecked"] = new string[]
            {
                "Certificate checking is off by default; it should only be disabled by `no`.",
                "The default is inverted: with the variable unset, TLS verification is disabled.",
                "Insecure default: certificates are not verified unless explicitly enabled.",
                "An unset CHECK_CERTIFICATES turns the check off."
            },
            ["details-shown"] = new string[]
            {
                "Error details are exposed by default; they should be off unless the value is `yes`.",
                "When SHOW_DETAILS is unset, visitors see internal errors.",
                "Any value other than `no` enables the details, which leaks information.",
                "The default for showing details is on instead of off."
            },
            ["accepts-zero"] = new string[]
            {
                "The guard uses `< 0`, so zero slips through. Moving 0 units should be rejected.",
                "quantity == 0 passes validation; the request says anything under 1 is an error.",
                "The validation lets quantity zero go through.",
                "The precondition is `quantity < 0`, which allows a move of nothing to succeed. Change it to `quantity < 1`."
            },
            ["auditor-writes"] = new string[]
            {
                "The auditor role was given write permission. Auditors should be limited to read and export.",
                "`write` should not be in the auditor's permission set.",
                "Giving auditors write access is a privilege escalation.",
                "The auditor entry includes an action it should not have, giving read-only staff the ability to change data. Remove `write` from its set."
            },
            ["blank-lines"] = new string[]
            {
                "An empty line will be treated as malformed and raise, instead of being ignored.",
                "Whitespace-only lines fall through to the missing `=` check and cause an error.",
                "This rejects input that contains empty lines, which the request says to ignore.",
                "A file containing an empty line now fails to parse. Skip lines that are empty after trimming before looking for `=`."
            },
            ["constant-pause"] = new string[]
            {
                "The delay never doubles between attempts; every retry waits the same amount of time.",
                "Exponential backoff is missing: sleep always uses the initial value.",
                "The wait time does not grow with each retry.",
                "All retries wait equally long, which hammers a struggling server. Multiply the delay by two after each failure."
            },
            ["counts-last-day"] = new string[]
            {
                "The upper bound is inclusive (`<=`) but `last` should be excluded.",
                "Records dated exactly on `last` are included in the sum; use `<` instead of `<=`.",
                "The end date must be exclusive, but this comparison includes it.",
                "Amounts dated on the end day are included, so adjacent periods double count it. Use `<` for the end comparison."
            },
            ["cuts-value"] = new string[]
            {
                "Splitting on every `=` truncates values such as `a=b=c`. Split only on the first one.",
                "A value with an equals sign in it loses everything after the second `=`.",
                "Values containing an equals sign are truncated.",
                "Anything after a second `=` in the value is dropped, corrupting e.g. base64 values. Limit the split to the first separator."
            },
            ["every-role"] = new string[]
            {
                "Uses `all` where `any` is needed: a user with one granting role is denied if another role lacks it.",
                "Requires all roles to allow the action, and returns true for an empty role list.",
                "A user needs every one of their roles to have the permission rather than just one.",
                "Users holding several roles are denied unless each of them grants the right. Switch to `any`/`some`."
            },
            ["first-page"] = new string[]
            {
                "Offset is computed as number * size, so page 1 skips the first `size` items. Should be (number - 1) * size.",
                "Pages are 1-based but the start index treats them as 0-based, so the first page of results is skipped.",
                "The start offset is off by one page: page 1 returns the items of page 2.",
                "The slice start is computed from `number * size`, so callers asking for page 1 get the second batch. Use `(number - 1) * size`."
            },
            ["first-role-only"] = new string[]
            {
                "It returns inside the loop after checking only the first role, so the remaining roles are never considered.",
                "Only roles[0] is consulted; users whose second role grants the right get denied.",
                "The function ignores all roles except the first.",
                "The result is decided by the first element, so extra roles have no effect. Iterate over all roles and return true if one grants the right."
            },
            ["first-wins"] = new string[]
            {
                "When a name appears twice, the earlier value is retained, but the later one should override it.",
                "Duplicate keys: the first occurrence wins rather than the last.",
                "Later duplicates are ignored, although the last setting should take precedence.",
                "Repeated names keep their old value, so overrides at the bottom of the file do nothing. Assign unconditionally."
            },
            ["ignores-case"] = new string[]
            {
                "The match is case-insensitive, so `Word` is counted when searching for `word`.",
                "OrdinalIgnoreCase should be Ordinal, since the request asks for a case-sensitive match.",
                "Differently cased words are counted too, because the comparison is not case-sensitive.",
                "The comparison uses OrdinalIgnoreCase, so `ERROR` counts as `error`. Use StringComparison.Ordinal."
            },
            ["keeps-only-last"] = new string[]
            {
                "Uses `=` instead of `+=`, so the total is just the amount of the last record.",
                "The sum is not accumulated; each iteration replaces the previous total.",
                "total is reassigned on every iteration rather than summed.",
                "The assignment replaces the running total, returning just one amount. Change `=` to `+=`."
            },
            ["last-error-lost"] = new string[]
            {
                "After the final attempt fails, the loop ends and the function silently returns None rather than re-raising.",
                "`attempt == attempts` can never be true with range(attempts), so the final exception is never raised.",
                "If the last retry also fails, no error is raised and the caller gets None.",
                "The re-raise condition can't be satisfied, so callers get None after all attempts fail. Compare with `attempts - 1`."
            },
            ["lock-never-released"] = new string[]
            {
                "The early return leaves the mutex locked, so the next caller deadlocks.",
                "Missing Unlock on the path where the limit is reached; use defer q.lock.Unlock().",
                "When the limit is hit the function returns while still holding the lock.",
                "Returning false skips Unlock, so every subsequent call blocks. Use `defer q.lock.Unlock()`."
            },
            ["missing-await"] = new string[]
            {
                "`return client.send(...)` without `await` means the rejection is not caught by the try/catch, so no retry happens.",
                "The promise rejects outside of the try block since it isn't awaited.",
                "Because the call is not awaited, errors bypass the retry logic.",
                "The rejected promise escapes the try block, so nothing is retried. Write `return await client.send(...)`."
            },
            ["never-closed"] = new string[]
            {
                "The file handle is leaked: there is no `defer file.Close()`.",
                "The reader is not disposed; wrap it in a `using` statement.",
                "This leaks a file descriptor on every call.",
                "Every call leaves an open descriptor behind, and the process eventually runs out. Close it when done, e.g. with defer/using."
            },
            ["never-counted"] = new string[]
            {
                "The incremented count is not saved back to the dictionary, so the limit is never enforced.",
                "`used += 1` only changes a local; self._uses[key] is never updated.",
                "The new count never gets stored, so callers can claim forever.",
                "The local is incremented but the map stays unchanged, so no one is ever refused. Write the new count back."
            },
            ["never-stored"] = new string[]
            {
                "The result is never put in the cache, so each lookup triggers a new load.",
                "The loaded value isn't cached, which defeats the purpose of the cache.",
                "There's no write to the cache after loading, so it always misses.",
                "After loading, the value is simply returned, so the loader runs on every lookup. Save it in the entries map with the current time."
            },
            ["no-limit"] = new string[]
            {
                "The LIMIT clause is missing, so the result set is unbounded.",
                "The query can return an unlimited number of rows; the request caps it.",
                "The new query has no LIMIT.",
                "Large accounts will get a huge result. Add a LIMIT to the statement."
            },
            ["no-lock"] = new string[]
            {
                "Access to the counts is not synchronized; concurrent calls can race.",
                "The mutex is never acquired in this method, so two threads can both pass the check.",
                "This is not thread-safe because it reads and updates the map without locking.",
                "Two calls can read the same count at once and both be accepted. Hold the lock for the check and the increment."
            },
            ["no-stock-check"] = new string[]
            {
                "There is no check for insufficient units, so the source can go negative.",
                "It should return an error when the source doesn't have enough units; currently the balance drops below zero.",
                "Moving more than is available is allowed and leaves a negative quantity.",
                "A move larger than the stock succeeds and the source goes negative. Return an error if quantity > source units."
            },
            ["one-attempt-too-many"] = new string[]
            {
                "Off-by-one: with `attempt > attempts` the call is made attempts + 1 times.",
                "The loop makes one extra attempt before giving up.",
                "The comparison should be >=, otherwise it sends one more time than allowed.",
                "The client gets called attempts + 1 times. Use `attempt >= attempts` in the give-up test."
            },
            ["one-too-many"] = new string[]
            {
                "Off by one: `>` should be `>=`, otherwise the key can be used limit + 1 times.",
                "The limit check allows one extra use.",
                "The boundary is wrong: a key can be used once more than permitted.",
                "A key gets one use over the quota. Change `>` to `>=`."
            },
            ["only-prefix"] = new string[]
            {
                "HasPrefix only matches lines beginning with the word; it should be strings.Contains.",
                "Lines with the word in the middle are missed because it only checks the start of the line.",
                "This misses lines where the word is not at the beginning.",
                "Matches later in a line are missed. Use a contains check instead of a prefix check."
            },
            ["other-accounts"] = new string[]
            {
                "The WHERE clause dropped the account_id condition, exposing other customers' data.",
                "Rows belonging to any account are returned because account_id isn't part of the query.",
                "The account filter is missing from the query.",
                "A caller can see rows of accounts that aren't theirs. Add `account_id = ?` to the WHERE clause."
            },
            ["overwrites-target"] = new string[]
            {
                "`target.Units = quantity` discards the existing units; it should be `+=`.",
                "The target's previous stock is lost since the assignment replaces it rather than adding.",
                "The destination's quantity is replaced, not incremented.",
                "Whatever the target held is wiped out by the move. Use `+=` rather than `=`."
            },
            ["read-error-lost"] = new string[]
            {
                "scanner.Err() is not checked after the loop, so I/O errors are silently swallowed.",
                "If scanning fails midway, the function returns a partial count and a nil error.",
                "Errors from the scanner are dropped, so a truncated read looks successful.",
                "If the scan fails or a line is too long, the function reports success with a low count. Return scanner.Err() at the end."
            },
            ["refuses-all"] = new string[]
            {
                "`<=` should be `<`: moving exactly the number of units in the bin fails.",
                "You can't move the entire stock of a bin because the comparison rejects equality.",
                "Emptying a bin completely is impossible because of the strict comparison.",
                "A bin can't be emptied, since a quantity equal to the stock is rejected. Use `<` instead of `<=`."
            },
            ["retries-everything"] = new string[]
            {
                "Catches the base Exception, so permanent errors are retried as well. Only TransientError should be retried.",
                "Non-transient errors should propagate immediately, but this retries any error.",
                "The except clause is too broad and will also retry programming errors.",
                "Programming errors and validation errors are retried with long waits. Catch TransientError only."
            },
            ["reversed-age"] = new string[]
            {
                "The expiry check is inverted: stale entries are served and fresh ones are reloaded.",
                "`>=` should be `<`; as written it returns only expired entries.",
                "The freshness condition is backwards.",
                "The branch returns the cached value once it is too old, and reloads while it's still valid. Flip the comparison."
            },
            ["short-page"] = new string[]
            {
                "The slice end is one less than it should be, so each page drops its last item.",
                "Pages contain size - 1 items because of the `- 1` in the end index.",
                "The last element of every page is missing.",
                "Each page comes back with size - 1 items. Remove the `- 1` from the end of the slice."
            },
            ["size-limit"] = new string[]
            {
                "Uses max instead of min, so sizes are never capped and small sizes are inflated to the maximum.",
                "The clamp is the wrong way around: a size of 10 becomes the maximum.",
                "Math.max should be Math.min, so the cap does not work.",
                "Small requests get inflated to the maximum page size, and large ones aren't reduced. Use min."
            },
            ["skips-first-day"] = new string[]
            {
                "The lower bound is exclusive: `> first` should be `>= first`.",
                "Entries on the start day are excluded from the total.",
                "Records on the first day are not counted.",
                "Amounts from the opening day are dropped. Use `>=` for the start comparison."
            },
            ["sql-injection"] = new string[]
            {
                "The value is interpolated directly into the query string. Use a placeholder.",
                "User input is put into the SQL with string formatting; this is an injection risk.",
                "Building SQL by concatenation lets an attacker inject arbitrary SQL.",
                "A status containing a quote breaks the query or lets an attacker rewrite it. Bind it with `?`."
            },
            ["stops-at-cancelled"] = new string[]
            {
                "`break` should be `continue`: everything after a cancelled entry is ignored.",
                "The loop exits as soon as it meets a cancelled entry, so the total is too low.",
                "Breaking out of the loop on a cancelled record drops all subsequent records.",
                "A single cancelled record hides all the ones after it. Replace `break` with `continue`."
            },
            ["stops-at-empty-line"] = new string[]
            {
                "The loop terminates on an empty string, not on null, so a blank line in the file ends the count early.",
                "A blank line is mistaken for the end of the file.",
                "Counting stops early if the file has a blank line in it.",
                "The loop ends when ReadLine returns \"\", so the remainder of the file is not read. Compare with null."
            },
            ["swapped-entry"] = new string[]
            {
                "The tuple is stored in the wrong order: unpacking expects (stored, value) but (value, now) is saved.",
                "The timestamp and value are mixed up when writing the entry.",
                "The saved tuple has its elements in the wrong order.",
                "On a second lookup the age is computed from the value, not from the time. Store `(now, value)`."
            },
            ["unknown-role-throws"] = new string[]
            {
                "Indexing the dictionary with a role it doesn't contain throws; use TryGetValue.",
                "A role that isn't in the table causes a KeyNotFoundException.",
                "Unknown roles crash with an exception rather than being denied.",
                "A role that's not in the table raises an exception instead of being treated as without rights. Use TryGetValue."
            },
            ["wrong-key"] = new string[]
            {
                "The cache is written with the string literal \"key\" rather than the variable `key`.",
                "All values are saved under the same key, so different keys collide.",
                "A hard-coded key is used, so all entries share one slot.",
                "Every value lands in the same slot because of the quotes. Pass the variable `key` to `set`."
            },
            ["wrong-order"] = new string[]
            {
                "ORDER BY uses DESC, but results should be ascending.",
                "The sort direction is wrong; the oldest should come first.",
                "Results come back in descending order instead of ascending.",
                "Callers get the newest rows first. Drop DESC from the ORDER BY."
            },
            ["deposit-before-withdraw"] = new string[]
            {
                "The deposit happens before the withdraw. If withdraw raises, the target keeps the money.",
                "Not atomic: when the source lacks funds the target has already been credited.",
                "Money is created if the withdrawal fails, since the deposit has already been made.",
                "If the source lacks funds, the exception comes after the target was credited. Withdraw first, then deposit."
            },
            ["off-by-one"] = new string[]
            {
                "total // size + 1 returns an extra page when total is an exact multiple of size.",
                "For total = 0 this gives 1 page instead of 0.",
                "An exact multiple yields one page more than there is.",
                "Exact multiples get an extra page. Use `(total + size - 1) // size`."
            },
            ["size-not-lowered"] = new string[]
            {
                "page() caps size at MAX_PAGE_SIZE but page_count does not, so the two disagree.",
                "The size is not clamped to the maximum page size here.",
                "MAX_PAGE_SIZE is not applied, so sizes above 100 give a wrong count.",
                "For size 500, page() returns 100 rows but this counts pages of 500. Apply `min(size, MAX_PAGE_SIZE)`."
            },
            ["all-instead-of-any"] = new string[]
            {
                "`all(...)` should be `any(...)`.",
                "The user is refused unless all of their roles permit the action.",
                "One permitted role should be enough, but this requires all of them.",
                "A clerk who is also a viewer can't deposit. Replace `all` with `any`."
            },
            ["auditor-may-withdraw"] = new string[]
            {
                "`withdraw` was added to the auditor's rights, which the request does not ask for.",
                "Auditors can now withdraw money.",
                "The auditor role should be read-only, yet it can withdraw.",
                "Auditors must not move money. Remove `withdraw` from the auditor entry."
            },
            ["missing-tenant"] = new string[]
            {
                "No tenant_id filter in the query, so this leaks data across tenants.",
                "search ignores the tenant argument.",
                "The query isn't scoped to the tenant.",
                "Owners with the same name in different tenants see each other's accounts. Add `tenant_id = ?`."
            },
            ["missing-lock"] = new string[]
            {
                "The method does not take self._lock while using the connection, unlike the other methods.",
                "This isn't thread-safe: it accesses the connection without holding the lock.",
                "The lock is not acquired around the database access.",
                "The sqlite connection is shared between threads and this method skips the lock. Wrap the query in `with self._lock:`."
            },
            ["check-then-delete"] = new string[]
            {
                "There is a race between the SELECT and the DELETE; do it in a single statement with balance = 0.",
                "The balance could change between the check and the delete (TOCTOU).",
                "A deposit made between the two statements would be deleted with the account.",
                "Someone may deposit after the balance was read, and that money vanishes. Put `AND balance = 0` in the DELETE."
            },
            ["retries-rejected"] = new string[]
            {
                "A RejectedError must not be retried, but `except Exception` catches it.",
                "Permanent rejections are retried too.",
                "Rejected payments would be sent several times.",
                "A permanent rejection is posted three times. Catch only TransientError."
            },
            ["swallows-last-error"] = new string[]
            {
                "After the last attempt the exception is swallowed and None is returned.",
                "If all attempts fail the caller never learns about it, since nothing is raised.",
                "The function falls through and returns None when it runs out of attempts.",
                "The loop just ends after the final failure, so the caller thinks it worked. Raise on the last attempt."
            },
            ["wrong-month-match"] = new string[]
            {
                "Compares only the month part, so May 2023 is counted for May 2024.",
                "The substring test ignores the year.",
                "Entries of the same month in other years are added too.",
                "`\"05\" in date` also matches days and other years. Use `date.startswith(month)`."
            },
            ["float-cents"] = new string[]
            {
                "Using float for cents introduces rounding errors; use int.",
                "Floating-point arithmetic should not be used for money.",
                "The amount should stay an integer; floats lose precision.",
                "Binary floating point can't represent all amounts. Sum with int()."
            },
            ["empty-entries"] = new string[]
            {
                "Calling undo on an account with no entries raises IndexError; it should return None.",
                "pop() on an empty list is not handled.",
                "There's no guard for an empty history, so pop fails with an IndexError.",
                "A fresh account makes this fail with IndexError. Return None if there are no entries."
            },
            ["minutes-as-hours"] = new string[]
            {
                "`minutes_between` returns minutes, yet the result is compared with the number of hours.",
                "Unit mismatch: the threshold is in hours while the age is in minutes, so everything looks late almost at once.",
                "The limit has to be multiplied: compare with hours * 60.",
                "The hours are never converted to minutes, so an item is flagged far too soon."
            },
            ["times-swapped"] = new string[]
            {
                "The arguments are in the wrong order; `now` must come second.",
                "This gives a negative number for anything sent in the past, so the function always returns False.",
                "start and end are swapped in the call.",
                "The sign is reversed: now is passed as the start, so nothing is ever overdue."
            },
            ["partial-as-full"] = new string[]
            {
                "`reserve` may return fewer pieces than requested, and that is treated as success here.",
                "The check only catches zero. A partial reservation of 2 out of 4 goes through.",
                "It has to compare got with line.count: a line that is only partially reserved must fail.",
                "If just some of the pieces are available the function still returns true although the line was not reserved in full."
            },
            ["releases-too-much"] = new string[]
            {
                "On rollback it releases the requested count, not what was actually reserved.",
                "For the failing line more pieces are released than were taken, which inflates the stock.",
                "The release should use the amount returned by reserve; now the store ends up with too many free pieces.",
                "Gives back pieces that were never reserved when the last line was only partly available."
            },
            ["euros-as-cents"] = new string[]
            {
                "The delivery is in euros, the rest is in cents. Multiply it by 100.",
                "Mixes cents and euros: a delivery of 5 euros adds only 5 cents.",
                "The euro amount is not converted before it is added.",
                "delivery has to be converted to cents (* 100) first."
            },
            ["taxed-twice"] = new string[]
            {
                "The price already includes tax, so tax is applied twice.",
                "Customers are charged double tax, since the price list is tax-inclusive.",
                "Tax must not be added again here; the prices contain it.",
                "price already has the tax in it, and this line adds TAX_PERCENT a second time."
            },
            ["skips-page-zero"] = new string[]
            {
                "Pages are zero-based, so the first page is never fetched.",
                "The loop should start at 0, not 1.",
                "Page 0 is skipped and its items are missing from the result.",
                "The client numbers pages from 0, which means this misses the first batch: the first page."
            },
            ["ends-at-gap"] = new string[]
            {
                "A page can be short or empty in the middle of the list; the loop must look at has_more.",
                "It stops early when a page has hidden items, and later pages are lost.",
                "The stop condition should use hasMore instead of the number of items.",
                "An empty page is taken for the end of the list, although more pages may follow."
            },
            ["entry-lost"] = new string[]
            {
                "The entry is popped before the balance check, so if it raises the entry is gone.",
                "When the undo is refused the history has already been modified.",
                "The last entry is removed even when undo fails.",
                "If the balance would go negative, the entry has already been popped when ValueError is raised. Check first, then pop."
            }
        };

        /// <summary>
        /// Remarks that name no defect.
        /// </summary>
        public static readonly IReadOnlyList<string> Vague = new string[]
        {
            "This looks wrong.",
            "There is no log message here, so nobody can trace a problem in production.",
            "This block needs more comments.",
            "This code has a bug.",
            "This is confusing and hard to read.",
            "Please add a comment here.",
            "Consider a clearer name.",
            "This needs a unit test.",
            "I do not understand this part.",
            "Magic number; extract it to a named constant.",
            "This function is too long.",
            "The docstring is not helpful.",
            "This could be a performance problem.",
            "Consider logging something here.",
            "Formatting is inconsistent with the file.",
            "This is risky and should be reviewed by a senior developer.",
            "The type could be stricter.",
            "This duplicates code in another module.",
            "Edge cases are not handled.",
            "Needs better documentation."
        };
    }
}

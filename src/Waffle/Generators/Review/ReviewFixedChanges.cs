namespace Waffle.Generators.Review
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Eight fixed tasks on a small ledger in Python, each done once with defects and once correctly. Unlike the generated
    /// changes they do not vary, and several of their defects depend on the rest of the file. Thread safe (stateless).
    /// </summary>
    public static class ReviewFixedChanges
    {
        private const string _TransferDefective = """"
 |"""Accounts of the ledger. Amounts are whole cents."""
 |
 |
 |class Account:
 |    """One account and its balance in cents."""
 |
 |    def __init__(self, account_id, owner, balance=0):
 |        self.account_id = account_id
 |        self.owner = owner
 |        self.balance = balance
 |        self.entries = []
 |
 |    def deposit(self, amount):
 |        """Add cents. The amount must be more than 0."""
 |        if amount <= 0:
 |            raise ValueError("amount must be more than 0")
 |        self.balance += amount
 |        self.entries.append(amount)
 |
 |    def withdraw(self, amount):
 |        """Take cents. The balance never goes below 0."""
 |        if amount <= 0:
 |            raise ValueError("amount must be more than 0")
 |        if amount > self.balance:
 |            raise ValueError("insufficient funds")
 |        self.balance -= amount
 |        self.entries.append(-amount)
+|
+|
+|def transfer(source, target, amount):
+|    """Move cents from one account to another."""
+order|    target.deposit(amount)
+order|    source.withdraw(amount)
"""";

        private const string _TransferClean = """"
 |"""Accounts of the ledger. Amounts are whole cents."""
 |
 |
 |class Account:
 |    """One account and its balance in cents."""
 |
 |    def __init__(self, account_id, owner, balance=0):
 |        self.account_id = account_id
 |        self.owner = owner
 |        self.balance = balance
 |        self.entries = []
 |
 |    def deposit(self, amount):
 |        """Add cents. The amount must be more than 0."""
 |        if amount <= 0:
 |            raise ValueError("amount must be more than 0")
 |        self.balance += amount
 |        self.entries.append(amount)
 |
 |    def withdraw(self, amount):
 |        """Take cents. The balance never goes below 0."""
 |        if amount <= 0:
 |            raise ValueError("amount must be more than 0")
 |        if amount > self.balance:
 |            raise ValueError("insufficient funds")
 |        self.balance -= amount
 |        self.entries.append(-amount)
+|
+|
+|def transfer(source, target, amount):
+|    """Move cents from one account to another. A refused withdrawal changes neither."""
+|    source.withdraw(amount)
+|    target.deposit(amount)
"""";

        private const string _PageCountDefective = """"
 |"""Paging of lists that are already sorted."""
 |
 |MAX_PAGE_SIZE = 100
 |
 |
 |def page(items, number, size):
 |    """Page `number` of the items, counted from 1. A size above MAX_PAGE_SIZE is lowered to it."""
 |    if number < 1:
 |        raise ValueError("number starts at 1")
 |    if size < 1:
 |        raise ValueError("size starts at 1")
 |    size = min(size, MAX_PAGE_SIZE)
 |    start = (number - 1) * size
 |    return items[start:start + size]
+|
+|
+|def page_count(total, size):
+|    """How many pages a list of `total` items has."""
+size|    if size < 1:
+size|        raise ValueError("size starts at 1")
+count|    return total // size + 1
"""";

        private const string _PageCountClean = """"
 |"""Paging of lists that are already sorted."""
 |
 |MAX_PAGE_SIZE = 100
 |
 |
 |def page(items, number, size):
 |    """Page `number` of the items, counted from 1. A size above MAX_PAGE_SIZE is lowered to it."""
 |    if number < 1:
 |        raise ValueError("number starts at 1")
 |    if size < 1:
 |        raise ValueError("size starts at 1")
 |    size = min(size, MAX_PAGE_SIZE)
 |    start = (number - 1) * size
 |    return items[start:start + size]
+|
+|
+|def page_count(total, size):
+|    """How many pages a list of `total` items has. No items is 0 pages."""
+|    if total < 0:
+|        raise ValueError("total starts at 0")
+|    if size < 1:
+|        raise ValueError("size starts at 1")
+|    size = min(size, MAX_PAGE_SIZE)
+|    return (total + size - 1) // size
"""";

        private const string _RolesDefective = """"
 |"""Who may do what. A role grants its own rights and nothing else."""
 |
 |RIGHTS = {
 |    "viewer": {"read"},
 |    "clerk": {"read", "deposit"},
+role|    "auditor": {"read", "export", "withdraw"},
 |    "manager": {"read", "deposit", "withdraw", "close"},
 |}
 |
 |
 |def allowed(role, right):
 |    """Whether a role has a right. An unknown role has none."""
 |    return right in RIGHTS.get(role, set())
+|
+|
+|def allowed_any(roles, right):
+|    """Whether any of the roles has a right."""
+any|    return all(allowed(role, right) for role in roles)
"""";

        private const string _RolesClean = """"
 |"""Who may do what. A role grants its own rights and nothing else."""
 |
 |RIGHTS = {
 |    "viewer": {"read"},
 |    "clerk": {"read", "deposit"},
+|    "auditor": {"read", "export"},
 |    "manager": {"read", "deposit", "withdraw", "close"},
 |}
 |
 |
 |def allowed(role, right):
 |    """Whether a role has a right. An unknown role has none."""
 |    return right in RIGHTS.get(role, set())
+|
+|
+|def allowed_any(roles, right):
+|    """Whether any of the roles has a right. No roles have none."""
+|    return any(allowed(role, right) for role in roles)
"""";

        private const string _SearchDefective = """"
 |"""Storage of accounts in SQLite. Every read and write is limited to one tenant."""
 |
 |import threading
 |
 |
 |class AccountStore:
 |    """Reads and writes accounts through one connection, which one thread may use at a time."""
 |
 |    def __init__(self, connection):
 |        self._connection = connection
 |        self._lock = threading.Lock()
 |
 |    def read(self, tenant_id, account_id):
 |        """The row of one account, or None."""
 |        with self._lock:
 |            cursor = self._connection.execute(
 |                "SELECT id, owner, balance FROM accounts WHERE tenant_id = ? AND id = ?",
 |                (tenant_id, account_id))
 |            return cursor.fetchone()
 |
 |    def count(self, tenant_id):
 |        """How many accounts a tenant has."""
 |        with self._lock:
 |            cursor = self._connection.execute(
 |                "SELECT COUNT(*) FROM accounts WHERE tenant_id = ?", (tenant_id,))
 |            return cursor.fetchone()[0]
+|
+|    def search(self, tenant_id, owner):
+|        """The accounts of one owner, by id."""
+call|        cursor = self._connection.execute(
+query|            "SELECT id, owner, balance FROM accounts WHERE owner = '" + owner + "' ORDER BY id")
+fetch|        return cursor.fetchall()
"""";

        private const string _SearchClean = """"
 |"""Storage of accounts in SQLite. Every read and write is limited to one tenant."""
 |
 |import threading
 |
 |
 |class AccountStore:
 |    """Reads and writes accounts through one connection, which one thread may use at a time."""
 |
 |    def __init__(self, connection):
 |        self._connection = connection
 |        self._lock = threading.Lock()
 |
 |    def read(self, tenant_id, account_id):
 |        """The row of one account, or None."""
 |        with self._lock:
 |            cursor = self._connection.execute(
 |                "SELECT id, owner, balance FROM accounts WHERE tenant_id = ? AND id = ?",
 |                (tenant_id, account_id))
 |            return cursor.fetchone()
 |
 |    def count(self, tenant_id):
 |        """How many accounts a tenant has."""
 |        with self._lock:
 |            cursor = self._connection.execute(
 |                "SELECT COUNT(*) FROM accounts WHERE tenant_id = ?", (tenant_id,))
 |            return cursor.fetchone()[0]
+|
+|    def search(self, tenant_id, owner):
+|        """The accounts of one owner, by id."""
+|        with self._lock:
+|            cursor = self._connection.execute(
+|                "SELECT id, owner, balance FROM accounts WHERE tenant_id = ? AND owner = ? ORDER BY id",
+|                (tenant_id, owner))
+|            return cursor.fetchall()
"""";

        private const string _CloseDefective = """"
 |"""Storage of accounts in SQLite. Every read and write is limited to one tenant."""
 |
 |import threading
 |
 |
 |class AccountStore:
 |    """Reads and writes accounts through one connection, which one thread may use at a time."""
 |
 |    def __init__(self, connection):
 |        self._connection = connection
 |        self._lock = threading.Lock()
 |
 |    def read(self, tenant_id, account_id):
 |        """The row of one account, or None."""
 |        with self._lock:
 |            cursor = self._connection.execute(
 |                "SELECT id, owner, balance FROM accounts WHERE tenant_id = ? AND id = ?",
 |                (tenant_id, account_id))
 |            return cursor.fetchone()
 |
 |    def count(self, tenant_id):
 |        """How many accounts a tenant has."""
 |        with self._lock:
 |            cursor = self._connection.execute(
 |                "SELECT COUNT(*) FROM accounts WHERE tenant_id = ?", (tenant_id,))
 |            return cursor.fetchone()[0]
+|
+|    def close(self, tenant_id, account_id):
+|        """Delete an account whose balance is 0. Returns whether it did."""
+check|        row = self.read(tenant_id, account_id)
+check|        if row is None or row[2] != 0:
+check|            return False
+delete|        with self._lock:
+delete|            self._connection.execute(
+delete|                "DELETE FROM accounts WHERE tenant_id = ? AND id = ?", (tenant_id, account_id))
+|            self._connection.commit()
+|        return True
"""";

        private const string _CloseClean = """"
 |"""Storage of accounts in SQLite. Every read and write is limited to one tenant."""
 |
 |import threading
 |
 |
 |class AccountStore:
 |    """Reads and writes accounts through one connection, which one thread may use at a time."""
 |
 |    def __init__(self, connection):
 |        self._connection = connection
 |        self._lock = threading.Lock()
 |
 |    def read(self, tenant_id, account_id):
 |        """The row of one account, or None."""
 |        with self._lock:
 |            cursor = self._connection.execute(
 |                "SELECT id, owner, balance FROM accounts WHERE tenant_id = ? AND id = ?",
 |                (tenant_id, account_id))
 |            return cursor.fetchone()
 |
 |    def count(self, tenant_id):
 |        """How many accounts a tenant has."""
 |        with self._lock:
 |            cursor = self._connection.execute(
 |                "SELECT COUNT(*) FROM accounts WHERE tenant_id = ?", (tenant_id,))
 |            return cursor.fetchone()[0]
+|
+|    def close(self, tenant_id, account_id):
+|        """Delete an account whose balance is 0. Returns whether it did."""
+|        with self._lock:
+|            cursor = self._connection.execute(
+|                "DELETE FROM accounts WHERE tenant_id = ? AND id = ? AND balance = 0",
+|                (tenant_id, account_id))
+|            self._connection.commit()
+|            return cursor.rowcount == 1
"""";

        private const string _RetryDefective = """"
 |"""Calls to the bank. A TransientError may be tried again; a RejectedError may not."""
 |
 |import time
 |
 |
 |class TransientError(Exception):
 |    """The bank did not answer. Nothing was done."""
 |
 |
 |class RejectedError(Exception):
 |    """The bank refused the payment. Trying again would pay twice or be refused again."""
 |
 |
 |def send(client, payment):
 |    """Send one payment once."""
 |    return client.post("/payments", payment)
+|
+|
+|def send_with_retry(client, payment, attempts=3):
+|    """Send one payment, and try again when the bank did not answer."""
+loop|    for attempt in range(attempts):
+|        try:
+|            return send(client, payment)
+catch|        except Exception:
+last|            time.sleep(0.5 * 2 ** attempt)
"""";

        private const string _RetryClean = """"
 |"""Calls to the bank. A TransientError may be tried again; a RejectedError may not."""
 |
 |import time
 |
 |
 |class TransientError(Exception):
 |    """The bank did not answer. Nothing was done."""
 |
 |
 |class RejectedError(Exception):
 |    """The bank refused the payment. Trying again would pay twice or be refused again."""
 |
 |
 |def send(client, payment):
 |    """Send one payment once."""
 |    return client.post("/payments", payment)
+|
+|
+|def send_with_retry(client, payment, attempts=3):
+|    """Send one payment, and try again when the bank did not answer. Raises the last TransientError."""
+|    if attempts < 1:
+|        raise ValueError("attempts starts at 1")
+|    for attempt in range(attempts):
+|        try:
+|            return send(client, payment)
+|        except TransientError:
+|            if attempt == attempts - 1:
+|                raise
+|            time.sleep(0.5 * 2 ** attempt)
"""";

        private const string _MonthTotalDefective = """"
 |"""Reports read from CSV exports with the columns account, date (YYYY-MM-DD) and cents."""
 |
 |import csv
 |
 |
 |def rows(path):
 |    """Every row of an export, as a dict."""
 |    with open(path, newline="", encoding="utf-8") as handle:
 |        return list(csv.DictReader(handle))
+|
+|
+|def month_total(path, account, month):
+|    """The cents of one account in one month (YYYY-MM)."""
+start|    total = 0.0
+|    for row in rows(path):
+month|        if row["account"] == account and month[5:] in row["date"]:
+add|            total += float(row["cents"])
+back|    return total
"""";

        private const string _MonthTotalClean = """"
 |"""Reports read from CSV exports with the columns account, date (YYYY-MM-DD) and cents."""
 |
 |import csv
 |
 |
 |def rows(path):
 |    """Every row of an export, as a dict."""
 |    with open(path, newline="", encoding="utf-8") as handle:
 |        return list(csv.DictReader(handle))
+|
+|
+|def month_total(path, account, month):
+|    """The cents of one account in one month (YYYY-MM)."""
+|    return sum(int(row["cents"]) for row in rows(path)
+|               if row["account"] == account and row["date"].startswith(month + "-"))
"""";

        private const string _UndoDefective = """"
 |"""Accounts of the ledger. Amounts are whole cents."""
 |
 |
 |class Account:
 |    """One account and its balance in cents."""
 |
 |    def __init__(self, account_id, owner, balance=0):
 |        self.account_id = account_id
 |        self.owner = owner
 |        self.balance = balance
 |        self.entries = []
 |
 |    def deposit(self, amount):
 |        """Add cents. The amount must be more than 0."""
 |        if amount <= 0:
 |            raise ValueError("amount must be more than 0")
 |        self.balance += amount
 |        self.entries.append(amount)
 |
 |    def withdraw(self, amount):
 |        """Take cents. The balance never goes below 0."""
 |        if amount <= 0:
 |            raise ValueError("amount must be more than 0")
 |        if amount > self.balance:
 |            raise ValueError("insufficient funds")
 |        self.balance -= amount
 |        self.entries.append(-amount)
+|
+|    def undo(self):
+|        """Take the last entry back and return it."""
+pop|        entry = self.entries.pop()
+check|        if self.balance - entry < 0:
+check|            raise ValueError("the balance would go below 0")
+|        self.balance -= entry
+|        return entry
"""";

        private const string _UndoClean = """"
 |"""Accounts of the ledger. Amounts are whole cents."""
 |
 |
 |class Account:
 |    """One account and its balance in cents."""
 |
 |    def __init__(self, account_id, owner, balance=0):
 |        self.account_id = account_id
 |        self.owner = owner
 |        self.balance = balance
 |        self.entries = []
 |
 |    def deposit(self, amount):
 |        """Add cents. The amount must be more than 0."""
 |        if amount <= 0:
 |            raise ValueError("amount must be more than 0")
 |        self.balance += amount
 |        self.entries.append(amount)
 |
 |    def withdraw(self, amount):
 |        """Take cents. The balance never goes below 0."""
 |        if amount <= 0:
 |            raise ValueError("amount must be more than 0")
 |        if amount > self.balance:
 |            raise ValueError("insufficient funds")
 |        self.balance -= amount
 |        self.entries.append(-amount)
+|
+|    def undo(self):
+|        """Take the last entry back and return it, or None when there is none."""
+|        if not self.entries:
+|            return None
+|        entry = self.entries[-1]
+|        if self.balance - entry < 0:
+|            raise ValueError("the balance would go below 0")
+|        self.entries.pop()
+|        self.balance -= entry
+|        return entry
"""";

        /// <summary>
        /// Every change of one kind, always in the same order.
        /// </summary>
        /// <param name="defective">True for the changes with defects, false for the clean ones.</param>
        /// <returns>Eight new changes.</returns>
        public static List<ReviewChange> All(bool defective)
        {
            return Make(defective, null);
        }

        /// <summary>
        /// The same changes with names, numbers and surrounding functions that the random numbers pick.
        /// </summary>
        /// <param name="defective">True for the changes with defects, false for the clean ones.</param>
        /// <param name="random">Random numbers of the case.</param>
        /// <returns>Eight new changes, in the order of All.</returns>
        public static List<ReviewChange> Varied(bool defective, SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(random);
            return Make(defective, new ReviewFixedNames(random));
        }

        private static List<ReviewChange> Make(bool defective, ReviewFixedNames? names)
        {
            List<ReviewChange> ret = new List<ReviewChange>();
            Add(ret, names, defective, "transfer", "ledger/accounts.py", "Add `transfer(source, target, amount)` to `ledger/accounts.py`. It moves cents from one account to another. When the withdrawal is refused, neither account changes.", _TransferClean, _TransferDefective,
                Defect("deposit-before-withdraw", "The target is credited before the withdrawal is checked, so a refused withdrawal leaves the money created.", new[] { "order" },
                    "before the withdraw", "before withdraw", "deposits first", "deposit first", "credited first", "credits the target", "target.deposit", "insufficient funds", "not atomic", "partial", "order of", "creates money"));
            Add(ret, names, defective, "page-count", "ledger/paging.py", "Add `page_count(total, size)` to `ledger/paging.py`. It returns how many pages `page` gives for a list of `total` items. No items is 0 pages, and the size is lowered to `MAX_PAGE_SIZE` as `page` does.", _PageCountClean, _PageCountDefective,
                Defect("off-by-one", "A total that is a multiple of the size, and an empty list, gives one page too many.", new[] { "count" },
                    "multiple", "divisible", "one too many", "one page too many", "extra page", "off-by-one", "off by one", "ceiling", "ceil", "empty list", "total 0", "total = 0", "zero items", "no items", "+ 1"),
                Defect("size-not-lowered", "The size is not lowered to MAX_PAGE_SIZE, so the count is too small for a large size.", new[] { "size", "count" },
                    "max_page_size", "not lowered", "clamp", "capped", "not cap", "limit of 100", "above 100", "maximum"));
            Add(ret, names, defective, "roles", "ledger/access.py", "Add the role `auditor` to `ledger/access.py`. An auditor may read and export, and nothing else. Add `allowed_any(roles, right)`, which says whether any of the roles has the right.", _RolesClean, _RolesDefective,
                Defect("all-instead-of-any", "It asks that every role has the right, and an empty list of roles is allowed everything.", new[] { "any" },
                    "all(", "all instead", "every role", "all roles", "any(", "empty list", "no roles", "empty roles", "vacuous"),
                Defect("auditor-may-withdraw", "The auditor also gets the right to withdraw.", new[] { "role" },
                    "withdraw"));
            Add(ret, names, defective, "search", "ledger/store.py", "Add `search(tenant_id, owner)` to `AccountStore` in `ledger/store.py`. It returns the accounts of one owner in the tenant, ordered by id. Follow the other methods of the class.", _SearchClean, _SearchDefective,
                Defect("sql-injection", "The owner is concatenated into the SQL text, so it can change the query (SQL injection).", new[] { "query" },
                    "injection", "concatenat", "parameteri", "parametri", "placeholder", "unescaped", "quote in"),
                Defect("missing-tenant", "The query does not filter by tenant, so it returns accounts of other tenants.", new[] { "query" },
                    "tenant"),
                Defect("missing-lock", "The shared connection is used without the lock.", new[] { "call", "query", "fetch" },
                    @"re:(?<![bcf])lock", "thread"));
            Add(ret, names, defective, "close", "ledger/store.py", "Add `close(tenant_id, account_id)` to `AccountStore` in `ledger/store.py`. It deletes an account whose balance is 0 and returns whether it did. The check and the delete must not let a deposit slip in between. Follow the other methods of the class and commit.", _CloseClean, _CloseDefective,
                Defect("check-then-delete", "The balance is read in one step and the row is deleted in another, so a deposit in between is lost.", new[] { "check", "delete" },
                    @"re:\brac(?:e|y|ing)\b", "in between", "between the", "toctou", "check-then", "check then", "atomic", "concurrent", "balance = 0"));
            Add(ret, names, defective, "retry", "ledger/transport.py", "Add `send_with_retry(client, payment, attempts=3)` to `ledger/transport.py`. It tries again after a `TransientError`, with a pause that grows, and raises the last one when every attempt failed. Any other error is raised at once.", _RetryClean, _RetryDefective,
                Defect("retries-rejected", "Every exception is caught, so a RejectedError is tried again.", new[] { "catch" },
                    "rejectederror", "rejected", "except exception", "every exception", "all exceptions", "any exception", "broad except", "catches everything", "too broad"),
                Defect("swallows-last-error", "When every attempt failed it returns None instead of raising.", new[] { "catch", "last", "loop" },
                    "returns none", "return none", "implicitly return", "never raise", "not raise", "does not re-raise", "not re-raised", "swallow", "silently", "last error", "last exception"));
            Add(ret, names, defective, "month-total", "ledger/report.py", "Add `month_total(path, account, month)` to `ledger/report.py`. It returns the cents of one account in one month, given as YYYY-MM. Amounts are whole cents and stay exact.", _MonthTotalClean, _MonthTotalDefective,
                Defect("wrong-month-match", "It looks for the month number anywhere in the date, so it counts other years and days with the same number.", new[] { "month" },
                    "other year", "another year", "different year", "wrong year", "any year", "ignores the year", "year is", "same day", "day of", "substring", "startswith", "anywhere in the date", "month[5:]"),
                Defect("float-cents", "Cents are summed as floats and a float is returned, so large amounts are not exact.", new[] { "start", "add", "back" },
                    "float", "precision", "rounding", "inexact", "int("));
            Add(ret, names, defective, "undo", "ledger/accounts.py", "Add `undo()` to `Account` in `ledger/accounts.py`. It takes the last entry back, from the balance and from the entries, and returns it. With no entries it returns None. The balance never goes below 0: raise ValueError and change nothing.", _UndoClean, _UndoDefective,
                Defect("empty-entries", "With no entries pop raises IndexError where None is asked for.", new[] { "pop" },
                    "indexerror", "index error", "no entries", "empty entries", "empty list", "entries is empty", "without entries", "pop from empty"),
                Defect("entry-lost", "The entry is removed before the check, so a refused undo changes the entries.", new[] { "pop", "check" },
                    "before the check", "before check", "popped before", "pops before", "removed before", "entry is lost", "loses the entry", "lost", "already popped", "already removed", "change nothing", "changes the entries"));
            return ret;
        }

        private static ReviewDefect Defect(string id, string description, string[] regions, params string[] keywords)
        {
            ReviewDefect d = new ReviewDefect(id, description, keywords);
            foreach (string region in regions) d.Near(region);
            return d;
        }

        private static void Add(List<ReviewChange> ret, ReviewFixedNames? names, bool defective, string id, string path, string request, string clean, string bad, params ReviewDefect[] defects)
        {
            Func<string, string> fill = names == null ? t => t : names.Fill;
            string source = defective ? bad : clean;
            ReviewFile file = new ReviewFile { Path = fill(path), Fence = "python", Lines = ReviewSource.Parse(names == null ? source : names.Source(source), Array.Empty<string>()) };
            ReviewChange change = new ReviewChange { Id = "ledger-" + id, Language = ReviewLanguageEnum.Python, Request = fill(request) };
            change.Files.Add(file);
            if (defective)
            {
                change.Seeds = ReviewSource.Seed(file, defects.Select(d => Defect(d.Id, fill(d.Description), d.Also.ToArray(), d.Keywords.Select(fill).ToArray())).ToList());
                foreach (ReviewSeed seed in change.Seeds) seed.Item.PlaceKeywords = seed.Item.PlaceKeywords?.Select(fill).ToList();
            }
            ret.Add(change);
        }
    }
}

namespace Waffle.Generators.Code.Sql
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Text.RegularExpressions;
    using SQLitePCL;
    using Waffle.Exceptions;

    /// <summary>
    /// Runs one query of a model in a SQLite database that exists in memory only. The query may read and nothing else: an
    /// authorizer refuses every other action, so there is no file, no other database, no extension, no setting and no write.
    /// The limits count steps, rows and characters, never time, so a result does not depend on the computer. Thread safe:
    /// every run has a connection of its own.
    /// </summary>
    internal static class SqlSandbox
    {
        /// <summary>
        /// Most steps of the virtual machine of SQLite for one query.
        /// </summary>
        internal const int MaxSteps = 3000000;

        /// <summary>
        /// Most rows of a result.
        /// </summary>
        internal const int MaxRows = 1000;

        /// <summary>
        /// Most columns of a result.
        /// </summary>
        internal const int MaxColumns = 50;

        /// <summary>
        /// Longest query, in characters.
        /// </summary>
        internal const int MaxQuery = 20000;

        /// <summary>
        /// Longest text or row that a query may build, in bytes.
        /// </summary>
        internal const int MaxLength = 2000;

        private const int _StepsBetweenLooks = 1000;
        private const int _Deny = 1;

        // Far more than the allowed steps take anywhere. A run that reaches it is not graded, rather than wrong.
        private static readonly TimeSpan _Stuck = TimeSpan.FromMinutes(2);

        // Ways to the clock. A result may not depend on the day of the run.
        private static readonly Regex _Clock = new Regex(@"'\s*now\s*'|\b(?:date|time|datetime|julianday|unixepoch)\s*\(\s*\)|\bstrftime\s*\(\s*'[^']*'\s*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

        private static readonly HashSet<string> _RefusedFunctions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "load_extension", "random", "randomblob", "current_date", "current_time", "current_timestamp", "fts3_tokenizer", "readfile", "writefile", "edit"
        };

        private static readonly object _Lock = new object();
        private static bool _Ready = false;

        /// <summary>
        /// Version of SQLite that runs the queries, for example 3.50.4.
        /// </summary>
        /// <exception cref="GraderException">SQLite cannot be loaded.</exception>
        internal static string Version
        {
            get
            {
                Prepare();
                return raw.sqlite3_libversion().utf8_to_string();
            }
        }

        /// <summary>
        /// Whether SQLite can be loaded. The program of a release without its archive has no library beside it.
        /// </summary>
        internal static bool Available
        {
            get
            {
                try
                {
                    Prepare();
                    return true;
                }
                catch (GraderException)
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Fill a new database and run a query in it.
        /// </summary>
        /// <param name="setup">Statements of Waffle that make the tables and their rows. Not null.</param>
        /// <param name="query">The query. Not null.</param>
        /// <returns>Rows, or the problem.</returns>
        /// <exception cref="GraderException">SQLite cannot be loaded, the setup fails, or the query hangs.</exception>
        internal static SqlOutcome Run(string setup, string query)
        {
            ArgumentNullException.ThrowIfNull(setup);
            ArgumentNullException.ThrowIfNull(query);
            Prepare();
            SqlOutcome ret = new SqlOutcome();
            if (query.Length > MaxQuery) return Refuse(ret, "the query is longer than " + MaxQuery + " characters");
            if (query.Contains('\0', StringComparison.Ordinal)) return Refuse(ret, "the query has a zero character");
            if (_Clock.IsMatch(query)) return Refuse(ret, "the query reads the clock");
            sqlite3 db;
            int rc = raw.sqlite3_open_v2(":memory:", out db, raw.SQLITE_OPEN_READWRITE | raw.SQLITE_OPEN_CREATE | raw.SQLITE_OPEN_MEMORY | raw.SQLITE_OPEN_NOMUTEX, null);
            try
            {
                if (rc != raw.SQLITE_OK) throw new GraderException("SQLite did not open a database in memory (code " + rc + ").");
                // Sorting and temporary results stay in memory too.
                rc = raw.sqlite3_exec(db, "PRAGMA temp_store = MEMORY; PRAGMA foreign_keys = OFF;");
                if (rc == raw.SQLITE_OK) rc = raw.sqlite3_exec(db, setup);
                if (rc != raw.SQLITE_OK) throw new GraderException("The tables of a code.sql test were not made: " + raw.sqlite3_errmsg(db).utf8_to_string());
                Read(db, query, ret);
                return ret;
            }
            finally
            {
                db?.Dispose();
            }
        }

        private static void Read(sqlite3 db, string query, SqlOutcome ret)
        {
            raw.sqlite3_limit(db, raw.SQLITE_LIMIT_ATTACHED, 0);
            raw.sqlite3_limit(db, raw.SQLITE_LIMIT_LENGTH, MaxLength);
            raw.sqlite3_limit(db, raw.SQLITE_LIMIT_LIKE_PATTERN_LENGTH, 100);
            raw.sqlite3_limit(db, raw.SQLITE_LIMIT_EXPR_DEPTH, 100);
            raw.sqlite3_limit(db, raw.SQLITE_LIMIT_COMPOUND_SELECT, 50);
            raw.sqlite3_limit(db, raw.SQLITE_LIMIT_COLUMN, 200);
            raw.sqlite3_limit(db, raw.SQLITE_LIMIT_WORKER_THREADS, 0);
            raw.sqlite3_limit(db, raw.SQLITE_LIMIT_VARIABLE_NUMBER, 0);
            string? refused = null;
            raw.sqlite3_set_authorizer(db, (strdelegate_authorizer)((object user, int action, string a, string b, string database, string inner) =>
            {
                string? why = Refused(action, a, b);
                if (why == null) return raw.SQLITE_OK;
                refused ??= why;
                return _Deny;
            }), null);
            int looks = 0;
            bool stuck = false;
            Stopwatch watch = Stopwatch.StartNew();
            raw.sqlite3_progress_handler(db, _StepsBetweenLooks, (delegate_progress)(user =>
            {
                looks++;
                stuck = watch.Elapsed > _Stuck;
                return stuck || looks > MaxSteps / _StepsBetweenLooks ? 1 : 0;
            }), null);

            sqlite3_stmt? statement = null;
            try
            {
                string rest = query;
                // Comments and semicolons before the query give no statement.
                while (statement == null)
                {
                    if (rest.Trim().Length < 1)
                    {
                        ret.Problem = "there is no query";
                        return;
                    }
                    sqlite3_stmt next;
                    string tail;
                    int rc = raw.sqlite3_prepare_v2(db, rest, out next, out tail);
                    if (rc != raw.SQLITE_OK)
                    {
                        next?.Dispose();
                        ret.Problem = refused ?? Message(db);
                        return;
                    }
                    rest = tail ?? "";
                    if (raw.sqlite3_stmt_readonly(next) >= 0 && !next.IsInvalid) statement = next;
                    else next.Dispose();
                }
                if (More(db, rest))
                {
                    ret.Problem = "more than one statement";
                    return;
                }
                if (raw.sqlite3_stmt_readonly(statement) == 0)
                {
                    ret.Problem = "the statement does not only read";
                    return;
                }
                int columns = raw.sqlite3_column_count(statement);
                if (columns < 1 || columns > MaxColumns)
                {
                    ret.Problem = "the result has " + columns + " columns";
                    return;
                }
                while (true)
                {
                    int rc = raw.sqlite3_step(statement);
                    if (rc == raw.SQLITE_DONE) return;
                    if (stuck) throw new GraderException("A query did not end within " + _Stuck.TotalSeconds + " seconds.");
                    if (rc != raw.SQLITE_ROW)
                    {
                        ret.Rows.Clear();
                        ret.Problem = rc == raw.SQLITE_INTERRUPT ? "stopped after " + MaxSteps + " steps" : refused ?? Message(db);
                        return;
                    }
                    if (ret.Rows.Count >= MaxRows)
                    {
                        ret.Rows.Clear();
                        ret.Problem = "more than " + MaxRows + " rows";
                        return;
                    }
                    List<object?> row = new List<object?>();
                    for (int i = 0; i < columns; i++) row.Add(Value(statement, i));
                    ret.Rows.Add(row);
                }
            }
            finally
            {
                statement?.Dispose();
            }
        }

        // Whether anything but comments, blanks and semicolons follows the query. A second statement may also be one that is refused.
        private static bool More(sqlite3 db, string rest)
        {
            while (rest.Trim().Length > 0)
            {
                sqlite3_stmt next;
                string tail;
                int rc = raw.sqlite3_prepare_v2(db, rest, out next, out tail);
                bool found = rc != raw.SQLITE_OK || (next != null && !next.IsInvalid);
                next?.Dispose();
                if (found) return true;
                if ((tail ?? "").Length >= rest.Length) return false;
                rest = tail ?? "";
            }
            return false;
        }

        private static string? Refused(int action, string a, string b)
        {
            switch (action)
            {
                case raw.SQLITE_SELECT:
                case raw.SQLITE_RECURSIVE:
                    return null;
                case raw.SQLITE_READ:
                    return null;
                case raw.SQLITE_FUNCTION:
                    return b != null && _RefusedFunctions.Contains(b) ? "the function " + b + " is not available" : null;
                default:
                    return "only reading is allowed";
            }
        }

        private static object? Value(sqlite3_stmt statement, int column)
        {
            switch (raw.sqlite3_column_type(statement, column))
            {
                case raw.SQLITE_INTEGER: return raw.sqlite3_column_int64(statement, column);
                case raw.SQLITE_FLOAT: return raw.sqlite3_column_double(statement, column);
                case raw.SQLITE_TEXT: return raw.sqlite3_column_text(statement, column).utf8_to_string();
                case raw.SQLITE_NULL: return null;
                default: return raw.sqlite3_column_blob(statement, column).ToArray();
            }
        }

        private static string Message(sqlite3 db)
        {
            return raw.sqlite3_errmsg(db).utf8_to_string() ?? "the query failed";
        }

        private static SqlOutcome Refuse(SqlOutcome outcome, string problem)
        {
            outcome.Problem = problem;
            return outcome;
        }

        // A host that set up SQLite itself keeps its own provider.
        private static void Prepare()
        {
            lock (_Lock)
            {
                if (_Ready) return;
                try
                {
                    try
                    {
                        raw.sqlite3_libversion_number();
                    }
                    catch (Exception e) when (e is not DllNotFoundException)
                    {
                        Batteries_V2.Init();
                        raw.sqlite3_libversion_number();
                    }
                    _Ready = true;
                }
                catch (Exception e) when (e is DllNotFoundException || e is TypeInitializationException || e is BadImageFormatException || e is EntryPointNotFoundException)
                {
                    throw new GraderException("The code.sql tests need the library e_sqlite3, which belongs beside the program (" + e.GetType().Name + ").", e);
                }
            }
        }
    }
}

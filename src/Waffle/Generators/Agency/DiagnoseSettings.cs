namespace Waffle.Generators.Agency
{
    using System.Collections.Generic;

    /// <summary>
    /// The settings that agency.diagnose draws from. Every symptom shows a number that follows from the value, mostly in
    /// another unit, and never the name of the setting. Thread safe (immutable).
    /// </summary>
    internal static class DiagnoseSettings
    {
        internal static readonly IReadOnlyList<DiagnoseSetting> All = new List<DiagnoseSetting>
        {
            new DiagnoseSetting("response_deadline_ms", "Time after which an answer that is still being sent is cut off, in milliseconds.",
                "Large downloads from {service} break off after {seen} seconds.", 1, 1000, 0, new List<int> { 45000, 60000, 90000, 120000 }, new List<int> { 4000, 6000, 8000, 12000 }),
            new DiagnoseSetting("idle_close_s", "Time after which a connection without any traffic is closed, in seconds.",
                "{service} hangs up on clients that have been quiet for {seen} minutes.", 1, 60, 0, new List<int> { 900, 1200, 1800, 2700 }, new List<int> { 120, 180, 240, 300 }),
            new DiagnoseSetting("body_limit_kb", "Largest request body that is accepted, in KB. 1 MB is 1024 KB.",
                "{service} refuses to take files of more than {seen} MB.", 1, 1024, 0, new List<int> { 20480, 25600, 40960, 51200 }, new List<int> { 2048, 3072, 4096, 5120 }),
            new DiagnoseSetting("answer_cache_s", "How long an answer is stored and given out again without asking the database, in seconds.",
                "Somebody corrected a record, and {service} went on showing the old one for {seen} hours.", 1, 3600, 0, new List<int> { 30, 60, 120, 300 }, new List<int> { 7200, 10800, 14400, 21600 }),
            new DiagnoseSetting("sign_in_h", "How long a sign-in stays valid, in hours.",
                "People have to enter their password in {service} again every {seen} minutes.", 60, 1, 0, new List<int> { 10, 12, 24, 48 }, new List<int> { 1, 2, 3 }),
            new DiagnoseSetting("extra_attempts", "How often a failed call to another service is repeated after the first attempt.",
                "When another service is down, the log shows {seen} attempts for every single call that {service} makes.", 1, 1, 1, new List<int> { 2, 3, 4, 5 }, new List<int> { 11, 14, 19, 24 }),
            new DiagnoseSetting("waiting_jobs", "How many jobs may wait in line. Further jobs are turned away.",
                "{service} turns new jobs away as soon as {seen} of them are in line.", 1, 1, 0, new List<int> { 400, 600, 800, 1500 }, new List<int> { 8, 15, 20, 25 }),
            new DiagnoseSetting("client_calls_per_s", "Requests that one client may send per second. Further requests are answered with status 429.",
                "Clients of {service} get status 429 once they send more than {seen} requests in a minute.", 60, 1, 0, new List<int> { 40, 50, 80, 100 }, new List<int> { 2, 3, 4, 5 }),
            new DiagnoseSetting("log_age_h", "Age at which log files are deleted, in hours.",
                "We wanted to look into an older incident, but the logs of {service} only go back {seen} days.", 1, 24, 0, new List<int> { 720, 1440, 2160, 4320 }, new List<int> { 48, 72, 96, 120 }),
            new DiagnoseSetting("rows_per_write", "How many records are written to the database in one go.",
                "The import of {service} takes all night. The database shows that it stores only {seen} records at a time.", 1, 1, 0, new List<int> { 200, 250, 400, 500 }, new List<int> { 2, 4, 5, 8 }),
            new DiagnoseSetting("look_for_work_ms", "Pause between two looks for new work, in milliseconds.",
                "New orders lie around for up to {seen} minutes before {service} starts on them.", 1, 60000, 0, new List<int> { 2000, 5000, 10000, 15000 }, new List<int> { 600000, 900000, 1200000, 1800000 }),
            new DiagnoseSetting("row_lock_ms", "How long to wait for a record that somebody else has locked before giving up, in milliseconds.",
                "When two people edit the same record, {service} gives up on the second one after {seen} seconds instead of waiting for its turn.", 1, 1000, 0, new List<int> { 15000, 20000, 25000, 40000 }, new List<int> { 2000, 3000, 4000 }),
            new DiagnoseSetting("stop_grace_ms", "How long a stopping instance may go on with requests it has started, in milliseconds.",
                "Whenever {service} is restarted, requests that need more than {seen} seconds are lost.", 1, 1000, 0, new List<int> { 50000, 75000, 100000, 150000 }, new List<int> { 5000, 7000, 9000 }),
            new DiagnoseSetting("parallel_jobs", "How many jobs run at the same time.",
                "{service} never works on more than {seen} jobs at once, although the machines are bored.", 1, 1, 0, new List<int> { 12, 16, 24, 32 }, new List<int> { 2, 3, 4 })
        };
    }
}

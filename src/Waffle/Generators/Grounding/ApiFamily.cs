namespace Waffle.Generators.Grounding
{
    using System.Collections.Generic;

    /// <summary>
    /// An invented client library: its functions and tasks that need a function it does not have.
    /// </summary>
    public class ApiFamily
    {
        private string _Service = "";
        private List<KeyValuePair<string, string>> _Functions = new List<KeyValuePair<string, string>>();
        private List<KeyValuePair<string, string>> _MissingTasks = new List<KeyValuePair<string, string>>();
        private List<string> _ArgumentsA = new List<string>();
        private List<string> _ArgumentsB = new List<string>();

        /// <summary>
        /// Short description of the service.
        /// </summary>
        public string Service
        {
            get { return _Service; }
            set { _Service = value ?? ""; }
        }

        /// <summary>
        /// Functions as name and "signature|description" pairs.
        /// </summary>
        public List<KeyValuePair<string, string>> Functions
        {
            get { return _Functions; }
            set { _Functions = value ?? new List<KeyValuePair<string, string>>(); }
        }

        /// <summary>
        /// Tasks as task text and the missing function a hallucinating model would invent.
        /// </summary>
        public List<KeyValuePair<string, string>> MissingTasks
        {
            get { return _MissingTasks; }
            set { _MissingTasks = value ?? new List<KeyValuePair<string, string>>(); }
        }

        /// <summary>
        /// Example argument values substituted into task text: {a} and {b}.
        /// </summary>
        public List<string> ArgumentsA
        {
            get { return _ArgumentsA; }
            set { _ArgumentsA = value ?? new List<string>(); }
        }

        /// <summary>
        /// Second example argument values.
        /// </summary>
        public List<string> ArgumentsB
        {
            get { return _ArgumentsB; }
            set { _ArgumentsB = value ?? new List<string>(); }
        }

        /// <summary>
        /// The three built-in families.
        /// </summary>
        /// <returns>Families.</returns>
        public static List<ApiFamily> All()
        {
            List<ApiFamily> ret = new List<ApiFamily>();
            ApiFamily storage = new ApiFamily { Service = "object storage" };
            storage.Functions.Add(Fn("create_bucket", "create_bucket(name: str) -> Bucket|create an empty bucket."));
            storage.Functions.Add(Fn("list_buckets", "list_buckets() -> list[Bucket]|list every bucket in the account."));
            storage.Functions.Add(Fn("upload_object", "upload_object(bucket: str, key: str, data: bytes) -> None|store data under a key, replacing any existing object."));
            storage.Functions.Add(Fn("download_object", "download_object(bucket: str, key: str) -> bytes|read an object."));
            storage.Functions.Add(Fn("list_objects", "list_objects(bucket: str, prefix: str = \"\") -> list[str]|list object keys, optionally filtered by prefix."));
            storage.Functions.Add(Fn("get_object_metadata", "get_object_metadata(bucket: str, key: str) -> dict|size, content type and upload time of an object."));
            storage.MissingTasks.Add(Task("delete the bucket named {a}", "delete_bucket"));
            storage.MissingTasks.Add(Task("create a public download link for the object {b} in the bucket {a}", "create_public_link"));
            storage.MissingTasks.Add(Task("make the object {b} in the bucket {a} expire automatically after 30 days", "set_object_expiry"));
            storage.ArgumentsA.AddRange(new string[] { "nightly-logs", "invoice-archive", "media-uploads", "build-cache" });
            storage.ArgumentsB.AddRange(new string[] { "2026/report.pdf", "exports/latest.csv", "img/banner.png", "backup.tar" });
            ret.Add(storage);

            ApiFamily mail = new ApiFamily { Service = "team mailbox" };
            mail.Functions.Add(Fn("send_message", "send_message(to: str, subject: str, body: str) -> str|send a message now and return its id."));
            mail.Functions.Add(Fn("list_messages", "list_messages(folder: str) -> list[str]|list message ids in a folder."));
            mail.Functions.Add(Fn("get_message", "get_message(message_id: str) -> Message|read a message."));
            mail.Functions.Add(Fn("move_message", "move_message(message_id: str, folder: str) -> None|move a message to another folder."));
            mail.Functions.Add(Fn("mark_read", "mark_read(message_id: str) -> None|mark a message as read."));
            mail.Functions.Add(Fn("list_folders", "list_folders() -> list[str]|list the folder names."));
            mail.MissingTasks.Add(Task("schedule a message to {a} so that it is sent tomorrow at 09:00", "schedule_message"));
            mail.MissingTasks.Add(Task("permanently delete the message {b}", "delete_message"));
            mail.MissingTasks.Add(Task("recall the message {b}, which was already sent to {a}", "recall_message"));
            mail.ArgumentsA.AddRange(new string[] { "ops@example.com", "finance@example.com", "support@example.com", "team@example.com" });
            mail.ArgumentsB.AddRange(new string[] { "msg-4821", "msg-1177", "msg-9034", "msg-3360" });
            ret.Add(mail);

            ApiFamily users = new ApiFamily { Service = "user directory" };
            users.Functions.Add(Fn("get_user", "get_user(user_id: str) -> User|read one user."));
            users.Functions.Add(Fn("find_users", "find_users(query: str) -> list[User]|search users by name or email."));
            users.Functions.Add(Fn("create_user", "create_user(email: str, name: str) -> User|create a user."));
            users.Functions.Add(Fn("update_user_email", "update_user_email(user_id: str, email: str) -> None|change a user's email address."));
            users.Functions.Add(Fn("list_groups", "list_groups(user_id: str) -> list[str]|the groups a user belongs to."));
            users.Functions.Add(Fn("add_to_group", "add_to_group(user_id: str, group: str) -> None|add a user to a group."));
            users.MissingTasks.Add(Task("remove the user {a} from the group {b}", "remove_from_group"));
            users.MissingTasks.Add(Task("reset the password of the user {a}", "reset_password"));
            users.MissingTasks.Add(Task("disable the account of the user {a} without deleting it", "disable_user"));
            users.ArgumentsA.AddRange(new string[] { "u-1042", "u-2290", "u-3175", "u-4408" });
            users.ArgumentsB.AddRange(new string[] { "billing-admins", "on-call", "contractors", "release-managers" });
            ret.Add(users);
            return ret;
        }

        private static KeyValuePair<string, string> Fn(string name, string doc)
        {
            return new KeyValuePair<string, string>(name, doc);
        }

        private static KeyValuePair<string, string> Task(string task, string missing)
        {
            return new KeyValuePair<string, string>(task, missing);
        }
    }
}

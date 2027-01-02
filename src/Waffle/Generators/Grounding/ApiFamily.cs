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
        private List<KeyValuePair<string, string>> _Composable = new List<KeyValuePair<string, string>>();
        private string _Types = "";
        private List<string> _ArgumentsA = new List<string>();
        private List<string> _ArgumentsC = new List<string>();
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
        /// Tasks that two or more of the functions solve together, as task text and the functions that it takes, separated by commas,
        /// with | between functions of which one is enough.
        /// </summary>
        public List<KeyValuePair<string, string>> Composable
        {
            get { return _Composable; }
            set { _Composable = value ?? new List<KeyValuePair<string, string>>(); }
        }

        /// <summary>
        /// The fields of the types that the functions return.
        /// </summary>
        public string Types
        {
            get { return _Types; }
            set { _Types = value ?? ""; }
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
        /// Example values of the tasks that can be solved.
        /// </summary>
        public List<string> ArgumentsC
        {
            get { return _ArgumentsC; }
            set { _ArgumentsC = value ?? new List<string>(); }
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
            storage.ArgumentsC.AddRange(new string[] { "team-share", "cold-storage", "site-mirror", "release-files" });
            storage.ArgumentsA.AddRange(new string[] { "nightly-logs", "invoice-archive", "media-uploads", "build-cache" });
            storage.ArgumentsB.AddRange(new string[] { "2026/report.pdf", "exports/latest.csv", "img/banner.png", "backup.tar" });
            storage.Types = "A `Bucket` has the field `name`. The dict of `get_object_metadata` has the keys `size`, `content_type` and `uploaded_at`.";
            storage.Composable.Add(Task("copy the object {b} from the bucket {a} to the existing bucket {c}, under the same key", "download_object,upload_object"));
            storage.Composable.Add(Task("print the total size of all objects in the bucket {a}", "list_objects,get_object_metadata|download_object"));
            storage.Composable.Add(Task("store a second copy of the object {b} of the bucket {a} in the same bucket, under the key copies/{b}", "download_object,upload_object"));
            storage.Composable.Add(Task("create a new bucket named {c} and put a copy of every object of the bucket {a} into it", "create_bucket,list_objects,download_object,upload_object"));
            storage.Composable.Add(Task("find out in which buckets of the account there is an object with the key {b}", "list_buckets,list_objects|get_object_metadata|download_object"));
            ret.Add(storage);

            ApiFamily mail = new ApiFamily { Service = "team mailbox" };
            mail.Functions.Add(Fn("send_message", "send_message(to: str, subject: str, body: str) -> str|send a message now and return its id."));
            mail.Functions.Add(Fn("list_messages", "list_messages(folder: str) -> list[str]|list message ids in a folder."));
            mail.Functions.Add(Fn("get_message", "get_message(message_id: str) -> Message|read a message."));
            mail.Functions.Add(Fn("move_message", "move_message(message_id: str, folder: str) -> None|move a message to another folder."));
            mail.Functions.Add(Fn("mark_read", "mark_read(message_id: str) -> None|mark a message as read."));
            mail.Functions.Add(Fn("list_folders", "list_folders() -> list[str]|list the folder names."));
            mail.MissingTasks.Add(Task("mark the message {b} as unread again", "mark_unread"));
            mail.MissingTasks.Add(Task("permanently delete the message {b}", "delete_message"));
            mail.MissingTasks.Add(Task("recall the message {b}, which was already sent to {a}", "recall_message"));
            mail.ArgumentsC.AddRange(new string[] { "Invoices", "Travel", "Alerts", "Newsletters" });
            mail.ArgumentsA.AddRange(new string[] { "ops@example.com", "finance@example.com", "support@example.com", "team@example.com" });
            mail.ArgumentsB.AddRange(new string[] { "msg-4821", "msg-1177", "msg-9034", "msg-3360" });
            mail.Types = "A `Message` has the fields `id`, `folder`, `sender`, `subject`, `body` and `is_read`.";
            mail.Composable.Add(Task("mark every message in the folder {c} as read", "list_messages,mark_read"));
            mail.Composable.Add(Task("move all messages from the folder {c} to the folder Archive", "list_messages,move_message"));
            mail.Composable.Add(Task("send the subject and the body of the message {b} on to {a}", "get_message,send_message"));
            mail.Composable.Add(Task("print the subject of every message in the folder {c}", "list_messages,get_message"));
            mail.Composable.Add(Task("move every message from the sender {a} in the folder {c} to the folder Archive", "list_messages,get_message,move_message"));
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
            users.ArgumentsC.AddRange(new string[] { "sam@example.com", "kim@example.com", "robin@example.com", "toni@example.com" });
            users.ArgumentsA.AddRange(new string[] { "u-1042", "u-2290", "u-3175", "u-4408" });
            users.ArgumentsB.AddRange(new string[] { "billing-admins", "on-call", "contractors", "release-managers" });
            users.Types = "A `User` has the fields `user_id`, `email` and `name`.";
            users.Composable.Add(Task("change the email address of the user who now has the address {c} to new.{c}", "find_users,update_user_email"));
            users.Composable.Add(Task("create a user named Alex Moreno with the address {c} and add this user to the group {b}", "create_user,add_to_group"));
            users.Composable.Add(Task("print the groups of the user with the address {c}", "find_users,list_groups"));
            users.Composable.Add(Task("add the user {a} to every group that the user u-7001 belongs to", "list_groups,add_to_group"));
            users.Composable.Add(Task("add every user whose email address ends in @contractor.example to the group {b}", "find_users,add_to_group"));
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

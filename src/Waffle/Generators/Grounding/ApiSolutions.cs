namespace Waffle.Generators.Grounding
{
    using System;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Python code for the tasks of <see cref="ApiFamily.Composable"/>, as the references show it.
    /// </summary>
    internal static class ApiSolutions
    {
        // The start of a task, and its code. {1} and so on are the values of the task in their order.
        private static readonly string[][] _Code = new string[][]
        {
            new string[] { "copy the object {b} from", "data = client.download_object(\"{2}\", \"{1}\")\nclient.upload_object(\"{3}\", \"{1}\", data)" },
            new string[] { "print the total size", "total = 0\nfor key in client.list_objects(\"{1}\"):\n    total += client.get_object_metadata(\"{1}\", key)[\"size\"]\nprint(total)" },
            new string[] { "store a second copy", "data = client.download_object(\"{2}\", \"{1}\")\nclient.upload_object(\"{2}\", \"copies/{1}\", data)" },
            new string[] { "create a new bucket", "client.create_bucket(\"{1}\")\nfor key in client.list_objects(\"{2}\"):\n    client.upload_object(\"{1}\", key, client.download_object(\"{2}\", key))" },
            new string[] { "find out in which", "for bucket in client.list_buckets():\n    if \"{1}\" in client.list_objects(bucket.name):\n        print(bucket.name)" },
            new string[] { "mark every message", "for message_id in client.list_messages(\"{1}\"):\n    client.mark_read(message_id)" },
            new string[] { "move all messages", "for message_id in client.list_messages(\"{1}\"):\n    client.move_message(message_id, \"Archive\")" },
            new string[] { "send the subject", "message = client.get_message(\"{1}\")\nclient.send_message(\"{2}\", message.subject, message.body)" },
            new string[] { "print the subject", "for message_id in client.list_messages(\"{1}\"):\n    print(client.get_message(message_id).subject)" },
            new string[] { "move every message from", "for message_id in client.list_messages(\"{2}\"):\n    if client.get_message(message_id).sender == \"{1}\":\n        client.move_message(message_id, \"Archive\")" },
            new string[] { "change the email", "for user in client.find_users(\"{1}\"):\n    if user.email == \"{1}\":\n        client.update_user_email(user.user_id, \"new.{1}\")" },
            new string[] { "create a user named", "user = client.create_user(\"{1}\", \"Alex Moreno\")\nclient.add_to_group(user.user_id, \"{2}\")" },
            new string[] { "print the groups", "for user in client.find_users(\"{1}\"):\n    if user.email == \"{1}\":\n        print(client.list_groups(user.user_id))" },
            new string[] { "add the user", "for group in client.list_groups(\"u-7001\"):\n    client.add_to_group(\"{1}\", group)" },
            new string[] { "add every user", "for user in client.find_users(\"@contractor.example\"):\n    if user.email.endswith(\"@contractor.example\"):\n        client.add_to_group(user.user_id, \"{1}\")" }
        };

        /// <summary>
        /// The code for a task.
        /// </summary>
        /// <param name="task">Task with {a}, {b} and {c}.</param>
        /// <param name="text">The same task with values.</param>
        internal static string Code(string task, string text)
        {
            ArgumentNullException.ThrowIfNull(task);
            ArgumentNullException.ThrowIfNull(text);
            string ret = _Code.First(c => task.StartsWith(c[0], StringComparison.Ordinal))[1];
            string pattern = "^" + Regex.Replace(Regex.Escape(task), @"\\\{[abc]}", "(.+?)", RegexOptions.None, TimeSpan.FromSeconds(1)) + "$";
            Match m = Regex.Match(text, pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
            for (int i = 1; i < m.Groups.Count; i++) ret = ret.Replace("{" + i + "}", m.Groups[i].Value, StringComparison.Ordinal);
            return ret;
        }
    }
}

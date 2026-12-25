namespace Waffle.Server.Core.Models
{
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// A sentence with its code and values, so that a client can show it in another language.
    /// </summary>
    public sealed class RunMessage
    {
        private string _Text = "";
        private string _Code = "";
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();

        /// <summary>
        /// The sentence in English, exactly as in the list that shows it. Default empty.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = Require.NotNull(value); }
        }

        /// <summary>
        /// Stable code, one of the codes in the contract. Default empty.
        /// </summary>
        public string Code
        {
            get { return _Code; }
            set { _Code = Require.NotNull(value); }
        }

        /// <summary>
        /// Values in the sentence by name. Default empty.
        /// </summary>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = Require.NoNulls(value); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        public RunMessage()
        {
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="code">Code.</param>
        /// <param name="text">Sentence.</param>
        public RunMessage(string code, string text)
        {
            Code = Require.NotBlank(code, nameof(code));
            Text = Require.NotBlank(text, nameof(text));
        }

        /// <summary>
        /// Take over the codes of a report or plan.
        /// </summary>
        /// <param name="messages">Messages, or null for none.</param>
        /// <param name="sentences">Sentences that are shown. Others are left out.</param>
        /// <returns>Messages.</returns>
        internal static List<RunMessage> From(IEnumerable<ReportMessage>? messages, IEnumerable<string?> sentences)
        {
            HashSet<string?> shown = new HashSet<string?>(Require.NotNull(sentences, nameof(sentences)));
            List<RunMessage> ret = new List<RunMessage>();
            // A report from outside can hold anything.
            foreach (ReportMessage message in (messages ?? new List<ReportMessage>()).Where(m => m != null && m.Code.Length > 0 && shown.Contains(m.Text)))
            {
                shown.Remove(message.Text);
                ret.Add(new RunMessage { Code = message.Code, Text = message.Text, Parameters = message.Parameters.ToDictionary(p => p.Key, p => p.Value ?? "") });
            }
            return ret;
        }
    }
}

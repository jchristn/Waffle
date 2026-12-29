namespace Waffle.Runner.Protocol
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A part of a suite file that is sent ahead of the offer that names it; needs capability suiteChanges. There is no answer.
    /// Sent by the server.
    /// </summary>
    public class RunnerSuitePart : RunnerMessage
    {
        /// <summary>
        /// Most parts of a file.
        /// </summary>
        public const int MaxCount = 1024;

        // Room for the other fields when every character of the name is escaped.
        private const int _Envelope = 4096;
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private string _Name = "";
        private int _Index = 0;
        private int _Count = 1;
        private string _Content = "";

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.SuitePart; }
        }

        /// <summary>
        /// The run that the next offer is for.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        [JsonRequired]
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// Lease of that offer.
        /// Limits: 1 to 9223372036854775807.
        /// Default 1.
        /// </summary>
        [JsonRequired]
        public long LeaseEpoch
        {
            get { return _LeaseEpoch; }
            set { _LeaseEpoch = RunnerGuard.Range(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// Name of the file, as in the offer.
        /// Limits: 1 to 256 characters.
        /// </summary>
        [JsonRequired]
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Text(value, 256); }
        }

        /// <summary>
        /// Position of the part, from 0. Below Count.
        /// Limits: 0 to 1023.
        /// </summary>
        [JsonRequired]
        public int Index
        {
            get { return _Index; }
            set { _Index = RunnerGuard.Range(value, 0, MaxCount - 1); }
        }

        /// <summary>
        /// Number of parts of the file.
        /// Limits: 1 to 1024.
        /// Default 1.
        /// </summary>
        [JsonRequired]
        public int Count
        {
            get { return _Count; }
            set { _Count = RunnerGuard.Range(value, 1, MaxCount); }
        }

        /// <summary>
        /// Part of the text of the file. All parts joined in order of index are the file. It can be white space.
        /// Limits: 1 to 1048576 characters.
        /// </summary>
        [JsonRequired]
        public string Content
        {
            get { return _Content; }
            set
            {
                ArgumentNullException.ThrowIfNull(value, nameof(Content));
                if (value.Length < 1 || value.Length > RunnerProtocol.MaxSuitePartBytes) throw new ArgumentException("Content must have 1 to " + RunnerProtocol.MaxSuitePartBytes.ToString(CultureInfo.InvariantCulture) + " characters.", nameof(Content));
                _Content = value;
            }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(RunId, "runId");
            RunnerGuard.Required(Name, "name");
            RunnerGuard.Required(Content, "content");
            if (Index >= Count) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The index of a part must be below the number of parts.");
        }

        /// <summary>
        /// Split a file into messages of at most RunnerProtocol.MaxSuitePartBytes each. A surrogate pair stays whole.
        /// </summary>
        /// <param name="runId">The run. 1 to 64 letters, digits, _, -.</param>
        /// <param name="leaseEpoch">Lease of the offer. 1 or more.</param>
        /// <param name="name">Name of the file. 1 to 256 characters.</param>
        /// <param name="content">Text of the file. Not null or empty.</param>
        /// <returns>Messages in the order of the text.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">An argument is out of range, or the file needs more than MaxCount parts.</exception>
        public static List<RunnerSuitePart> Split(string runId, long leaseEpoch, string name, string content)
        {
            RunnerGuard.Id(runId, nameof(runId));
            RunnerGuard.Range(leaseEpoch, 1, Int64.MaxValue, nameof(leaseEpoch));
            RunnerGuard.Text(name, 256, nameof(name));
            ArgumentException.ThrowIfNullOrEmpty(content);
            List<RunnerSuitePart> ret = new List<RunnerSuitePart>();
            int start = 0;
            while (start < content.Length)
            {
                int end = start;
                int bytes = 0;
                while (end < content.Length)
                {
                    int step = Char.IsHighSurrogate(content[end]) && end + 1 < content.Length && Char.IsLowSurrogate(content[end + 1]) ? 2 : 1;
                    int size = step == 2 ? 12 : SizeOf(content[end]);
                    if (bytes + size > RunnerProtocol.MaxSuitePartBytes - _Envelope) break;
                    bytes += size;
                    end += step;
                }
                ret.Add(new RunnerSuitePart { RunId = runId, LeaseEpoch = leaseEpoch, Name = name, Content = content.Substring(start, end - start) });
                start = end;
            }
            if (ret.Count > MaxCount) throw new ArgumentException("The file needs more than " + MaxCount.ToString(CultureInfo.InvariantCulture) + " parts.", nameof(content));
            for (int i = 0; i < ret.Count; i++)
            {
                ret[i].Index = i;
                ret[i].Count = ret.Count;
            }
            return ret;
        }

        // Messages escape all but plain characters, each with at most six bytes.
        private static int SizeOf(char c)
        {
            return Char.IsAsciiLetterOrDigit(c) || " !#$%()*,-./:;=?@[]^_{|}~".Contains(c, StringComparison.Ordinal) ? 1 : 6;
        }
    }
}

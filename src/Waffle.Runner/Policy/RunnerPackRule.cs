namespace Waffle.Runner.Policy
{
    using System;
    using System.Text.Json.Serialization;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A task pack that the owner approved. A pack whose content changed needs approval again.
    /// </summary>
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    public class RunnerPackRule
    {
        private string _Name = "";
        private string _Sha256 = "";
        private string _Path = "";

        /// <summary>
        /// Name.
        /// 1 to 128 characters.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Name(value, 128); }
        }

        /// <summary>
        /// SHA-256 of the content when it was approved.
        /// 64 lowercase hexadecimal digits.
        /// </summary>
        public string Sha256
        {
            get { return _Sha256; }
            set { _Sha256 = RunnerGuard.Sha256(value); }
        }

        /// <summary>
        /// Folder on this computer.
        /// Not empty.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = RunnerGuard.Text(value, 4096); }
        }
    }
}

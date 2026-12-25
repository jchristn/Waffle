namespace Waffle.Server.Core.Runners
{
    using System;

    /// <summary>
    /// Times of the runner link. Tests shorten them.
    /// </summary>
    public sealed class RunnerLinkSettings
    {
        private TimeSpan _Away = TimeSpan.FromMinutes(60);
        private TimeSpan _Handshake = TimeSpan.FromSeconds(15);
        private TimeSpan _Recheck = TimeSpan.FromSeconds(30);
        private TimeSpan _Cancel = TimeSpan.FromSeconds(60);
        private TimeSpan _Request = TimeSpan.FromSeconds(60);

        /// <summary>
        /// Time a runner may be away before its run waits for it without a place. Default 60 minutes, minimum 10 milliseconds, maximum 7 days.
        /// </summary>
        public TimeSpan Away
        {
            get { return _Away; }
            set { _Away = Check(value, nameof(Away)); }
        }

        /// <summary>
        /// Time for the first message of a link. Default 15 seconds, minimum 10 milliseconds, maximum 7 days.
        /// </summary>
        public TimeSpan Handshake
        {
            get { return _Handshake; }
            set { _Handshake = Check(value, nameof(Handshake)); }
        }

        /// <summary>
        /// Time between two checks of the credential. Default 30 seconds, minimum 10 milliseconds, maximum 7 days.
        /// </summary>
        public TimeSpan Recheck
        {
            get { return _Recheck; }
            set { _Recheck = Check(value, nameof(Recheck)); }
        }

        /// <summary>
        /// Time a runner has to end a cancelled run. Default 60 seconds, minimum 10 milliseconds, maximum 7 days.
        /// </summary>
        public TimeSpan Cancel
        {
            get { return _Cancel; }
            set { _Cancel = Check(value, nameof(Cancel)); }
        }

        /// <summary>
        /// Time for an answer to a subject test or model list. Default 60 seconds, minimum 10 milliseconds, maximum 7 days.
        /// </summary>
        public TimeSpan Request
        {
            get { return _Request; }
            set { _Request = Check(value, nameof(Request)); }
        }

        private static TimeSpan Check(TimeSpan value, string name)
        {
            if (value < TimeSpan.FromMilliseconds(10) || value > TimeSpan.FromDays(7)) throw new ArgumentOutOfRangeException(name, "The time must be between 10 milliseconds and 7 days.");
            return value;
        }
    }
}

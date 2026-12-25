namespace Waffle.Performance
{
    using Waffle.Exceptions;

    /// <summary>
    /// Multipliers and bounds of the timeout suggestions. The defaults leave room for twice the slowest first output and
    /// one and a half times a long answer.
    /// </summary>
    public class TimeoutSuggestionSettings
    {
        private double _FirstOutputMultiplier = 2;
        private double _GenerationMultiplier = 1.5;
        private int _AnswerTokens = 4000;
        private double _UnknownGenerationSeconds = 600;
        private int _RequestMinimumSeconds = 60;
        private int _RequestMaximumSeconds = 7200;
        private double _InactivityMultiplier = 2;
        private int _InactivityMinimumSeconds = 30;
        private int _InactivityMaximumSeconds = 3600;
        private double _StallMultiplier = 2;
        private int _StallMinimumSeconds = 120;
        private int _StallMaximumSeconds = 7200;

        /// <summary>
        /// Times the slowest first output in the request timeout.
        /// Default 2, minimum 0, maximum 1000.
        /// </summary>
        public double FirstOutputMultiplier
        {
            get { return _FirstOutputMultiplier; }
            set { _FirstOutputMultiplier = Guard.Setting(value, 0, 1000); }
        }

        /// <summary>
        /// Times the generation time of a long answer in the request timeout.
        /// Default 1.5, minimum 0, maximum 1000.
        /// </summary>
        public double GenerationMultiplier
        {
            get { return _GenerationMultiplier; }
            set { _GenerationMultiplier = Guard.Setting(value, 0, 1000); }
        }

        /// <summary>
        /// Length of a long answer in tokens.
        /// Default 4000, minimum 1, maximum 2000000.
        /// </summary>
        public int AnswerTokens
        {
            get { return _AnswerTokens; }
            set { _AnswerTokens = Guard.Setting(value, 1, 2000000); }
        }

        /// <summary>
        /// Generation time of a long answer in seconds when the output rate is not known.
        /// Default 600, minimum 0, maximum 604800.
        /// </summary>
        public double UnknownGenerationSeconds
        {
            get { return _UnknownGenerationSeconds; }
            set { _UnknownGenerationSeconds = Guard.Setting(value, 0, 604800); }
        }

        /// <summary>
        /// Shortest request timeout to suggest, in seconds.
        /// Default 60, minimum 1, maximum 604800.
        /// </summary>
        public int RequestMinimumSeconds
        {
            get { return _RequestMinimumSeconds; }
            set { _RequestMinimumSeconds = Guard.Setting(value, 1, 604800); }
        }

        /// <summary>
        /// Longest request timeout to suggest, in seconds.
        /// Default 7200, minimum 1, maximum 604800.
        /// </summary>
        public int RequestMaximumSeconds
        {
            get { return _RequestMaximumSeconds; }
            set { _RequestMaximumSeconds = Guard.Setting(value, 1, 604800); }
        }

        /// <summary>
        /// Times the slowest first output in the inactivity timeout.
        /// Default 2, minimum 0, maximum 1000.
        /// </summary>
        public double InactivityMultiplier
        {
            get { return _InactivityMultiplier; }
            set { _InactivityMultiplier = Guard.Setting(value, 0, 1000); }
        }

        /// <summary>
        /// Shortest inactivity timeout to suggest, in seconds.
        /// Default 30, minimum 1, maximum 604800.
        /// </summary>
        public int InactivityMinimumSeconds
        {
            get { return _InactivityMinimumSeconds; }
            set { _InactivityMinimumSeconds = Guard.Setting(value, 1, 604800); }
        }

        /// <summary>
        /// Longest inactivity timeout to suggest, in seconds.
        /// Default 3600, minimum 1, maximum 604800.
        /// </summary>
        public int InactivityMaximumSeconds
        {
            get { return _InactivityMaximumSeconds; }
            set { _InactivityMaximumSeconds = Guard.Setting(value, 1, 604800); }
        }

        /// <summary>
        /// Times the inactivity timeout in the stall timeout.
        /// Default 2, minimum 0, maximum 1000.
        /// </summary>
        public double StallMultiplier
        {
            get { return _StallMultiplier; }
            set { _StallMultiplier = Guard.Setting(value, 0, 1000); }
        }

        /// <summary>
        /// Shortest stall timeout to suggest, in seconds.
        /// Default 120, minimum 1, maximum 604800.
        /// </summary>
        public int StallMinimumSeconds
        {
            get { return _StallMinimumSeconds; }
            set { _StallMinimumSeconds = Guard.Setting(value, 1, 604800); }
        }

        /// <summary>
        /// Longest stall timeout to suggest, in seconds.
        /// Default 7200, minimum 1, maximum 604800.
        /// </summary>
        public int StallMaximumSeconds
        {
            get { return _StallMaximumSeconds; }
            set { _StallMaximumSeconds = Guard.Setting(value, 1, 604800); }
        }

        /// <summary>
        /// Check that no lower bound is above its upper bound.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">A pair of bounds is reversed.</exception>
        public void Validate()
        {
            Ordered("Request", RequestMinimumSeconds, RequestMaximumSeconds);
            Ordered("Inactivity", InactivityMinimumSeconds, InactivityMaximumSeconds);
            Ordered("Stall", StallMinimumSeconds, StallMaximumSeconds);
        }

        /// <summary>
        /// Copy the settings.
        /// </summary>
        /// <returns>Copy.</returns>
        public TimeoutSuggestionSettings Clone()
        {
            return (TimeoutSuggestionSettings)MemberwiseClone();
        }

        private static void Ordered(string name, int min, int max)
        {
            if (min > max) throw new WaffleConfigurationException(name + "MinimumSeconds (" + min + ") must not be above " + name + "MaximumSeconds (" + max + ").");
        }
    }
}

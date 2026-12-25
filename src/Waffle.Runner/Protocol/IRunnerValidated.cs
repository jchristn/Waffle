namespace Waffle.Runner.Protocol
{
    /// <summary>
    /// A part of a message that can check rules that span more than one property.
    /// </summary>
    public interface IRunnerValidated
    {
        /// <summary>
        /// Check required values and rules between properties.
        /// </summary>
        /// <exception cref="RunnerProtocolException">The value breaks a rule of the protocol.</exception>
        void Validate();
    }
}

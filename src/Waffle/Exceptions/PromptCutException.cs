namespace Waffle.Exceptions
{
    using System;
    using System.Globalization;

    /// <summary>
    /// The endpoint read only a part of a prompt. The trial is not graded, because its reply says nothing about the model.
    /// </summary>
    internal sealed class PromptCutException : Exception
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="reported">Tokens that the endpoint reported. Below zero counts as zero.</param>
        /// <param name="estimated">Tokens that the prompt has, estimated. Below zero counts as zero.</param>
        internal PromptCutException(long reported, long estimated)
            : base(String.Create(CultureInfo.InvariantCulture, $"the endpoint read {Math.Max(0, reported)} tokens of a prompt of about {Math.Max(0, estimated)}, so a part of the prompt was cut"))
        {
        }
    }
}

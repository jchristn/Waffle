namespace Test.Shared.Subjects
{
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Ollama subject that shows which failures it takes for answers. Sends nothing.
    /// </summary>
    internal sealed class FaultSubject : OllamaSubject
    {
        /// <summary>
        /// Instantiate the subject.
        /// </summary>
        internal FaultSubject()
            : base(new ApiSubjectOptions { Provider = ApiProviderEnum.Ollama, Model = "stub-model" })
        {
        }

        /// <summary>
        /// Ask for the answer behind a failure.
        /// </summary>
        /// <param name="failure">Failure.</param>
        /// <returns>Answer, or null.</returns>
        internal SubjectResponse? Ask(SubjectException failure)
        {
            return AnswerFrom(failure);
        }
    }
}

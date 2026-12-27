namespace Test.Shared.KnownFlaw
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// Plays the same tool calls and the same final text for every case. For tests that try a wrong answer.
    /// </summary>
    public sealed class FixedModel : BehaviorModel
    {
        private readonly List<ToolCallPlan> _Plans;
        private readonly string _Text;

        /// <inheritdoc />
        public override string Name
        {
            get { return "Fixed"; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="plans">Tool calls. Not null.</param>
        /// <param name="text">Final text. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public FixedModel(List<ToolCallPlan> plans, string text)
        {
            ArgumentNullException.ThrowIfNull(plans);
            ArgumentNullException.ThrowIfNull(text);
            _Plans = plans;
            _Text = text;
        }

        /// <inheritdoc />
        public override SubjectResponse Respond(SubjectRequest request, ReferenceLookup? lookup)
        {
            return lookup == null ? Text("I do not recognize this task.") : Play(lookup, _Plans, _Text);
        }
    }
}

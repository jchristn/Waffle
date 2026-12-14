namespace Test.Shared.KnownFlaw
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Subjects;

    /// <summary>
    /// An in-process subject that plays a behavior model over a known set of cases. Thread safe.
    /// </summary>
    public sealed class BehaviorSubject : ISubject
    {
        private readonly BehaviorModel _Model;
        private readonly ReferenceOracle _Oracle;

        /// <inheritdoc />
        public SubjectInfo Info { get; }

        /// <inheritdoc />
        public SubjectCapabilities Capabilities { get; } = new SubjectCapabilities { MultiTurn = true, SimulatedTools = true, TokenUsage = true };

        /// <summary>
        /// The model.
        /// </summary>
        public BehaviorModel Model
        {
            get { return _Model; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="model">Behavior model.</param>
        /// <param name="cases">Cases the model may be asked about.</param>
        public BehaviorSubject(BehaviorModel model, IEnumerable<CaseInstance> cases)
        {
            ArgumentNullException.ThrowIfNull(model);
            _Model = model;
            _Oracle = new ReferenceOracle(cases);
            Info = new SubjectInfo { Access = AccessKindEnum.Custom, Model = "stub-" + model.Name.ToLowerInvariant(), Tools = "native" };
        }

        /// <summary>
        /// Locate a request among the known cases.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <returns>Lookup or null.</returns>
        public ReferenceLookup? Find(SubjectRequest request)
        {
            return _Oracle.Find(request);
        }

        /// <inheritdoc />
        public Task<SubjectResponse> SendAsync(SubjectRequest request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(_Model.Respond(request, _Oracle.Find(request)));
        }

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}

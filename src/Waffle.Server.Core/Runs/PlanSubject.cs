namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Reporting;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Subjects;
    using Waffle.Subjects.Harness;

    /// <summary>
    /// Stands in for a command or a harness while a run is planned, so that cases it cannot run do not count. The program itself is
    /// on the machine of a runner. It never answers.
    /// </summary>
    internal sealed class PlanSubject : ISubject
    {
        public SubjectInfo Info { get; }

        public SubjectCapabilities Capabilities { get; }

        internal PlanSubject(Subject subject)
        {
            Require.NotNull(subject, nameof(subject));
            bool harness = subject.Access == SubjectAccessEnum.Harness;
            Info = new SubjectInfo { Access = harness ? AccessKindEnum.Harness : AccessKindEnum.Command, Model = subject.Model ?? "", Harness = subject.Harness, Command = subject.Command, Tools = harness ? "sandbox" : "off" };
            // A runner may know a harness that this server does not. Most of them can continue a conversation.
            IHarnessAdapter? known = harness ? HarnessAdapterRegistry.Find(subject.Harness ?? "") : null;
            bool multi = harness && (known?.SupportsResume ?? true);
            Capabilities = new SubjectCapabilities { MultiTurn = multi, GivenReplies = false, SimulatedTools = false, SandboxTools = harness, ToolServer = harness && (known?.SupportsToolServer ?? false), SamplingSeed = false, AttemptTimeout = true };
        }

        public Task<SubjectResponse> SendAsync(Waffle.Subjects.SubjectRequest request, CancellationToken token)
        {
            Require.NotNull(request, nameof(request));
            throw new NotSupportedException("A plan sends nothing.");
        }

        public void Dispose()
        {
        }
    }
}

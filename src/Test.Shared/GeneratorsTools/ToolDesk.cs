namespace Test.Shared.GeneratorsTools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// A second way to a solution: calls the simulated tools of a case one after the other, sees only what a model sees, and keeps the calls
    /// as a plan that a stub model can play.
    /// </summary>
    internal sealed class ToolDesk
    {
        private readonly SimulatedToolHost _Host;

        internal List<ToolCallPlan> Plan { get; } = new List<ToolCallPlan>();

        internal string System { get; }

        internal string User { get; }

        // Names and descriptions, as the model gets them.
        internal Dictionary<string, string> Tools { get; }

        internal bool Failed { get; private set; }

        internal ToolDesk(CaseInstance c)
        {
            ArgumentNullException.ThrowIfNull(c);
            SessionScript session = c.Sessions[0];
            _Host = new SimulatedToolHost(session.Tools!);
            System = session.System ?? "";
            User = session.Turns[0].User;
            Tools = session.Tools!.CustomTools.ToDictionary(t => t.Name, t => t.Description);
        }

        internal string Call(string tool, params object[] pairs)
        {
            ToolCallPlan plan = AgentKit.Call(Plan.Count, tool, AgentKit.Args(pairs));
            Plan.Add(plan);
            ToolExecutionResult result = _Host.Execute(new ToolCall { Id = "c" + Plan.Count, Name = tool, ArgumentsJson = plan.ArgumentsJson });
            Failed = result.IsError;
            return result.Result;
        }
    }
}

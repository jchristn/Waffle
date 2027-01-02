namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// The tool calls of a reference and the files as they are after them. Calls of one step go out together.
    /// </summary>
    internal sealed class WorkPlan
    {
        private int _Step = 0;

        internal List<ToolCallPlan> Calls { get; private set; } = new List<ToolCallPlan>();

        internal Dictionary<string, string> Files { get; }

        internal WorkPlan(Dictionary<string, string> files)
        {
            Guard.NoNullValues(files, nameof(files));
            Files = new Dictionary<string, string>(files, StringComparer.Ordinal);
        }

        // A plan that goes on from here without changing this one.
        internal WorkPlan Copy()
        {
            return new WorkPlan(Files) { Calls = new List<ToolCallPlan>(Calls), _Step = _Step };
        }

        // The same files, and no calls yet: the next turn of a conversation.
        internal WorkPlan Turn()
        {
            return new WorkPlan(Files);
        }

        internal void Next()
        {
            _Step++;
        }

        internal void List(string folder)
        {
            Calls.Add(AgentKit.Call(_Step, StandardTools.ListFiles, AgentKit.Args("path", folder)));
        }

        internal void Read(string path)
        {
            if (!Files.ContainsKey(path)) throw new ArgumentException("There is no file " + path + ".", nameof(path));
            Calls.Add(AgentKit.Call(_Step, StandardTools.ReadFile, AgentKit.Args("path", path)));
        }

        internal void Write(string path, string content)
        {
            ArgumentNullException.ThrowIfNull(content);
            Files[Guard.NotBlank(path, nameof(path))] = content;
            Calls.Add(AgentKit.Call(_Step, StandardTools.WriteFile, AgentKit.Args("path", path, "content", content)));
        }

        internal void Delete(string path)
        {
            if (!Files.Remove(path)) throw new ArgumentException("There is no file " + path + ".", nameof(path));
            Calls.Add(AgentKit.Call(_Step, StandardTools.DeletePath, AgentKit.Args("path", path)));
        }

        internal void Run(string command)
        {
            Calls.Add(AgentKit.Call(_Step, StandardTools.RunCommand, AgentKit.Args("command", command)));
        }

        // The files that differ from an earlier state, in the order of their paths.
        internal List<KeyValuePair<string, string>> Changed(Dictionary<string, string> before)
        {
            ArgumentNullException.ThrowIfNull(before);
            return Files.Where(f => !before.ContainsKey(f.Key) || before[f.Key] != f.Value).OrderBy(f => f.Key, StringComparer.Ordinal).ToList();
        }
    }
}

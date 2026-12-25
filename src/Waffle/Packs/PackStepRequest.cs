namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using Waffle.Configuration;
    using Waffle.Judging;
    using Waffle.Subjects;
    using Waffle.Workspaces;

    /// <summary>
    /// What an evaluation run needs for its packs step. The run supplies the profile, sampling, prices, limiter, labels and
    /// secret values.
    /// </summary>
    public class PackStepRequest
    {
        private List<TaskPack> _Packs = new List<TaskPack>();
        private List<string> _Tasks = new List<string>();
        private IWorkspaceProvider _Workspaces = new LocalWorkspaceProvider();
        private int _DefaultTimeoutSeconds = 3600;

        /// <summary>
        /// Packs to run. Never null and without null items. Default empty.
        /// </summary>
        public List<TaskPack> Packs
        {
            get { return _Packs; }
            set { _Packs = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Tasks to run, as pack/task. Never null and without null items. Empty, the default, runs all of them.
        /// </summary>
        public List<string> Tasks
        {
            get { return _Tasks; }
            set { _Tasks = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Subject that does the tasks, or null, the default, for the subject of the run, which must then be able to run
        /// episodes. The run does not dispose it.
        /// </summary>
        public IEpisodeSubject? Subject { get; set; }

        /// <summary>
        /// Judge for tasks with a rubric, or null, the default, for the judge of the run.
        /// </summary>
        public IJudge? Judge { get; set; }

        /// <summary>
        /// Where the tasks run. Never null. Default folders on this computer.
        /// </summary>
        public IWorkspaceProvider Workspaces
        {
            get { return _Workspaces; }
            set { _Workspaces = Guard.NotNull(value); }
        }

        /// <summary>
        /// Consent to run the commands of the packs in the workspaces. Without it, the step fails when a selected task needs a
        /// command. Default false.
        /// </summary>
        public bool AllowCommands { get; set; } = false;

        /// <summary>
        /// Longest a task may take when neither the profile nor the pack says, in seconds. Default 3600, minimum 1, maximum 86400.
        /// </summary>
        public int DefaultTimeoutSeconds
        {
            get { return _DefaultTimeoutSeconds; }
            set { _DefaultTimeoutSeconds = Guard.Range((int?)value, 1, 86400)!.Value; }
        }

        /// <summary>
        /// Limits of this step in place of those in the run profile, or null, the default, for those of the profile. The step
        /// counts its own use only, not that of the cases.
        /// </summary>
        public RunLimits? Limits { get; set; }

        /// <summary>
        /// Receives each result, or null. Default null.
        /// </summary>
        public IProgress<TaskResult>? Progress { get; set; }
    }
}

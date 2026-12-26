namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Configuration;
    using Waffle.Performance;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// What the server decides about the steps of a run, above all the performance step. Thread safe (stateless).
    /// </summary>
    internal static class PerformanceStep
    {
        /// <summary>
        /// Name of the step, as in run profiles.
        /// </summary>
        internal const string Name = "performance";

        /// <summary>
        /// Name of the step that runs the cases.
        /// </summary>
        internal const string BehaviorName = "behavior";

        /// <summary>
        /// Name of the step that runs the tasks of packs.
        /// </summary>
        internal const string PacksName = "packs";

        /// <summary>
        /// Name of the profile of a run that has only a choice of steps.
        /// </summary>
        internal const string ChosenName = "steps";

        /// <summary>
        /// Why a harness is not measured. Reads on after "The performance step did not run:".
        /// </summary>
        internal const string HarnessReason = "it measures single requests, which a harness does not send";

        /// <summary>
        /// Whether a profile turns the step on.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <returns>True when it does.</returns>
        internal static bool IsOn(RunProfile? profile)
        {
            return profile != null && profile.Steps.TryGetValue(RunStepEnum.Performance, out StepProfile? step) && step.Settings.Enabled != false;
        }

        /// <summary>
        /// Whether a run has cases.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <returns>False when the profile turns them off.</returns>
        internal static bool HasCases(RunProfile? profile)
        {
            return profile == null || !profile.Steps.TryGetValue(RunStepEnum.Behavior, out StepProfile? step) || step.Settings.Enabled != false;
        }

        /// <summary>
        /// Whether single requests of a subject can be timed.
        /// </summary>
        /// <param name="subject">Subject, or null.</param>
        /// <returns>False for a harness and without a subject.</returns>
        internal static bool CanMeasure(Subject? subject)
        {
            return subject != null && subject.Access != SubjectAccessEnum.Harness;
        }

        /// <summary>
        /// Turn steps on and off as a request asks.
        /// </summary>
        /// <param name="profile">Profile of the run, or null. It is not changed.</param>
        /// <param name="steps">Steps to run, or null to do what the profile says.</param>
        /// <param name="subject">Subject. Not null.</param>
        /// <param name="hasPacks">Whether the request names task packs. They run then, whatever the steps and the profile say.</param>
        /// <returns>Profile to run with, or null for none.</returns>
        /// <exception cref="ServerException">The list is empty, names an unknown step, or the subject cannot do a step.</exception>
        internal static RunProfile? Choose(RunProfile? profile, IReadOnlyList<string>? steps, Subject subject, bool hasPacks)
        {
            Require.NotNull(subject, nameof(subject));
            if (steps == null)
            {
                if (profile == null || !hasPacks) return profile;
                RunProfile named = RunProfileJson.Parse(RunProfileJson.Serialize(profile, false));
                Turn(named, RunStepEnum.Packs, true);
                return named;
            }
            if (steps.Count < 1) throw ServerException.Invalid("steps", "invalid", "`steps` needs at least one step. Leave it out to run what the profile says.");
            string? unknown = steps.FirstOrDefault(s => s != Name && s != BehaviorName && s != PacksName);
            if (unknown != null) throw ServerException.Invalid("steps", "invalid", "`steps` can hold behavior, performance and packs.");
            bool measure = steps.Contains(Name);
            bool cases = steps.Contains(BehaviorName);
            if (measure && !CanMeasure(subject)) throw ServerException.Invalid("steps", "invalid", "The performance step cannot run for " + subject.Name + ": " + HarnessReason + ".");
            if (steps.Contains(PacksName) && !hasPacks) throw ServerException.Invalid("packIds", "required", "The packs step needs at least one pack in `packIds`.");
            if (steps.Contains(PacksName) && subject.Access == SubjectAccessEnum.Api) throw ServerException.Invalid("steps", "invalid", "The packs step cannot run for " + subject.Name + ": a task needs an agent that works in a folder, so a subject with harness or command access.");
            if (profile == null && !measure && cases) return null;
            RunProfile ret = profile == null ? new RunProfile { Name = ChosenName } : RunProfileJson.Parse(RunProfileJson.Serialize(profile, false));
            Turn(ret, RunStepEnum.Performance, measure);
            Turn(ret, RunStepEnum.Behavior, cases);
            if (hasPacks) Turn(ret, RunStepEnum.Packs, true);
            return ret;
        }

        /// <summary>
        /// The settings of a run that hold for its performance step. The seed is left out: with the prompts of an earlier run,
        /// a prompt cache of the endpoint would make the answers look faster.
        /// </summary>
        /// <param name="settings">Settings sent with the run, or null.</param>
        /// <returns>Settings, or null when none were sent.</returns>
        internal static RunSettings? SettingsOf(RunSettings? settings)
        {
            if (settings == null) return null;
            RunSettings ret = new RunSettings();
            Copy(settings, ret, "seed", "enabled");
            return ret;
        }

        /// <summary>
        /// The profile with the settings of a run in its performance step, for a runner, whose offer has no place for them.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <param name="settings">Settings sent with the run, or null.</param>
        /// <returns>A changed copy, or the same profile when nothing is measured or no settings were sent.</returns>
        internal static RunProfile? ForRunner(RunProfile? profile, RunSettings? settings)
        {
            if (settings == null || !IsOn(profile)) return profile;
            RunProfile ret = RunProfileJson.Parse(RunProfileJson.Serialize(profile!, false));
            // The concurrency of a run is for its trials. In a step it would mean simultaneous probes.
            Copy(settings, ret.Steps[RunStepEnum.Performance].Settings, "seed", "concurrency", "enabled");
            return ret;
        }

        /// <summary>
        /// What to measure.
        /// </summary>
        /// <param name="settings">Settings sent with the run, or null.</param>
        /// <param name="limits">Limits of this server. Not null.</param>
        /// <param name="run">Run, whose telemetry level and choice about content win over the profile, or null for a plan.</param>
        /// <returns>Request. Whatever it leaves out comes from the run.</returns>
        internal static PerformanceRequest Request(RunSettings? settings, RunsSettings limits, Run? run = null)
        {
            Require.NotNull(limits, nameof(limits));
            // A workload with several clients holds the host alone, so the limiter would let it pass the limit.
            int most = Math.Min(limits.MaxModelRequests, limits.MaxModelRequestsPerHost);
            RunSettings mine = SettingsOf(settings) ?? new RunSettings();
            if (run != null) mine.TelemetryLevel = run.TelemetryLevel;
            if (run != null && !run.CaptureContent) mine.CaptureContent = false;
            return new PerformanceRequest { Settings = mine, MaxConcurrency = Math.Clamp(most, 1, 1024) };
        }

        /// <summary>
        /// The steps that a run does, as a request names them.
        /// </summary>
        /// <param name="profile">Profile that the run keeps, or null.</param>
        /// <param name="hasPacks">Whether it names packs.</param>
        /// <param name="canMeasure">Whether its subject can be measured.</param>
        /// <returns>Names, or null when the run does nothing.</returns>
        internal static List<string>? Names(RunProfile? profile, bool hasPacks, bool canMeasure)
        {
            List<string> ret = new List<string>();
            if (HasCases(profile)) ret.Add(BehaviorName);
            if (canMeasure && IsOn(profile)) ret.Add(Name);
            if (hasPacks) ret.Add(PacksName);
            return ret.Count < 1 ? null : ret;
        }

        /// <summary>
        /// A profile as text, without what the steps of a request can turn on and off, so that two can be compared.
        /// </summary>
        /// <param name="profile">Profile. Not null. It is not changed.</param>
        /// <returns>JSON.</returns>
        internal static string WithoutChoice(RunProfile profile)
        {
            Require.NotNull(profile, nameof(profile));
            RunProfile copy = RunProfileJson.Parse(RunProfileJson.Serialize(profile, false));
            foreach (RunStepEnum step in new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance, RunStepEnum.Packs }) copy.Step(step).Settings.Enabled = null;
            return RunProfileJson.Serialize(copy, false);
        }

        private static void Turn(RunProfile profile, RunStepEnum step, bool on)
        {
            bool given = profile.Steps.TryGetValue(step, out StepProfile? now);
            // The cases run unless a profile turns them off, the other steps only when they are turned on.
            bool already = step == RunStepEnum.Behavior ? now?.Settings.Enabled != false : given && now!.Settings.Enabled != false;
            if (already != on) profile.Step(step).Settings.Enabled = on;
        }

        private static void Copy(RunSettings from, RunSettings to, params string[] except)
        {
            foreach (RunSettingDescriptor descriptor in RunSettingCatalog.All.Where(d => RunProfileResolver.Uses(d, RunStepEnum.Performance) && !except.Contains(d.Name)))
            {
                object? value = descriptor.Get(from);
                if (value != null) descriptor.Set(to, value);
            }
        }
    }
}

namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Works out which value of each setting applies at a place in a run. Order, from strongest: the narrowest scope
    /// given, values given on the request, the step, the run, the built-in default. Thread safe.
    /// </summary>
    public static class RunProfileResolver
    {
        /// <summary>
        /// Resolve the settings of a step at a scope.
        /// </summary>
        /// <param name="profile">Profile, or null for the defaults.</param>
        /// <param name="explicitRun">Values given on the request or command line, or null. They replace the profile's
        /// run and step values, and leave narrower overrides in place.</param>
        /// <param name="step">Step.</param>
        /// <param name="scopes">Scopes from widest to narrowest, or null.</param>
        /// <remarks>A fixed variants count and the case targets exclude each other. Where both are given, the one from the
        /// stronger scope applies, and variants applies when the scope is the same. A variants count that lost is
        /// null in the result.</remarks>
        /// <returns>Values and origins.</returns>
        public static ResolvedSettings Resolve(RunProfile? profile, RunSettings? explicitRun, RunStepEnum step, IReadOnlyList<SettingScopeRef>? scopes)
        {
            Guard.Defined(step, nameof(step));
            if (scopes != null) Guard.NoNulls(scopes, nameof(scopes));
            ResolvedSettings ret = new ResolvedSettings();
            StepProfile? stepProfile = null;
            if (profile != null) profile.Steps.TryGetValue(step, out stepProfile);
            string stepName = StepName(step);
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                if (!Uses(d, step)) continue;
                object? value = BuiltInDefaults.Value(d, step);
                SettingOrigin origin = new SettingOrigin();
                if (profile != null) Take(d, profile.Defaults, SettingScopeEnum.Run, null, ref value, ref origin);
                if (stepProfile != null) Take(d, stepProfile.Settings, SettingScopeEnum.Step, stepName, ref value, ref origin);
                if (explicitRun != null) Take(d, explicitRun, SettingScopeEnum.Run, null, ref value, ref origin, true);
                if (stepProfile != null && scopes != null)
                {
                    foreach (SettingScopeRef s in scopes)
                    {
                        if (s == null) throw new ArgumentException("scopes must not contain null.", nameof(scopes));
                        RunSettings? narrower = stepProfile.Find(s.Scope, s.Name);
                        if (narrower != null) Take(d, narrower, s.Scope, s.Name, ref value, ref origin);
                    }
                }
                if (value != null) d.Set(ret.Values, value);
                ret.Origins[d.Name] = origin;
            }
            if (step == RunStepEnum.Behavior) PreferNarrowerTargets(ret);
            return ret;
        }

        /// <summary>
        /// The scopes of a behavior case or its judging, from widest to narrowest.
        /// </summary>
        /// <param name="dimension">Dimension id.</param>
        /// <param name="subDimension">Sub-dimension id.</param>
        /// <param name="template">Template id.</param>
        /// <returns>Scopes.</returns>
        public static List<SettingScopeRef> CaseScopes(string dimension, string subDimension, string template)
        {
            ArgumentNullException.ThrowIfNull(dimension);
            ArgumentNullException.ThrowIfNull(subDimension);
            ArgumentNullException.ThrowIfNull(template);
            return new List<SettingScopeRef>
            {
                new SettingScopeRef(SettingScopeEnum.Dimension, dimension),
                new SettingScopeRef(SettingScopeEnum.SubDimension, subDimension),
                new SettingScopeRef(SettingScopeEnum.Template, template)
            };
        }

        /// <summary>
        /// The scopes of a pack task, from widest to narrowest.
        /// </summary>
        /// <param name="pack">Pack id.</param>
        /// <param name="task">Task id within the pack, or null for the pack itself.</param>
        /// <returns>Scopes.</returns>
        public static List<SettingScopeRef> TaskScopes(string pack, string? task)
        {
            ArgumentNullException.ThrowIfNull(pack);
            List<SettingScopeRef> ret = new List<SettingScopeRef> { new SettingScopeRef(SettingScopeEnum.Pack, pack) };
            if (task != null) ret.Add(new SettingScopeRef(SettingScopeEnum.Task, pack + "/" + task));
            return ret;
        }

        /// <summary>
        /// How many trials a pack task runs.
        /// </summary>
        /// <param name="profile">Profile, or null for the defaults.</param>
        /// <param name="explicitRun">Values given on the request or command line, or null.</param>
        /// <param name="pack">Pack id. Not blank.</param>
        /// <param name="task">Task id within the pack. Not blank.</param>
        /// <returns>Trials, or 0 when the task is turned off.</returns>
        /// <exception cref="ArgumentException">Pack or task is null or blank.</exception>
        public static int TaskTrials(RunProfile? profile, RunSettings? explicitRun, string pack, string task)
        {
            Guard.NotBlank(pack, nameof(pack));
            Guard.NotBlank(task, nameof(task));
            RunSettings values = Resolve(profile, explicitRun, RunStepEnum.Packs, TaskScopes(pack, task)).Values;
            return values.Enabled == false ? 0 : values.Trials ?? 1;
        }

        /// <summary>
        /// JSON name of a step.
        /// </summary>
        /// <param name="step">Step.</param>
        /// <returns>Name, for example behavior.</returns>
        public static string StepName(RunStepEnum step)
        {
            Guard.Defined(step, nameof(step));
            return step.ToString().ToLowerInvariant();
        }

        /// <summary>
        /// Whether a step uses a setting.
        /// </summary>
        /// <param name="descriptor">Setting. Not null.</param>
        /// <param name="step">Step.</param>
        /// <returns>True when it does.</returns>
        public static bool Uses(RunSettingDescriptor descriptor, RunStepEnum step)
        {
            ArgumentNullException.ThrowIfNull(descriptor);
            Guard.Defined(step, nameof(step));
            foreach (RunStepEnum s in descriptor.Steps) if (s == step) return true;
            return false;
        }

        private static void PreferNarrowerTargets(ResolvedSettings settings)
        {
            if (settings.Values.Variants == null) return;
            SettingOrigin targets = settings.Origins["minCases"];
            SettingOrigin subTargets = settings.Origins["minCasesPerSubDimension"];
            if (subTargets.Rank() > targets.Rank()) targets = subTargets;
            if (targets.Rank() <= settings.Origins["variants"].Rank()) return;
            settings.Values.Variants = null;
            settings.Origins["variants"] = targets;
        }

        private static void Take(RunSettingDescriptor d, RunSettings from, SettingScopeEnum scope, string? name, ref object? value, ref SettingOrigin origin, bool fromRequest = false)
        {
            object? given = d.Get(from);
            if (given == null) return;
            value = given is List<int> list ? new List<int>(list) : given;
            origin = new SettingOrigin { Scope = scope, Name = name, FromRequest = fromRequest };
        }
    }
}

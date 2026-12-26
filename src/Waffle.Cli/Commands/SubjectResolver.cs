namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Text.Json;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Profiles;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Subjects;

    /// <summary>
    /// Builds subjects and judges from command line options and profiles. Thread safe (stateless).
    /// </summary>
    public static class SubjectResolver
    {
        /// <summary>
        /// Resolve the subject spec: the --profile (if any) overlaid with the options given.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="a">Parsed arguments.</param>
        /// <returns>Spec.</returns>
        /// <exception cref="CliUsageException">Unknown profile or invalid options.</exception>
        public static SubjectSpec ResolveSpec(CliEnvironment env, ParsedArguments a)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            SubjectSpec? baseSpec = null;
            string? profile = a.GetString("--profile");
            if (!String.IsNullOrEmpty(profile))
            {
                ProfileStore store = new ProfileStore(env.ResolveConfigDirectory());
                try
                {
                    baseSpec = store.Get(profile);
                }
                catch (InvalidDataException e)
                {
                    throw new CliUsageException(e.Message);
                }
                if (baseSpec == null) throw new WaffleConfigurationException("Profile '" + profile + "' not found in " + store.FilePath + ". List saved profiles with 'waffle profile list'.");
            }
            return RunOptionsMapper.ToSubjectSpec(a, baseSpec, env.GetEnvironmentVariable);
        }

        /// <summary>
        /// Build a subject from a spec, through the test override when set.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="spec">Spec.</param>
        /// <returns>Build result with a non-null subject.</returns>
        /// <exception cref="CliUsageException">The spec is invalid.</exception>
        public static SubjectBuildResult Build(CliEnvironment env, SubjectSpec spec)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(spec);
            SubjectBuildResult result;
            try
            {
                result = env.SubjectFactoryOverride != null ? env.SubjectFactoryOverride(spec) : SubjectFactory.Create(spec, env.GetEnvironmentVariable);
            }
            catch (WaffleConfigurationException e)
            {
                throw new CliUsageException(e.Message);
            }
            if (result == null || result.Subject == null) throw new CliUsageException("Could not build a subject for model '" + spec.Model + "'.");
            return result;
        }

        /// <summary>
        /// Read the kappa from a calibration result file written by 'waffle judge calibrate --output'.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="path">Path, or null.</param>
        /// <returns>Kappa, or null.</returns>
        /// <exception cref="CliUsageException">The file is missing or invalid.</exception>
        public static double? ReadKappa(CliEnvironment env, string? path)
        {
            CliGuard.NotNull(env, nameof(env));
            if (String.IsNullOrEmpty(path)) return null;
            string full = env.ResolvePath(path);
            if (!File.Exists(full)) throw new WaffleConfigurationException("Judge calibration file not found: " + full);
            try
            {
                JudgeCalibrationResult? r = JsonSerializer.Deserialize(File.ReadAllText(full, Encoding.UTF8), CliJsonContext.Default.JudgeCalibrationResult);
                if (r == null || r.Kappa == null)
                    throw new WaffleConfigurationException("Judge calibration file " + full + " records no kappa (" + (r == null ? 0 : r.Labels).ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + " labels graded), so it cannot calibrate the judge. Write labels (see labels/README.md) and rerun 'waffle judge calibrate', or leave out --judge-calibration.");
                return r.Kappa;
            }
            catch (JsonException e)
            {
                throw new CliUsageException("Judge calibration file " + full + " is not valid: " + e.Message);
            }
        }

        /// <summary>
        /// Build the judge a run profile names, from the saved subject profile of the same name.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="name">Name. Not blank.</param>
        /// <param name="subjectModel">Model under test, for the same-family warning, or null.</param>
        /// <param name="secrets">Receives the judge's secret values. Not null.</param>
        /// <returns>Judge, or null when no profile has that name.</returns>
        /// <exception cref="CliUsageException">The saved profile is invalid.</exception>
        public static SubjectJudge? BuildNamedJudge(CliEnvironment env, string name, string? subjectModel, List<string> secrets)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(secrets);
            SubjectSpec? spec;
            try
            {
                spec = new ProfileStore(env.ResolveConfigDirectory()).Get(name);
            }
            catch (InvalidDataException e)
            {
                throw new CliUsageException(e.Message);
            }
            if (spec == null) return null;
            spec.EnableTools = false;
            SubjectBuildResult built = Build(env, spec);
            secrets.AddRange(built.SecretValues);
            return new SubjectJudge(built.Subject!, new JudgeOptions { SubjectModel = subjectModel });
        }

        /// <summary>
        /// Build the judge when --judge-model is given.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="a">Parsed arguments.</param>
        /// <param name="subjectModel">Model under test, for the same-family warning, or null.</param>
        /// <param name="secrets">Receives the judge's secret values.</param>
        /// <returns>Judge, or null.</returns>
        /// <exception cref="CliUsageException">Invalid judge options.</exception>
        public static SubjectJudge? BuildJudge(CliEnvironment env, ParsedArguments a, string? subjectModel, List<string> secrets)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            ArgumentNullException.ThrowIfNull(secrets);
            SubjectSpec? judgeSpec = RunOptionsMapper.ToJudgeSpec(a, env.GetEnvironmentVariable);
            if (judgeSpec == null) return null;
            SubjectBuildResult built = Build(env, judgeSpec);
            secrets.AddRange(built.SecretValues);
            JudgeOptions options = new JudgeOptions
            {
                Family = a.GetString("--judge-family"),
                SubjectModel = subjectModel,
                Kappa = ReadKappa(env, a.GetString("--judge-calibration")),
                Pricing = new PricingSettings { InputPerMillionTokens = a.GetDecimal("--judge-price-input"), OutputPerMillionTokens = a.GetDecimal("--judge-price-output") }
            };
            return new SubjectJudge(built.Subject!, options);
        }
    }
}

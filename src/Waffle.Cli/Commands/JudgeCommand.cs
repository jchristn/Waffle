namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Profiles;
    using Waffle.Exceptions;
    using Waffle.Judging;

    /// <summary>
    /// waffle judge calibrate: grade human-labeled verdicts with a judge and report Cohen's kappa.
    /// </summary>
    public class JudgeCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "judge"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "judge calibrate: report the judge's Cohen's kappa against human labels."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "judge calibrate --labels <file> --judge-model <name> [judge options] [--output <file>]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 1; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.JudgeCalibrate();
        }

        /// <inheritdoc />
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(a, nameof(a));
            CliGuard.NotNull(env, nameof(env));
            if (a.Positionals.Count != 1) throw new CliUsageException("judge needs an action; the only one is calibrate.");
            if (a.Positionals[0] != "calibrate") throw new CliUsageException("Unknown judge action '" + a.Positionals[0] + "'. The only action is calibrate.");
            string? labelsPath = a.GetString("--labels");
            if (String.IsNullOrEmpty(labelsPath)) throw new CliUsageException("judge calibrate needs --labels <file>.");
            if (String.IsNullOrEmpty(a.GetString("--judge-model"))) throw new CliUsageException("judge calibrate needs --judge-model <name>.");

            OutputTargets.Check(env, a, "--output");
            List<string> secrets = new List<string>();
            SubjectJudge? judge = null;
            try
            {
                string labelsFull = env.ResolvePath(labelsPath);
                CalibrationLabelFile labels = await CalibrationLabelReader.ReadFileAsync(labelsFull, token).ConfigureAwait(false);
                if (labels.Labels.Count < 1)
                {
                    await env.Stderr.WriteLineAsync("Error: " + labelsFull + " holds no labels, so there is nothing to calibrate the judge against.").ConfigureAwait(false);
                    await env.Stderr.WriteLineAsync("Labels are verdicts written by a person; see labels/README.md for the format and how many are needed.").ConfigureAwait(false);
                    return ExitCodes.Failure;
                }
                judge = SubjectResolver.BuildJudge(env, a, null, secrets);
                JudgeCalibrationResult result = await new WaffleEvaluator().CalibrateJudgeAsync(judge!, labels, token).ConfigureAwait(false);
                string kappa = result.Kappa == null ? "undefined" : result.Kappa.Value.ToString("0.000", CultureInfo.InvariantCulture);
                string agreement = result.Agreement == null ? "-" : result.Agreement.Value.ToString("0.000", CultureInfo.InvariantCulture);
                await env.Stdout.WriteLineAsync("Judge:      " + result.JudgeModel).ConfigureAwait(false);
                await env.Stdout.WriteLineAsync("Labels:     " + result.Labels.ToString(CultureInfo.InvariantCulture) + " (" + result.Errors.ToString(CultureInfo.InvariantCulture) + " not graded)").ConfigureAwait(false);
                await env.Stdout.WriteLineAsync("Agreement:  " + agreement).ConfigureAwait(false);
                await env.Stdout.WriteLineAsync("Kappa:      " + kappa + (result.Calibrated ? " (calibrated)" : " (not calibrated)")).ConfigureAwait(false);
                if (result.Disagreements.Count > 0) await env.Stdout.WriteLineAsync("Disagreed:  " + String.Join(", ", result.Disagreements)).ConfigureAwait(false);
                string? output = a.GetString("--output");
                if (!String.IsNullOrEmpty(output))
                {
                    string json = JsonSerializer.Serialize(result, CliJsonContext.Default.JudgeCalibrationResult);
                    await env.Stderr.WriteLineAsync("Wrote " + await OutputFiles.WriteAsync(env, output, json, token).ConfigureAwait(false)).ConfigureAwait(false);
                }
                if (result.Kappa == null)
                {
                    await env.Stderr.WriteLineAsync("Error: kappa could not be computed (" + result.Labels.ToString(CultureInfo.InvariantCulture) + " labels graded, "
                        + result.Errors.ToString(CultureInfo.InvariantCulture) + " not graded). It needs graded labels with both verdicts present among the human labels.").ConfigureAwait(false);
                    return ExitCodes.Failure;
                }
                if (!result.Calibrated)
                    await env.Stderr.WriteLineAsync("Note: kappa is below the 0.6 needed for judged checks to raise confidence; the judge is reported as uncalibrated.").ConfigureAwait(false);
                return ExitCodes.Success;
            }
            catch (WaffleConfigurationException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }
            catch (JudgeException e)
            {
                await env.Stderr.WriteLineAsync("Error: " + e.Message).ConfigureAwait(false);
                return ExitCodes.Failure;
            }
            finally
            {
                if (judge != null) judge.Dispose();
            }
        }
    }
}

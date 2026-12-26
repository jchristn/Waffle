namespace Waffle.Cli.Tui.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Modals;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// Lists the models an endpoint serves and lets the person choose one for a form.
    /// </summary>
    public static class ModelNamePicker
    {
        /// <summary>
        /// Ask the endpoint for its models and show them. Problems are shown as a notification.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="endpoint">Provider, endpoint and key variable. Not null. The model may be empty.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The chosen model, or null.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static async Task<string?> PickAsync(WaffleTuiShell shell, SubjectSpec endpoint, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(endpoint);
            if (endpoint.Access != "api")
            {
                shell.Post(() => shell.Notify("Only an API endpoint can list models.", NotificationSeverity.Warning));
                return null;
            }
            SubjectSpec spec = endpoint.Clone();
            string where = spec.Endpoint ?? spec.Provider + " default endpoint";
            shell.Post(() => shell.Notify("Listing models at " + where + "...", NotificationSeverity.Info));
            Func<string, string?> env = shell.Context.Options.Env.GetEnvironmentVariable;
            List<string> ids;
            try
            {
                ids = await Task.Run(() => ModelDiscovery.ListAsync(spec, env, token), token).ConfigureAwait(false);
            }
            catch (WaffleException ex)
            {
                string message = "Could not list the models: " + ex.Message;
                shell.Post(() => shell.Notify(message, NotificationSeverity.Error));
                return null;
            }
            if (ids.Count < 1)
            {
                shell.Post(() => shell.Notify("The endpoint lists no models. Type the name.", NotificationSeverity.Warning));
                return null;
            }
            int chosen = await shell.SelectAsync("Models at " + where, ids.ToArray()).ConfigureAwait(false);
            return chosen < 0 || chosen >= ids.Count ? null : ids[chosen];
        }
    }
}

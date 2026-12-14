namespace Waffle.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Lists the models an API endpoint serves, for pickers. Uses the same provider, endpoint and authentication rules as
    /// an API subject. Listing models costs nothing on any provider.
    /// </summary>
    public static class ModelDiscovery
    {
        /// <summary>
        /// List the models served at the spec's endpoint. The spec's model is ignored.
        /// </summary>
        /// <param name="spec">An api subject spec (provider, endpoint, key).</param>
        /// <param name="env">Environment variable lookup, for key variables.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Model ids, sorted.</returns>
        /// <exception cref="WaffleConfigurationException">The spec is not an API spec or is invalid.</exception>
        /// <exception cref="SubjectException">The server could not be reached or refused the request.</exception>
        public static async Task<List<string>> ListAsync(SubjectSpec spec, Func<string, string?> env, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(env);
            if (!String.Equals(spec.Access, "api", StringComparison.OrdinalIgnoreCase))
                throw new WaffleConfigurationException("Only API subjects can list models.");
            SubjectSpec copy = spec.Clone();
            if (String.IsNullOrWhiteSpace(copy.Model)) copy.Model = "list-models";
            copy.TimeoutSeconds = Math.Min(copy.TimeoutSeconds, 15);
            SubjectBuildResult built = SubjectFactory.Create(copy, env);
            using (ISubject subject = built.Subject ?? throw new WaffleConfigurationException("The subject could not be built."))
            {
                ApiSubjectBase? api = subject as ApiSubjectBase;
                if (api == null) throw new WaffleConfigurationException("Only API subjects can list models.");
                return await api.ListModelsAsync(token).ConfigureAwait(false);
            }
        }
    }
}

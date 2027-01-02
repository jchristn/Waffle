namespace Waffle.Server.Mcp
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;

    /// <summary>
    /// Turns errors into results that say what to do next.
    /// </summary>
    internal static class McpErrors
    {
        /// <summary>
        /// Codes that any tool may return.
        /// </summary>
        public static IReadOnlyList<string> Common { get; } = new List<string> { ErrorCodes.ValidationFailed, ErrorCodes.AccessDenied, ErrorCodes.InternalError, ErrorCodes.DatabaseUnavailable, ErrorCodes.ShuttingDown };

        /// <summary>
        /// What to do about each code.
        /// </summary>
        public static IReadOnlyDictionary<string, string> NextSteps { get; } = new Dictionary<string, string>
        {
            { ErrorCodes.ValidationFailed, "Correct the arguments named in fields and call the tool again." },
            { ErrorCodes.InvalidJson, "Send the arguments as a JSON object that matches the schema of the tool." },
            { ErrorCodes.InvalidContinuationToken, "Call the tool again without continuationToken to start from the first page. A token only works with the filters and order it was made for." },
            { ErrorCodes.EndpointBlocked, "The server does not call this address. Use another endpoint, or ask the user to change the setting security.endpointPolicy." },
            { ErrorCodes.SubjectInvalid, "Correct the subject with waffle_update_subject. waffle_get_subject shows its fields." },
            { ErrorCodes.UploadInvalid, "Correct the files named in fields and send them again." },
            { ErrorCodes.ProfileInvalid, "Correct the settings named in fields. waffle_resolve_profile lists every setting name with its value." },
            { ErrorCodes.SelectionInvalid, "Choose ids from waffle_enumerate_dimensions or waffle_enumerate_templates, a group from a dimension's groups field, or all." },
            { ErrorCodes.ComparisonInvalid, "Choose two different runs that both have results and share cases. waffle_enumerate_runs lists runs." },
            { ErrorCodes.ReportInvalid, "The report cannot be read. Send the whole report, or choose another run." },
            { ErrorCodes.TokenInvalid, "The enrollment token is unknown, expired or already used. Ask an administrator of the tenant for a new one." },
            { ErrorCodes.VersionMismatch, "The runner and the server speak different versions of the runner protocol. Ask the user to update the older one." },
            { ErrorCodes.NotAuthenticated, "Connect again with a valid session token or access key." },
            { ErrorCodes.InvalidCredentials, "Correct the sign-in data and connect again." },
            { ErrorCodes.AccessDenied, "Connect with a credential that has the role named in requiredRole, or ask the user to do this step. waffle_whoami shows the current role." },
            { ErrorCodes.RoleTooHigh, "Choose a role that is not above your own." },
            { ErrorCodes.ContentForbidden, "The tenant does not let viewers read captured content. Ask an administrator of the tenant, or go on with scores and counts." },
            { ErrorCodes.RouteNotFound, "List the tools again and use one of their names." },
            { ErrorCodes.TenantNotFound, "Remove tenantId from the arguments or the connection address, or correct it. waffle_enumerate_tenants lists the tenants." },
            { ErrorCodes.NotFound, "Check the id. The record may have been deleted or belong to another tenant. The matching waffle_enumerate_ tool lists the ids you can use." },
            { ErrorCodes.TenantRequired, "Name the tenant and try again." },
            { ErrorCodes.Conflict, "Choose another name, or use the record that has it. When a suite changed since you read it, read the test again and repeat your change." },
            { ErrorCodes.Protected, "This record cannot be changed. Use another one." },
            { ErrorCodes.BuiltIn, "Built-in records cannot be changed. Make a record of your own and change that. Tests that ship with Waffle can be changed with waffle_change_test." },
            { ErrorCodes.InUse, "Another record uses this one. Remove that use first." },
            { ErrorCodes.InvalidState, "Read the record again to see its state, a run with waffle_get_run. Wait until it changes or choose another action." },
            { ErrorCodes.Pinned, "Release the run with waffle_pin_run and pinned false first." },
            { ErrorCodes.IdempotencyMismatch, "The key belongs to the run in runId. Read that run with waffle_get_run, or use a new key for a different request." },
            { ErrorCodes.SettingOverridden, "An environment variable sets this value. Change it there." },
            { ErrorCodes.NoExecutor, "No executor can take this run now. waffle_plan_run lists the executors with reasons, waffle_enumerate_runners lists the runners. Ask the user to connect a runner or to turn on the server executor." },
            { ErrorCodes.ContentExpired, "Retention deleted this content. Scores, sizes and hashes are still there." },
            { ErrorCodes.TooLarge, "Send less data in one call." },
            { ErrorCodes.TooManyAttempts, "Wait for the time in retryAfterSeconds, then try again." },
            { ErrorCodes.InternalError, "Try once more. If it fails again, give the requestId to the administrator, who finds it in the log." },
            { ErrorCodes.EndpointFailed, "The model endpoint did not answer as expected. Check that it is up, then try waffle_test_subject." },
            { ErrorCodes.DatabaseUnavailable, "Wait a few seconds and call the tool again." },
            { ErrorCodes.ShuttingDown, "The server is stopping. Connect again in a few seconds." }
        };

        /// <summary>
        /// Describe an error.
        /// </summary>
        /// <param name="error">Error.</param>
        /// <param name="info">Request it belongs to.</param>
        /// <returns>Object with the fields of a REST error and <c>nextStep</c>.</returns>
        public static JsonObject Describe(ServerException error, RequestInfo info)
        {
            Require.NotNull(error, nameof(error));
            Require.NotNull(info, nameof(info));
            JsonObject ret = McpShape.Object(new ErrorResponse
            {
                Code = error.Code,
                Message = error.Message,
                Parameters = error.Parameters,
                Fields = error.Fields.Take(100).ToList(),
                RequestId = info.RequestId,
                TraceId = info.TraceId
            });
            if (error.RetryAfterSeconds != null) ret["retryAfterSeconds"] = error.RetryAfterSeconds.Value;
            ret["nextStep"] = NextSteps.TryGetValue(error.Code, out string? step) ? step : NextSteps[ErrorCodes.InternalError];
            return ret;
        }
    }
}

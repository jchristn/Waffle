namespace Waffle.Server.Core.Errors
{
    using System.Collections.Generic;

    /// <summary>
    /// Stable error codes and their usual HTTP status.
    /// </summary>
    public static class ErrorCodes
    {
#pragma warning disable CS1591 // The names say it; docs/contracts/rest-contracts.md describes each code.
        public const string ValidationFailed = "validationFailed";
        public const string InvalidJson = "invalidJson";
        public const string InvalidContinuationToken = "invalidContinuationToken";
        public const string NotAuthenticated = "notAuthenticated";
        public const string AccessDenied = "accessDenied";
        public const string RouteNotFound = "routeNotFound";
        public const string TenantNotFound = "tenantNotFound";
        public const string TooLarge = "tooLarge";
        public const string InternalError = "internalError";
        public const string DatabaseUnavailable = "databaseUnavailable";
        public const string ShuttingDown = "shuttingDown";
        public const string InvalidCredentials = "invalidCredentials";
        public const string TenantRequired = "tenantRequired";
        public const string TooManyAttempts = "tooManyAttempts";
        public const string EndpointBlocked = "endpointBlocked";
        public const string SubjectInvalid = "subjectInvalid";
        public const string EndpointFailed = "endpointFailed";
        public const string UploadInvalid = "uploadInvalid";
        public const string ProfileInvalid = "profileInvalid";
        public const string SelectionInvalid = "selectionInvalid";
        public const string ComparisonInvalid = "comparisonInvalid";
        public const string ReportInvalid = "reportInvalid";
        public const string RoleTooHigh = "roleTooHigh";
        public const string ContentForbidden = "contentForbidden";
        public const string NotFound = "notFound";
        public const string Conflict = "conflict";
        public const string Protected = "protected";
        public const string BuiltIn = "builtIn";
        public const string InUse = "inUse";
        public const string InvalidState = "invalidState";
        public const string Pinned = "pinned";
        public const string IdempotencyMismatch = "idempotencyMismatch";
        public const string SettingOverridden = "settingOverridden";
        public const string TokenInvalid = "tokenInvalid";
        public const string VersionMismatch = "versionMismatch";
        public const string NoExecutor = "noExecutor";
        public const string ContentExpired = "contentExpired";
#pragma warning restore CS1591

        /// <summary>
        /// The HTTP status of every code.
        /// </summary>
        public static IReadOnlyDictionary<string, int> Statuses { get; } = new Dictionary<string, int>
        {
            { ValidationFailed, 400 }, { InvalidJson, 400 }, { InvalidContinuationToken, 400 }, { EndpointBlocked, 400 },
            { SubjectInvalid, 400 }, { UploadInvalid, 400 }, { ProfileInvalid, 400 }, { SelectionInvalid, 400 },
            { ComparisonInvalid, 400 }, { ReportInvalid, 400 }, { NotAuthenticated, 401 }, { InvalidCredentials, 401 },
            { AccessDenied, 403 }, { RoleTooHigh, 403 }, { ContentForbidden, 403 }, { RouteNotFound, 404 },
            { TenantNotFound, 404 }, { NotFound, 404 }, { TenantRequired, 409 }, { Conflict, 409 }, { Protected, 409 },
            { BuiltIn, 409 }, { InUse, 409 }, { InvalidState, 409 }, { Pinned, 409 }, { IdempotencyMismatch, 409 },
            { SettingOverridden, 409 }, { TokenInvalid, 400 }, { VersionMismatch, 400 }, { NoExecutor, 409 }, { ContentExpired, 410 }, { TooLarge, 413 },
            { TooManyAttempts, 429 }, { InternalError, 500 }, { EndpointFailed, 502 }, { DatabaseUnavailable, 503 },
            { ShuttingDown, 503 }
        };
    }
}

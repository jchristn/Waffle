namespace Waffle.Server.Core.Database
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Storage of runner enrollments.
    /// </summary>
    public interface IRunnerEnrollmentMethods : IEntityMethods<RunnerEnrollment>
    {
        /// <summary>
        /// Read an enrollment by the hash of its token.
        /// </summary>
        /// <param name="tokenHash">Hash.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Enrollment, or null.</returns>
        Task<RunnerEnrollment?> ReadByTokenHashAsync(string tokenHash, CancellationToken token = default);

        /// <summary>
        /// Create the runner of an enrollment and use the enrollment up, both or neither. A revoked runner of the same name
        /// gives the name up.
        /// </summary>
        /// <param name="enrollmentId">Enrollment.</param>
        /// <param name="runner">Runner to create.</param>
        /// <param name="utc">Time of use, in UTC.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the enrollment was used or has expired.</returns>
        Task<bool> RedeemAsync(string enrollmentId, Runner runner, DateTime utc, CancellationToken token = default);
    }
}

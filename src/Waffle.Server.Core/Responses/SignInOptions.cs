namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// What a sign-in page may show to somebody who is not signed in.
    /// </summary>
    public class SignInOptions
    {
        /// <summary>
        /// Whether the address and password of a new server, <c>admin@waffle</c> and <c>password</c>, still work. Default false.
        /// </summary>
        public bool DefaultSignIn { get; set; } = false;
    }
}

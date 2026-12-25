namespace Waffle.Server.Core.Responses
{
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A new credential with its secret, which is shown only here.
    /// </summary>
    public class CredentialCreatedResponse
    {
        private Credential _Credential = new Credential();
        private string _SecretKey = "";

        /// <summary>
        /// Credential.
        /// </summary>
        public Credential Credential
        {
            get { return _Credential; }
            set { _Credential = Require.NotNull(value); }
        }

        /// <summary>
        /// Secret. Send it as <c>x-secret-key</c> beside <c>x-access-key</c>, or as <c>Authorization: Bearer &lt;accessKey&gt;:&lt;secretKey&gt;</c>.
        /// </summary>
        public string SecretKey
        {
            get { return _SecretKey; }
            set { _SecretKey = value ?? ""; }
        }
    }
}

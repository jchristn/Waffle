namespace Waffle.Workspaces
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.InteropServices;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Creates workspaces as new folders on this computer. Each one is readable by the current user only and is deleted on
    /// dispose. Thread safe once configured.
    /// </summary>
    public class LocalWorkspaceProvider : IWorkspaceProvider
    {
        private string? _RootDirectory = null;

        /// <summary>
        /// Folder the workspaces are created in, or null for the system's temporary folder. Default null.
        /// </summary>
        /// <exception cref="ArgumentException">Blank.</exception>
        public string? RootDirectory
        {
            get { return _RootDirectory; }
            set { _RootDirectory = value == null ? null : Guard.NotBlank(value); }
        }

        /// <summary>
        /// True to leave the folders behind for inspection. Default false.
        /// </summary>
        public bool Keep { get; set; } = false;

        /// <summary>
        /// True to give commands every variable of this process, API keys included. Default false.
        /// </summary>
        public bool InheritEnvironment { get; set; } = false;

        /// <inheritdoc />
        public Task<IWorkspace> CreateAsync(string label, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(label);
            token.ThrowIfCancellationRequested();
            string root = String.IsNullOrWhiteSpace(RootDirectory) ? Path.GetTempPath() : RootDirectory;
            string directory = Path.GetFullPath(Path.Combine(root, "waffle-ws-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant()));
            try
            {
                Directory.CreateDirectory(root);
                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) Directory.CreateDirectory(directory);
                else Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                throw new SandboxException("Could not create workspace '" + directory + "' for " + label + ": " + ex.Message, ex);
            }
            IWorkspace ret = new LocalWorkspace(directory, !Keep) { InheritEnvironment = InheritEnvironment };
            return Task.FromResult(ret);
        }
    }
}

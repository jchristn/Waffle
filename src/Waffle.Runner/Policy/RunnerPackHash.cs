namespace Waffle.Runner.Policy
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Content hash of a folder: SHA-256 over the sorted relative paths and the SHA-256 of each file. Thread safe.
    /// </summary>
    public static class RunnerPackHash
    {
        /// <summary>
        /// Hash a folder.
        /// </summary>
        /// <param name="folder">Folder. Not empty.</param>
        /// <returns>64 lowercase hexadecimal digits.</returns>
        /// <exception cref="ArgumentException">Folder is empty.</exception>
        /// <exception cref="WaffleConfigurationException">The folder does not exist, has no files or contains a link, whose target could change without changing the hash.</exception>
        public static string Compute(string folder)
        {
            RunnerGuard.Text(folder, 4096, nameof(folder));
            if (!Directory.Exists(folder)) throw new WaffleConfigurationException("The folder '" + folder + "' does not exist.");
            SortedDictionary<string, string> files = new SortedDictionary<string, string>(StringComparer.Ordinal);
            Queue<string> open = new Queue<string>();
            open.Enqueue(folder);
            while (open.Count > 0)
            {
                foreach (FileSystemInfo item in new DirectoryInfo(open.Dequeue()).EnumerateFileSystemInfos())
                {
                    if (item.LinkTarget != null) throw new WaffleConfigurationException("'" + item.FullName + "' is a link. A pack must not contain links.");
                    if (item is DirectoryInfo) open.Enqueue(item.FullName);
                    else files.Add(Path.GetRelativePath(folder, item.FullName).Replace('\\', '/'), item.FullName);
                }
            }
            if (files.Count < 1) throw new WaffleConfigurationException("The folder '" + folder + "' has no files.");
            using (IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                foreach (KeyValuePair<string, string> f in files)
                {
                    using (FileStream stream = File.OpenRead(f.Value))
                        hash.AppendData(Encoding.UTF8.GetBytes(f.Key + "\0" + Convert.ToHexString(SHA256.HashData(stream)) + "\n"));
                }
                return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
            }
        }
    }
}

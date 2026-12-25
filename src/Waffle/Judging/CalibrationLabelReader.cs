namespace Waffle.Judging
{
    using System;
    using System.IO;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Reads judge calibration label files (comments and trailing commas allowed). Thread safe (stateless).
    /// </summary>
    public static class CalibrationLabelReader
    {
        /// <summary>
        /// Read a label file.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Labels.</returns>
        /// <exception cref="WaffleConfigurationException">Missing or invalid file.</exception>
        public static async Task<CalibrationLabelFile> ReadFileAsync(string path, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(path);
            if (String.IsNullOrEmpty(path) || !File.Exists(path)) throw new WaffleConfigurationException("Calibration label file '" + path + "' does not exist.");
            string json = await File.ReadAllTextAsync(path, Encoding.UTF8, token).ConfigureAwait(false);
            return Parse(json, path);
        }

        /// <summary>
        /// Parse label file content.
        /// </summary>
        /// <param name="json">JSON.</param>
        /// <param name="source">Source name for messages.</param>
        /// <returns>Labels.</returns>
        /// <exception cref="WaffleConfigurationException">Invalid content.</exception>
        public static CalibrationLabelFile Parse(string json, string source)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(json);
            try
            {
                CalibrationLabelFile? file = JsonSerializer.Deserialize(json, JudgingJsonContext.Default.CalibrationLabelFile);
                if (file == null) throw new WaffleConfigurationException("Calibration label file '" + source + "' is empty.");
                return file;
            }
            catch (Exception ex) when (ex is JsonException || ex is ArgumentException)
            {
                throw new WaffleConfigurationException("Calibration label file '" + source + "' is not valid: " + ex.Message, ex);
            }
        }
    }
}

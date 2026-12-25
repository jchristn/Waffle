namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Configuration;

    /// <summary>
    /// Codes that say where the value of a setting came from.
    /// </summary>
    public static class SettingOrigins
    {
        /// <summary>The value of Waffle, because nobody set one.</summary>
        public const string Default = "default";

        /// <summary>The settings of the request.</summary>
        public const string Request = "request";

        /// <summary>The seed was drawn when the run was created.</summary>
        public const string Drawn = "drawn";

        /// <summary>The server's settings changed it.</summary>
        public const string Server = "server";

        /// <summary>An imported report holds it.</summary>
        public const string Report = "report";

        /// <summary>
        /// Every code. Those beside the constants are scopes of a run profile.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = Enum.GetValues<SettingScopeEnum>().Select(s => ServerJson.EnumText(s)).Append(Request).Append(Drawn).Append(Server).Append(Report).ToList();

        /// <summary>
        /// Code of an origin.
        /// </summary>
        /// <param name="origin">Origin, or null for the default.</param>
        /// <returns>Code.</returns>
        public static string Of(SettingOrigin? origin)
        {
            return origin == null ? Default : origin.FromRequest ? Request : ServerJson.EnumText(origin.Scope);
        }

        /// <summary>
        /// Name of the dimension, template or other place an origin stands for.
        /// </summary>
        /// <param name="origin">Origin. Null for a built-in default.</param>
        /// <returns>Name, or null for an origin without one, such as a whole step.</returns>
        public static string? NameOf(SettingOrigin? origin)
        {
            if (origin == null || origin.FromRequest || String.IsNullOrEmpty(origin.Name)) return null;
            return origin.Scope == SettingScopeEnum.Default || origin.Scope == SettingScopeEnum.Run || origin.Scope == SettingScopeEnum.Step ? null : origin.Name;
        }
    }
}

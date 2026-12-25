namespace Waffle.Server.Core.Settings
{
    using System;
    using System.Linq;
    using Waffle.Server.Core.Errors;

    internal static class SettingRules
    {
        internal static string Text(string? value, string name)
        {
            return Require.MaxLength(Require.NotBlank(value, name), 1024, name)!;
        }

        internal static string OneOf(string? value, string name, params string[] allowed)
        {
            if (!allowed.Contains(value, StringComparer.Ordinal)) throw new FieldException(name, "invalid", name + " must be one of " + String.Join(", ", allowed) + ".");
            return value!;
        }

        internal static string? Address(string? value, string name)
        {
            if (String.IsNullOrEmpty(value)) return null;
            Require.MaxLength(value, 1024, name);
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? address) || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps)) throw new FieldException(name, "invalid", name + " must be an address that starts with http:// or https://.");
            return value;
        }

        internal static string? Key(string? value, string name)
        {
            if (String.IsNullOrEmpty(value)) return null;
            if (value.Length < 32 || value.Length > 1024) throw new FieldException(name, "outOfRange", name + " must have 32 to 1,024 characters.");
            return value;
        }
    }
}

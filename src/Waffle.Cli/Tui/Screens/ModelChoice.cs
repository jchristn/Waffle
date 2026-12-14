namespace Waffle.Cli.Tui.Screens
{
    using System;
    using Waffle.Subjects;

    /// <summary>
    /// One model offered for evaluation: a saved subject, a model discovered at an endpoint, or a typed one.
    /// </summary>
    public class ModelChoice
    {
        /// <summary>
        /// The subject. Never holds a key value, only a key variable name.
        /// </summary>
        public SubjectSpec Spec { get; set; } = new SubjectSpec();

        /// <summary>
        /// Where the model came from: "saved", "discovered" or "typed".
        /// </summary>
        public string Source { get; set; } = "typed";

        /// <summary>
        /// Saved subject name, or empty.
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// Identity: access, provider, endpoint and model.
        /// </summary>
        public string Key
        {
            get { return KeyOf(Spec); }
        }

        /// <summary>
        /// Short text for lists, for example "gemma3:4b  openai http://127.0.0.1:11434/v1  saved: local".
        /// </summary>
        /// <returns>Text.</returns>
        public string Describe()
        {
            string where = Spec.Access == "api"
                ? Spec.Provider + (String.IsNullOrWhiteSpace(Spec.Endpoint) ? "" : " " + Spec.Endpoint)
                : Spec.Access + " " + (Spec.Harness ?? Spec.Command ?? "");
            return Spec.Model + "  " + where.Trim() + "  " + (Source == "saved" && Name.Length > 0 ? "saved: " + Name : Source);
        }

        /// <summary>
        /// Identity of a spec: access, provider, endpoint and model.
        /// </summary>
        /// <param name="spec">Spec. Not null.</param>
        /// <returns>Key.</returns>
        /// <exception cref="ArgumentNullException">Spec is null.</exception>
        public static string KeyOf(SubjectSpec spec)
        {
            ArgumentNullException.ThrowIfNull(spec);
            return spec.Access + "|" + spec.Provider + "|" + (spec.Endpoint ?? "").Trim().TrimEnd('/') + "|" + spec.Model.Trim() + "|" + (spec.Harness ?? "") + "|" + (spec.Command ?? "");
        }
    }
}
